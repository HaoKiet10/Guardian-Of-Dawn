#!/usr/bin/env python3
"""Build the Sniper Nest gunner sprites from the Flow pose sheets.

Input: Assets/Art/_ArtDirection/squad_raw/sniper_<variant>_<pose>.png, one image per
pose, generated in Google Flow from Docs/Art/Specs/sniper-gunner-prompts.md: the
same kneeling gunner drawn FIVE times in one row on flat magenta (#FF00FF), left to
right S (toward camera), SE, E (facing right), NE, N (facing away).
    variants: standard (tiers 0-1), red (tier 2)   poses: idle, aim, reload

Output (Assets/Art/Towers/SniperNest/):
    tower_sniper_nest_gunner_<pose>.png        standard (tiers 0-1)
    tower_sniper_nest_gunner_blue_<pose>.png   standard with the helmet stripe recoloured blue (tier 2)
    tower_sniper_nest_gunner_red_<pose>.png    red (tier 2)
    128 x 640: one 128 px column (one still per pose), rows S, SE, E, NE, N; pivot Center,
    the knee line 16 px below the centre (y = 80), as in the tower mockup. SW, W, NW = flipX.
    There is no `fire` sheet: Unity plays `aim` plus recoil and muzzle flash, as for the squads.

The cutting, keying and scaling reuse build_squads_from_poses.py. Each variant is scaled
ONCE, from the height of its idle S pose (--height, default 38 px), so every pose keeps
the same body size; both variants use the same height.

Usage (repo root):
    python Tools/ArtGen/build_sniper_gunner_from_poses.py --dry --preview <dir>   # check first, Assets untouched
    python Tools/ArtGen/build_sniper_gunner_from_poses.py                         # write the sprites
    python Tools/ArtGen/build_sniper_gunner_from_poses.py --only red --height 40
Needs Python 3 with Pillow and numpy.
"""
import argparse
import colorsys
import os
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_squads_from_poses as sq  # noqa: E402

ROOT = sq.ROOT
RAW = sq.RAW
ART = os.path.join(ROOT, "Assets", "Art", "Towers", "SniperNest")
MOCKUP = os.path.join(ROOT, "Tools", "TowerMockups", "out", "SniperNest")
CELL = sq.CELL
ROWS = ["S", "SE", "E", "NE", "N"]
POSES = ["idle", "aim", "reload"]
# variant -> list of (output infix, recolour hue in degrees or None)
VARIANTS = {
    "standard": [("", None), ("blue_", 215.0)],
    "red": [("red_", None)],
}
# where the gunners stand on the tower deck, in base-cell px (same as the mockup's heads)
SEATS = {0: [(64, 50, "")], 2: [(54, 17, "blue_"), (74, 19, "red_")]}


def split_n(rgba, n, factor=4, keep=0.02):
    """build_squads_from_poses.split_three, generalised to n figures."""
    al = rgba[..., 3]
    H, W = al.shape
    h, w = H // factor, W // factor
    small = al[:h * factor, :w * factor].reshape(h, factor, w, factor).max(axis=(1, 3)) > 0.3
    labels, sizes = sq.components(small)
    order = np.argsort(sizes[1:])[::-1] + 1
    if len(order) < n:
        raise ValueError(f"found {len(order)} figures, expected {n}")
    mains = sorted(order[:n], key=lambda k: np.nonzero(labels == k)[1].mean())
    centres = [np.nonzero(labels == k)[1].mean() for k in mains]
    owner = np.zeros(len(sizes), np.int32) - 1
    for i, k in enumerate(mains):
        owner[k] = i
    for k in order[n:]:
        if sizes[k] >= sizes[order[0]] * keep:
            owner[k] = int(np.argmin([abs(c - np.nonzero(labels == k)[1].mean()) for c in centres]))
    figures = []
    for i in range(n):
        sel = owner[labels] == i
        sel[labels == 0] = False
        grown = sel.copy()
        grown[1:] |= sel[:-1]; grown[:-1] |= sel[1:]; grown[:, 1:] |= sel[:, :-1]; grown[:, :-1] |= sel[:, 1:]
        full = np.zeros((H, W), bool)
        full[:h * factor, :w * factor] = np.repeat(np.repeat(grown, factor, axis=0), factor, axis=1)
        part = rgba.copy()
        part[..., 3] = np.where(full, al, 0)
        ys, xs = np.nonzero(part[..., 3] > 0.02)
        figures.append(part[ys.min():ys.max() + 1, xs.min():xs.max() + 1])
    return figures


def recolour_stripe(im, hue_deg):
    """Turn the orange helmet stripe into another hue. Only strong oranges in the top 40 % of
    the figure are touched, so the amber visor (more yellow), the skin (less saturated) and the
    brown stock panel (lower down) keep their colours."""
    out = im.copy()
    top = int(im.shape[0] * 0.40)
    rgb = out[:top, :, :3]
    flat = rgb.reshape(-1, 3)
    hsv = np.array([colorsys.rgb_to_hsv(*p) for p in flat])
    hh, ss, vv = hsv[:, 0] * 360, hsv[:, 1], hsv[:, 2]
    sel = (hh >= 8) & (hh <= 34) & (ss > 0.55) & (vv > 0.35)
    for i in np.nonzero(sel)[0]:
        flat[i] = colorsys.hsv_to_rgb(hue_deg / 360, ss[i], min(1.0, vv[i] * 0.95))
    out[:top, :, :3] = flat.reshape(rgb.shape)
    return out


def load(raw_dir, variant, pose):
    path = os.path.join(raw_dir, f"sniper_{variant}_{pose}.png")
    if not os.path.exists(path):
        return None
    rgb = np.asarray(Image.open(path).convert("RGB"))
    return split_n(sq.magenta_key(rgb), len(ROWS))


def build(variant, raw_dir, height, dry=False):
    idle = load(raw_dir, variant, "idle")
    if idle is None:
        print(f"{variant}: no idle sheet (sniper_{variant}_idle.png), skipped")
        return {}
    scale = height / idle[0].shape[0]
    out = {}
    for pose in POSES:
        figures = idle if pose == "idle" else load(raw_dir, variant, pose)
        if figures is None:
            print(f"{variant}: {pose} missing")
            continue
        for infix, hue in VARIANTS[variant]:
            cells = []
            for row, im in zip(ROWS, figures):
                if hue is not None:
                    im = recolour_stripe(im, hue)
                s = sq.fit_scale(im, sq.feet_x(im), scale)
                if s < scale * 0.995:
                    print(f"  {variant} {infix}{pose} {row}: shrunk to {s / scale:.0%} to fit the cell")
                cells.append(sq.render(im, s))
            sheet = Image.new("RGBA", (CELL, CELL * len(cells)), (0, 0, 0, 0))
            for i, c in enumerate(cells):
                sheet.paste(c, (0, i * CELL))
            name = f"tower_sniper_nest_gunner_{infix}{pose}"
            out[infix + pose] = sheet
            if not dry:
                os.makedirs(ART, exist_ok=True)
                sheet.save(os.path.join(ART, name + ".png"))
            print(f"{name}.png" + (" (dry)" if dry else ""))
    return out


def base_cell(tier):
    """Tower base, idle frame 0: the new mockup if exported, otherwise the art in Assets."""
    for folder in (MOCKUP, ART):
        p = os.path.join(folder, f"tower_sniper_nest_t{tier}_base_idle.png")
        if os.path.exists(p):
            return Image.open(p).convert("RGBA").crop((0, 0, CELL, CELL))
    return Image.new("RGBA", (CELL, CELL), (0, 0, 0, 0))


def write_preview(sheets, out_dir):
    """Every sheet at 3x, and the gunners seated on tier 0 and tier 2 towers, on map grass."""
    os.makedirs(out_dir, exist_ok=True)
    grass = (86, 102, 70, 255)
    for key, sheet in sheets.items():
        strip = Image.new("RGBA", (CELL * len(ROWS), CELL), grass)
        for r in range(len(ROWS)):
            strip.alpha_composite(sheet.crop((0, r * CELL, CELL, (r + 1) * CELL)), (r * CELL, 0))
        strip.resize((strip.width * 3, strip.height * 3), Image.NEAREST).save(os.path.join(out_dir, f"gunner_{key}_3x.png"))
    top = CELL // 2  # headroom: a gunner may stick out above the tower's cell
    for pose in POSES:
        img = Image.new("RGBA", (CELL * 2, CELL + top), grass)
        for i, tier in enumerate((0, 2)):
            ox = i * CELL
            img.alpha_composite(base_cell(tier), (ox, top))
            for x, y, infix in SEATS[tier]:
                sheet = sheets.get(infix + pose)
                if sheet is None:
                    continue
                g = sheet.crop((0, CELL, CELL, 2 * CELL))  # SE row, as the tower previews show it
                gx, gy = ox + x - 64, top + y - 64
                layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
                # paste with clipping at the image edges
                cx0, cy0 = max(0, -gx), max(0, -gy)
                layer.alpha_composite(g.crop((cx0, cy0, CELL, CELL)), (gx + cx0, gy + cy0))
                img = Image.alpha_composite(img, layer)
        img.resize((img.width * 3, img.height * 3), Image.NEAREST).save(os.path.join(out_dir, f"tower_{pose}_3x.png"))


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--only", help="comma-separated variants: standard,red")
    ap.add_argument("--height", type=float, default=38, help="px height of the idle S pose (default 38)")
    ap.add_argument("--raw", default=RAW, help="folder with the Flow sheets (default squad_raw)")
    ap.add_argument("--dry", action="store_true", help="do not write into Assets")
    ap.add_argument("--preview", help="folder for preview images")
    args = ap.parse_args()
    sq.FEET_Y = 80  # gunner cell: knee line 16 px below the centre (pivot Center)
    names = args.only.split(",") if args.only else list(VARIANTS)
    sheets = {}
    for n in names:
        sheets.update(build(n.strip().lower(), args.raw, args.height, dry=args.dry))
    if args.preview and sheets:
        write_preview(sheets, args.preview)
        print("preview:", args.preview)


if __name__ == "__main__":
    main()
