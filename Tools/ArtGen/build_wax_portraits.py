#!/usr/bin/env python3
"""Portraits for the new-wax card (HudWaxIntro), drawn at their own size.

The map sprites are 128 px cells, so blown up on the card they look soft and jagged. These are cut
from the same sources as the sprites instead (Tools/ArtGen/source/wax_frames/<Folder>/idle_S.png,
3 x 2 drawings on green) with the same keying and colour match as build_wax_directional.py, and kept
at 384 px: the idle loop facing the camera, feet on one line, one scale for all six frames.

Output, one strip of six 384 x 384 frames per wax:
    Assets/_Game/UI/WaxIntro/wax_<Folder>_idle.png
Each WaxDefinition points at its strip (introPortrait); WaxPortraitImporter sets the import.

Usage (repo root):  python3 Tools/ArtGen/build_wax_portraits.py [--only Tiger] [--preview DIR]
Needs Python 3 with Pillow, numpy and scipy.
"""
import argparse
import os

import numpy as np
from PIL import Image

from build_wax_directional import SOURCE, anchor_x, frames_from_grid, render
from build_wax_from_poses import FEET, MARGIN, ROOT

OUT = os.path.join(ROOT, "Assets", "_Game", "UI", "WaxIntro")
CELL = 384
COLS, ROWS, COUNT = 3, 2, 6
FOLDERS = ["Standard", "Shard", "Primordial", "Tiger", "Crab", "AlphaTiger", "Healer", "Spore",
           "MotherTree", "Lens", "Mirror", "Prism", "Ultimate", "Frenzy", "Myriad"]


def colour_match(frames, ref):
    """Bring the idle sheet's palette to the S walk's, like the map sprites (GPT drifts per sheet)."""
    def stats(fs):
        px = np.concatenate([f[..., :3][f[..., 3] > 0.9] for f in fs])
        return px.mean(axis=0), px.std(axis=0) + 1e-6
    ref_mu, ref_sd = stats(ref)
    mu, sd = stats(frames)
    for f in frames:
        f[..., :3] = np.clip((f[..., :3] - mu) / sd * ref_sd + ref_mu, 0, 1)
        # despill, as in build_wax_directional.py: nothing on a wax is greener than both red and blue.
        f[..., 1] = np.minimum(f[..., 1], np.maximum(f[..., 0], f[..., 2]))
        soft = f[..., 3] < 0.95
        f[..., 1] = np.where(soft, np.minimum(f[..., 1], (f[..., 0] + f[..., 2]) / 2), f[..., 1])


def build(folder, preview):
    src = os.path.join(SOURCE, folder)
    frames = frames_from_grid(os.path.join(src, "idle_S.png"), COLS, ROWS, COUNT)
    colour_match(frames, frames_from_grid(os.path.join(src, "walk_S.png"), 4, 2, 8))
    # One scale for the loop: the widest and tallest frames still fit inside the cell.
    room_w = CELL - 2 * MARGIN - 8
    room_h = CELL * FEET - 10
    scale = min(min(room_w / f.shape[1], room_h / f.shape[0]) for f in frames)
    ax = float(np.median([anchor_x(f) for f in frames]))
    strip = Image.new("RGBA", (CELL * COUNT, CELL), (0, 0, 0, 0))
    for i, f in enumerate(frames):
        strip.paste(render(f, CELL, scale, ax), (i * CELL, 0))
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, f"wax_{folder}_idle.png")
    strip.save(path, optimize=True)
    print("wrote", os.path.relpath(path, ROOT), strip.size)
    if preview:
        os.makedirs(preview, exist_ok=True)
        bg = Image.new("RGBA", strip.size, (28, 26, 36, 255))
        bg.alpha_composite(strip)
        bg.convert("RGB").save(os.path.join(preview, f"{folder}.png"))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--only", nargs="*", default=None)
    parser.add_argument("--preview", default=None)
    args = parser.parse_args()
    for folder in args.only or FOLDERS:
        build(folder, args.preview)


if __name__ == "__main__":
    main()
