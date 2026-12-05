#!/usr/bin/env python3
"""Cut each figure of a soldier's still sheet into its own Flow reference image.

Flow copies a pose better from ONE big figure than from a sheet of three small ones (it mixes the views).
Input:  Assets/Art/_ArtDirection/squad_raw/<soldier>_<pose>.png (three figures: S, E, N)
Output: Tools/ArtGen/source/squad_refs/<soldier>_<pose>_<s|e|n>_ref.png
        2752x1536 flat magenta, the figure's ORIGINAL pixels at their original size (no rescaling,
        so no loss of detail), centred.

Usage (repo root): python Tools/ArtGen/cut_reference_figures.py <soldier> [pose ...]   (default pose: fire)
"""
import os
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_squads_from_poses as poses  # noqa: E402
from cut_walk_start_frames import figures_with_masks  # noqa: E402

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "source", "squad_refs")
W, H = 2752, 1536


def main(soldier, pose):
    rgb = np.asarray(Image.open(os.path.join(poses.RAW, f"{soldier}_{pose}.png")).convert("RGB"))
    os.makedirs(OUT, exist_ok=True)
    for (crop, mask, _), d in zip(figures_with_masks(rgb), "sen"):
        h, w = crop.shape[:2]
        canvas = Image.new("RGB", (W, H), (255, 0, 255))
        canvas.paste(Image.fromarray(crop), ((W - w) // 2, (H - h) // 2),
                     Image.fromarray((mask * 255).astype(np.uint8)))
        out = os.path.join(OUT, f"{soldier}_{pose}_{d}_ref.png")
        canvas.save(out)
        print(f"{os.path.basename(out)}: figure {w}x{h}")


if __name__ == "__main__":
    soldier = sys.argv[1] if len(sys.argv) > 1 else "hunter"
    for p in (sys.argv[2:] or ["fire"]):
        main(soldier, p)
