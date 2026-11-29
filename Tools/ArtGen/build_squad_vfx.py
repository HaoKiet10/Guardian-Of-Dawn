#!/usr/bin/env python3
"""Build the squad skill effect sheets from the Flow effect images.

Input: Assets/Art/_ArtDirection/squad_raw/vfx_<soldier>_<effect>.png, generated in
Google Flow from the "Skill effects" section of Docs/Art/Specs/squad-sprite-prompts.md:
one effect drawn as N frames in a single row on flat magenta (#FF00FF).

Output (contract of Assets/Editor/UnitSpriteImporter.cs):
    Assets/Art/Squads/<Soldier>/vfx_<soldier>_<effect>.png
    one row of N square cells (128 px, or 64 px for the weld sparks), centred pivot.

How it cuts:
- the magenta is keyed out with the same key as the soldier poses;
- blobs with no solid pixel (the Flow sparkle watermark, which has no outline) and
  specks are dropped;
- the blobs are grouped into N frames by their x position (1D k-means), so a spark
  that floats away from its burst still lands in the right frame;
- every frame of a sheet uses ONE scale, so the effect does not pulse in size, and the
  frames keep their height in the row. Each frame is centred on its anchor: the
  whole frame ("bbox") or its biggest blob ("main", so drifting sparks do not shake
  a panel or a spark core that should stay put).

Usage (repo root):
    python Tools/ArtGen/build_squad_vfx.py
    python Tools/ArtGen/build_squad_vfx.py --only hunter --preview <dir>
    python Tools/ArtGen/build_squad_vfx.py --dry --preview <dir>   # do not touch Assets
Needs Python 3 with Pillow and numpy.
"""
import argparse
import os

import numpy as np
from PIL import Image, ImageDraw

import build_squads_from_poses as poses

MARGIN = 3       # px kept free at every cell edge
SOLID = 0.95     # a real shape has outline pixels at least this opaque
MIN_BLOB = 0.00003  # of the image area (at quarter resolution); smaller blobs are specks

# name: (soldier folder, frames in the Flow image, cell px, anchor)
EFFECTS = {
    "vfx_warden_hold":     ("Warden",   4, 128, "main"),
    "vfx_hunter_execute":  ("Hunter",   6, 128, "bbox"),
    "vfx_engineer_build":  ("Engineer", 6, 128, "bbox"),
    "vfx_engineer_weld":   ("Engineer", 4, 64,  "main"),
}

# Effects whose highlight is redrawn in code from one clean Flow frame (see resweep()).
# Flow drew the Hold band as blotchy patches in two of its four frames, which read as a
# glitch; the panel itself is fine, so only the lit hexagons are redrawn.
RESWEEP = {
    "vfx_warden_hold": dict(source=3, frames=6, band=0.24),
}


def blobs(rgba, factor=4):
    """Blobs of the keyed image as (full-res bool mask, area). Found at 1/factor resolution."""
    alpha = rgba[..., 3]
    H, W = alpha.shape
    h, w = H // factor, W // factor
    small = alpha[:h * factor, :w * factor].reshape(h, factor, w, factor).max(axis=(1, 3))
    labels, sizes = poses.components(small > 0.1)
    solid_small = rgba[:h * factor, :w * factor, 3].reshape(h, factor, w, factor).max(axis=(1, 3)) >= SOLID
    out = []
    for n in range(1, len(sizes)):
        m = labels == n
        if sizes[n] < MIN_BLOB * h * w or not solid_small[m].any():
            continue
        full = np.zeros((H, W), bool)
        full[:h * factor, :w * factor] = np.repeat(np.repeat(m, factor, 0), factor, 1)
        full &= alpha > 0.01
        out.append((full, int(full.sum())))
    return out


def group(found, n):
    """Group blobs into n frames by their centre x, left to right (area-weighted 1D k-means)."""
    xs = np.array([np.nonzero(m)[1].mean() for m, _ in found])
    ws = np.array([a for _, a in found], float)
    lo, hi = xs.min(), xs.max()
    centres = lo + (np.arange(n) + 0.5) * (hi - lo) / n
    for _ in range(50):
        k = np.abs(xs[:, None] - centres[None, :]).argmin(axis=1)
        new = np.array([np.average(xs[k == i], weights=ws[k == i]) if (k == i).any() else centres[i]
                        for i in range(n)])
        if np.allclose(new, centres):
            break
        centres = new
    k = np.abs(xs[:, None] - centres[None, :]).argmin(axis=1)
    frames = []
    for i in np.argsort(centres):
        members = [found[j] for j in range(len(found)) if k[j] == i]
        if not members:
            raise ValueError(f"frame {len(frames) + 1} is empty")
        frames.append(members)
    return frames


def bounds(mask):
    ys, xs = np.nonzero(mask)
    return xs.min(), xs.max() + 1, ys.min(), ys.max() + 1


def resweep(groups, crop_of, source, frames, band):
    """Redraw a light band sweeping left to right across a hexagon panel, as `frames` frames.

    The panel is taken from Flow frame `source` (the cleanest one). Its hexagons are the
    light areas between the dark outlines that lie inside the panel rim (the rim, the base
    and its stripes are left alone). A hexagon is lit when it is pale (blue channel high:
    the lit tone is cream, the unlit tones are orange). Unlit look of a lit hexagon: the
    nearest unlit hexagon copied over it; lit look of an unlit one: its own pixels times
    the lit/unlit colour ratio, so shading inside a cell is kept. Then a band about `band`
    of the panel wide is lit per hexagon (by its centre), one step per frame, with a
    half-lit trail. The loose sparks of the Flow frames are kept around the panel."""
    main = max(groups[source], key=lambda b: b[1])[0]
    base = crop_of(main, source)
    lum = base[..., :3] @ np.array([0.299, 0.587, 0.114], np.float32)
    labels, sizes = poses.components((base[..., 3] > 0.9) & (lum > 0.40))
    rim_label = int(np.argmax(sizes[1:]) + 1)
    rim = labels == rim_label                                 # the frame around the hexagons

    # inside the rim: everything not connected to the image border without crossing the rim
    y0, y1 = np.nonzero(rim.any(axis=1))[0][[0, -1]]
    x0, x1 = np.nonzero(rim.any(axis=0))[0][[0, -1]]
    box = ~rim[y0 - 1:y1 + 2, x0 - 1:x1 + 2]
    regions, _ = poses.components(box)
    edge = np.unique(np.concatenate([regions[0], regions[-1], regions[:, 0], regions[:, -1]]))
    inside = np.zeros_like(rim)
    inside[y0 - 1:y1 + 2, x0 - 1:x1 + 2] = box & ~np.isin(regions, edge)

    cells = []   # (label, centre x, centre y, lit)
    for k in range(1, len(sizes)):
        if sizes[k] < 200 or k == rim_label:
            continue
        ys, xs = np.nonzero(labels == k)
        if not inside[int(ys.mean()), int(xs.mean())]:
            continue
        cells.append((k, xs.mean(), ys.mean(), base[ys, xs, 2].mean() > 0.45))
    if len(cells) < 10:
        raise ValueError(f"only {len(cells)} hexagons found")

    lit_px = np.isin(labels, [c[0] for c in cells if c[3]])
    lit_colour = base[lit_px, :3].mean(axis=0)

    unlit = base.copy()
    dim_cells = [c for c in cells if not c[3]]
    for k, cx, cy, is_lit in cells:
        if not is_lit:
            continue
        # copy the nearest unlit hexagon of a similar size over this one
        src = min(dim_cells, key=lambda c: (c[1] - cx) ** 2 + (c[2] - cy) ** 2
                  + (0 if abs(sizes[c[0]] - sizes[k]) < 0.25 * sizes[k] else 1e9))
        dy, dx = int(round(src[2] - cy)), int(round(src[1] - cx))
        ys, xs = np.nonzero(labels == k)
        sy = np.clip(ys + dy, 0, base.shape[0] - 1)
        sx = np.clip(xs + dx, 0, base.shape[1] - 1)
        ok = labels[sy, sx] == src[0]
        fill = base[labels == src[0], :3].mean(axis=0)
        unlit[ys, xs, :3] = np.where(ok[:, None], base[sy, sx, :3], fill)
    # lit look: the lit cream colour, keeping each pixel's shading relative to its cell
    lit = unlit.copy()
    for k, _, _, _ in cells:
        px = labels == k
        l = unlit[px, :3] @ np.array([0.299, 0.587, 0.114], np.float32)
        lit[px, :3] = np.clip(lit_colour[None, :] * (l / max(l.mean(), 1e-3))[:, None], 0, 1)

    xs = np.array([c[1] for c in cells])
    u = (xs - xs.min()) / max(xs.max() - xs.min(), 1)
    out = []
    for i in range(frames):
        centre = -band / 2 + (i + 0.5) / frames * (1 + band)
        im = unlit.copy()
        for (k, _, _, _), uu in zip(cells, u):
            d = abs(uu - centre)
            mix = 1.0 if d < band / 2 else 0.45 if d < band and uu < centre else 0.0
            if mix:
                px = labels == k
                im[px, :3] = unlit[px, :3] * (1 - mix) + lit[px, :3] * mix
        # sparks of the Flow frame at the same point of the loop
        gi = round(i * len(groups) / frames) % len(groups)
        own = max(groups[gi], key=lambda b: b[1])[0]
        sparks = np.zeros_like(own)
        for b, _ in groups[gi]:
            if b is not own:
                sparks |= b
        if sparks.any():
            sp = crop_of(sparks, gi)
            a = sp[..., 3:4]
            im[..., :3] = sp[..., :3] * a + im[..., :3] * (1 - a)
            im[..., 3:4] = a + im[..., 3:4] * (1 - a)
        out.append(im)
    return out


def build(name, dry=False):
    folder, n, cell, anchor = EFFECTS[name]
    rgb = np.asarray(Image.open(os.path.join(poses.RAW, name + ".png")).convert("RGB"))
    rgba = poses.magenta_key(rgb)
    frames = group(blobs(rgba), n)

    # anchor x per frame; one vertical centre for the whole row (frames keep their height)
    masks, ax = [], []
    for members in frames:
        m = np.zeros(rgba.shape[:2], bool)
        for b, _ in members:
            m |= b
        masks.append(m)
        ref = max(members, key=lambda b: b[1])[0] if anchor == "main" else m
        x0, x1, _, _ = bounds(ref)
        ax.append((x0 + x1) / 2)
    y_lo = min(bounds(m)[2] for m in masks)
    y_hi = max(bounds(m)[3] for m in masks)
    cy = (y_lo + y_hi) / 2

    reach_x = max(max(ax[i] - bounds(m)[0], bounds(m)[1] - ax[i]) for i, m in enumerate(masks))
    reach_y = (y_hi - y_lo) / 2
    scale = (cell / 2 - MARGIN) / max(reach_x, reach_y)

    half = int(np.ceil((cell / 2) / scale))

    def crop_of(mask, i):
        im = rgba.copy()
        im[..., 3] *= mask
        x0, y0 = int(round(ax[i])) - half, int(round(cy)) - half
        crop = np.zeros((2 * half, 2 * half, 4), np.float32)
        sx0, sy0 = max(x0, 0), max(y0, 0)
        sx1, sy1 = min(x0 + 2 * half, im.shape[1]), min(y0 + 2 * half, im.shape[0])
        crop[sy0 - y0:sy1 - y0, sx0 - x0:sx1 - x0] = im[sy0:sy1, sx0:sx1]
        return crop

    if name in RESWEEP:
        crops = resweep(frames, crop_of, **RESWEEP[name])
    else:
        crops = [crop_of(m, i) for i, m in enumerate(masks)]
    n = len(crops)
    sheet = Image.new("RGBA", (cell * n, cell), (0, 0, 0, 0))
    for i, crop in enumerate(crops):
        sheet.paste(poses.premult_resize(poses.to_pil(crop), (cell, cell)), (i * cell, 0))

    dst = os.path.join(poses.ART, folder, name + ".png")
    if not dry:
        sheet.save(dst)
    print(f"{name}: {n} frames of {cell} px, scale {scale:.3f}" + (" (dry)" if dry else f" -> {os.path.relpath(dst, poses.ROOT)}"))
    return sheet, n, cell


def write_preview(results, out_dir):
    """Each sheet 3x on a dark and a light strip, plus a GIF per effect."""
    os.makedirs(out_dir, exist_ok=True)
    for name, (sheet, n, cell) in results.items():
        big = sheet.resize((sheet.width * 3, sheet.height * 3), Image.NEAREST)
        board = Image.new("RGBA", (big.width, big.height * 2), (0, 0, 0, 255))
        board.paste((46, 42, 58, 255), (0, 0, big.width, big.height))
        board.paste((214, 205, 186, 255), (0, big.height, big.width, big.height * 2))
        d = ImageDraw.Draw(board)
        for i in range(1, n):
            d.line([(i * cell * 3, 0), (i * cell * 3, board.height)], fill=(255, 0, 255, 255))
        board.alpha_composite(big, (0, 0))
        board.alpha_composite(big, (0, big.height))
        board.convert("RGB").save(os.path.join(out_dir, name + "_board.png"))

        gif = []
        for i in range(n):
            f = Image.new("RGBA", (cell * 3, cell * 3), (46, 42, 58, 255))
            f.alpha_composite(big.crop((i * cell * 3, 0, (i + 1) * cell * 3, cell * 3)))
            gif.append(f.convert("RGB"))
        gif[0].save(os.path.join(out_dir, name + ".gif"), save_all=True, append_images=gif[1:],
                    duration=1000 // (12 if n == 6 else 8), loop=0)
    print("preview:", out_dir)


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--only", help="build only effects whose name contains this word")
    ap.add_argument("--dry", action="store_true", help="do not write into Assets")
    ap.add_argument("--preview", help="folder for preview boards and GIFs")
    args = ap.parse_args()
    results = {}
    for name in EFFECTS:
        if args.only and args.only not in name:
            continue
        results[name] = build(name, args.dry)
    if args.preview:
        write_preview(results, args.preview)


if __name__ == "__main__":
    main()
