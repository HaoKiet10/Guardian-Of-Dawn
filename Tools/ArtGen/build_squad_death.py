#!/usr/bin/env python3
"""Build a squad soldier's death (or shot) frames from one Google Flow image.

Input: Assets/Art/_ArtDirection/squad_raw/<file>.png, four figures in a row on flat magenta, side view
facing right, falling back to the left (prompt in Docs/Art/Specs/squad-sprite-prompts.md, "Death").
Flow does not always draw the frames in the right order, so DEATHS lists which drawn figure plays
first, second and so on (1-based, left to right).

Shots (--fire): three figures of one shot in one direction (kick, recover, aim), listed in FIRES as
"<soldier>_<s|e|n>"; scaled so the aim frame matches the fire still, every frame on the feet line.

Output (contract of Assets/Editor/UnitSpriteImporter.cs):
    Assets/Art/Squads/<Soldier>/squad_<soldier>_death.png
    Assets/Art/Squads/<Soldier>/squad_<soldier>_fire_<s|e|n>.png
    one row of 128 px cells, feet on the pivot (0.5, 0.125), soft shadow drawn in.

All frames share ONE scale. Frames on the ground stand on the feet line; the frame in the air keeps the
height Flow drew above the standing frame's soles. The scale makes the first (standing) frame as tall
as the soldier's E idle sprite. Standing frames are placed by their feet, the lying frame by the
middle of its body, so the body lies across the spot where he stood.

Usage (repo root):
    python Tools/ArtGen/build_squad_death.py [--only warden] [--dry] [--preview <dir>]
    python Tools/ArtGen/build_squad_death.py --fire [--only hunter_e] [--dry] [--preview <dir>]
"""
import argparse
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_squads_from_poses as poses  # noqa: E402
import build_squad_vfx as vfx  # noqa: E402  (blob finding and grouping)

CELL, SS, FEET_Y = poses.CELL, poses.SS, poses.FEET_Y
MARGIN = 2
AIRBORNE = {2}   # play-order indices (0-based) of frames drawn in the air

# soldier: (raw image in squad_raw, drawn figure for each frame in play order, 1-based left to right)
DEATHS = {
    "warden": ("warden_death_1.png", [2, 1, 3, 4]),
    "engineer": ("engineer_death_1.png", [2, 1, 3, 4]),
    "hunter": ("hunter_death_1.png", [2, 1, 3, 4]),
}

# "<soldier>_<dir>": (raw image, drawn figure for each frame in play order: kick, recover, aim)
FIRES = {
    "hunter_e": ("hunter_fire_e.png", [1, 2, 3]),
    "engineer_e": ("engineer_fire_e.png", [1, 2, 3]),
    "warden_s": ("warden_fire_s.png", [1, 2, 3]),
    "warden_n": ("warden_fire_n.png", [1, 2, 3]),
    "hunter_s": ("hunter_fire_s.png", [1, 2, 3]),
    "hunter_n": ("hunter_fire_n.png", [1, 2, 3]),
    "engineer_s": ("engineer_fire_s.png", [1, 2, 3]),
    "engineer_n": ("engineer_fire_n.png", [2, 2, 3]),   # drawn frame 1 lets go of the pistol
}
ROWS = {"s": 0, "e": 1, "n": 2}


def _shrink(m):
    out = m.copy()
    out[1:] &= m[:-1]; out[:-1] &= m[1:]; out[:, 1:] &= m[:, :-1]; out[:, :-1] &= m[:, 1:]
    return out


def _grow(labels, allowed):
    out = labels.copy()
    for sl_to, sl_from in (((slice(1, None),), (slice(None, -1),)), ((slice(None, -1),), (slice(1, None),)),
                           ((slice(None), slice(1, None)), (slice(None), slice(None, -1))),
                           ((slice(None), slice(None, -1)), (slice(None), slice(1, None)))):
        src = labels[sl_from]
        dst = out[sl_to]
        take = (dst == 0) & (src > 0) & allowed[sl_to]
        dst[take] = src[take]
    return out


def split_touching(found, n, factor=4):
    """Flow sometimes lets two figures touch (a weapon or a robot arm). While there are fewer than n
    big blobs, split the widest one: shrink it until it falls apart, then grow the parts back inside
    the original shape, so every pixel goes to the figure it is closest to."""
    found = list(found)
    while True:
        total = sum(a for _, a in found)
        big = [b for b in found if b[1] > 0.04 * total]
        if len(big) >= n:
            return found
        mask, area = max(big, key=lambda b: np.ptp(np.nonzero(b[0])[1]))
        H, W = mask.shape
        h, w = H // factor, W // factor
        small = mask[:h * factor, :w * factor].reshape(h, factor, w, factor).any(axis=(1, 3))
        core = small
        for _ in range(60):
            core = _shrink(core)
            labels, sizes = poses.components(core)
            if (sizes[1:] > 0.05 * small.sum()).sum() >= 2:
                break
        else:
            raise SystemExit("two figures touch too much to split; generate the image again")
        keep = [i for i in range(1, len(sizes)) if sizes[i] > 0.05 * small.sum()]
        seeds = np.zeros_like(labels)
        for j, i in enumerate(keep, 1):
            seeds[labels == i] = j
        while ((seeds == 0) & small).any():
            grown = _grow(seeds, small)
            if (grown == seeds).all():
                break
            seeds = grown
        full = np.zeros((H, W), np.int32)
        full[:h * factor, :w * factor] = np.repeat(np.repeat(seeds, factor, 0), factor, 1)
        found = [b for b in found if b[0] is not mask]
        for j in range(1, len(keep) + 1):
            part = mask & (full == j)
            found.append((part, int(part.sum())))


def still_height(soldier, pose="idle", direction="e"):
    folder = poses.SOLDIERS[soldier][0]
    sheet = np.asarray(Image.open(os.path.join(poses.ART, folder, f"squad_{soldier}_{pose}.png")).convert("RGBA"))
    r = ROWS[direction]
    ys = np.nonzero(sheet[r * CELL:(r + 1) * CELL, :, 3] > 128)[0]
    return ys.max() - ys.min() + 1


def build(key, preview=None, dry=False, fire=False):
    if fire:
        soldier, direction = key.rsplit("_", 1)
        raw, order = FIRES[key]
    else:
        soldier, direction = key, "e"
        raw, order = DEATHS[key]
    rgb = np.asarray(Image.open(os.path.join(poses.RAW, raw)).convert("RGB"))
    keyed = poses.magenta_key(rgb)
    n = len(order)
    drawn = vfx.group(split_touching(vfx.blobs(keyed), n), n)          # left to right
    figs = []
    for members in drawn:
        mask = np.zeros(keyed.shape[:2], bool)
        for m, _ in members:
            mask |= m
        x0, x1, y0, y1 = vfx.bounds(mask)
        im = keyed[y0:y1, x0:x1].copy()
        im[..., 3] = np.where(mask[y0:y1, x0:x1], im[..., 3], 0)
        figs.append((im, x0, y0))
    frames = [figs[i - 1] for i in order]

    first, _, fy0 = frames[0]
    ground = fy0 + first.shape[0]                    # the soles of the standing frame, in image px
    if fire:   # the last frame is the steady aim, drawn like the fire still
        scale = still_height(soldier, "fire", direction) / float(frames[-1][0].shape[0])
    else:
        scale = still_height(soldier) / float(first.shape[0])
    s = scale * SS
    W = CELL * SS
    cx, fy = W / 2, FEET_Y * SS

    cells = []
    for k, (im, x0, y0) in enumerate(frames):
        h, w = im.shape[:2]
        lying = not fire and k == len(frames) - 1
        anchor = w / 2 if lying else poses.feet_x(im)
        pil = poses.premult_resize(poses.to_pil(im), (max(1, round(w * s)), max(1, round(h * s))))
        left = round(cx - anchor * s)
        if not fire and k in AIRBORNE:   # keeps the height Flow drew above the standing frame's soles
            top = round(fy - (ground - y0) * s)
        else:               # on the ground: its lowest pixel on the feet line
            top = round(fy - h * s)
        # keep it in the cell
        top = min(top, W - MARGIN * SS - pil.size[1])
        if left < 0 or top < 0 or left + pil.size[0] > W:
            raise SystemExit(f"{soldier}: frame {k + 1} does not fit the {CELL} px cell, lower the scale")
        # contact shadow: under the feet while standing, long and flat under the lying body
        rx = (pil.size[0] * 0.45) if lying else min(pil.size[0] * 0.3, W * 0.2)
        ry = rx * (0.16 if lying else 0.22)
        alpha = 70 if (not fire and k in AIRBORNE) else 90                 # fainter while he is in the air
        shadow = Image.new("RGBA", (W, W), (0, 0, 0, 0))
        sx = left + pil.size[0] / 2 if lying else cx
        ImageDraw.Draw(shadow).ellipse([sx - rx, fy - ry, sx + rx, fy + ry], fill=(40, 30, 60, alpha))
        canvas = shadow.filter(ImageFilter.GaussianBlur(SS * 1.6))
        layer = Image.new("RGBA", (W, W), (0, 0, 0, 0))
        layer.paste(pil, (left, top), pil)
        cells.append(poses.premult_resize(Image.alpha_composite(canvas, layer), (CELL, CELL)))

    sheet = Image.new("RGBA", (CELL * len(cells), CELL), (0, 0, 0, 0))
    for i, c in enumerate(cells):
        sheet.paste(c, (i * CELL, 0))
    folder = poses.SOLDIERS[soldier][0]
    name = f"squad_{soldier}_fire_{direction}" if fire else f"squad_{soldier}_death"
    if not dry:
        sheet.save(os.path.join(poses.ART, folder, name + ".png"))
    print(f"{soldier}: {name}.png, {len(cells)} frames, scale {scale:.4f}" + (" (dry)" if dry else ""))

    if preview:
        os.makedirs(preview, exist_ok=True)
        grass = (86, 102, 70, 255)
        out = []
        for c in cells + [cells[-1]] * (6 if fire else 4):
            bg = Image.new("RGBA", (CELL, CELL), grass)
            bg.alpha_composite(c)
            out.append(bg.resize((CELL * 3, CELL * 3), Image.NEAREST))
        out[0].save(os.path.join(preview, name + "_3x.gif"), save_all=True, append_images=out[1:],
                    duration=1000 // 12 if fire else 100, loop=0)
        board = Image.new("RGBA", (CELL * len(cells), CELL), grass)
        board.alpha_composite(sheet)
        board.resize((board.width * 3, CELL * 3), Image.NEAREST).save(os.path.join(preview, name + "_3x.png"))


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--only", help="comma-separated soldiers, e.g. warden (with --fire: hunter_e)")
    ap.add_argument("--fire", action="store_true", help="build the shots in FIRES instead of the deaths")
    ap.add_argument("--dry", action="store_true", help="do not write into Assets")
    ap.add_argument("--preview", help="folder for preview images")
    args = ap.parse_args()
    for key in (args.only.split(",") if args.only else (FIRES if args.fire else DEATHS)):
        build(key.strip(), args.preview, args.dry, args.fire)


if __name__ == "__main__":
    main()
