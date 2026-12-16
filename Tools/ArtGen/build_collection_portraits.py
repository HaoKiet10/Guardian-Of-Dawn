#!/usr/bin/env python3
"""Pictures for the main menu's "Bộ sưu tập" screen (CollectionScreen), drawn at their own size.

The map sprites are 128 px cells, so blown up on a menu card they look soft, and the tower heads in
them face the camera (row S). These portraits are made from the sources instead:

- Towers drawn by code (Tools/TowerMockups): every tier rendered at 4x with Tools/TowerMockups/portrait.html
  in headless Chrome or Edge, base and head together, the head turned SE (the 3/4 view).
- Sniper Nest: the three tiers with their gunners, cut from the Google Flow concept
  (Assets/Art/_ArtDirection/tower_raw/sniper_nest_concept.png).
- Squads: the idle pose facing the camera, cut from the Flow pose sheet
  (Assets/Art/_ArtDirection/squad_raw/<soldier>_idle.png).

All tiers of one tower share one frame, so a higher tier still reads bigger. Output, 512 x 512 PNG:
    Assets/_Game/UI/Collection/tower_<Folder>_t<tier>.png
    Assets/_Game/UI/Collection/squad_<Soldier>.png
Then rebuild the menu: Guardian Of Dawn > Build Main Menu Scene.

Usage (repo root):  python Tools/ArtGen/build_collection_portraits.py [--preview <dir>]
Needs Python 3 with Pillow and numpy, and Chrome or Edge.
"""
import argparse
import base64
import io
import os
import re
import subprocess
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, HERE)
import build_squads_from_poses as poses  # noqa: E402

MOCKUPS = os.path.join(ROOT, "Tools", "TowerMockups")
RAW_TOWERS = os.path.join(ROOT, "Assets", "Art", "_ArtDirection", "tower_raw")
OUT = os.path.join(ROOT, "Assets", "_Game", "UI", "Collection")
SIZE = 512
MARGIN = 0.06  # empty share kept around the picture on each side

# Art folder (TowerCatalog.artFolder) -> Tools/TowerMockups/towers/<id>.js
CODE_TOWERS = {
    "MachineGun": "machine_gun",
    "Flamethrower": "flamethrower",
    "Mortar": "mortar",
    "Fortifier": "fortifier",
    "ChainTesla": "chain_tesla",
    "NetLauncher": "net_launcher",
    "CryoTower": "cryo_tower",
    "SolventSprayer": "solvent_sprayer",
    "HeatDecoy": "heat_decoy",
    "SunRod": "sun_rod",
}
SQUADS = {"Warden": "warden", "Hunter": "hunter", "Engineer": "engineer"}

BROWSERS = [
    r"C:\Program Files\Google\Chrome\Application\chrome.exe",
    r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
    r"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
]


def browser():
    for path in BROWSERS:
        if os.path.exists(path):
            return path
    raise SystemExit("needs Chrome or Edge to render the code-drawn towers")


def render_code_tower(tower_id):
    """Every tier of a code-drawn tower as a PIL image, from portrait.html."""
    url = "file:///" + MOCKUPS.replace("\\", "/") + "/portrait.html?t=" + tower_id + "&s=4"
    dom = subprocess.run(
        [browser(), "--headless=new", "--disable-gpu", "--allow-file-access-from-files",
         "--virtual-time-budget=20000", "--dump-dom", url],
        capture_output=True, text=True, timeout=120).stdout
    m = re.search(r'<pre id="out">(.*?)</pre>', dom, re.S)
    if not m or m.group(1).startswith("ERROR") or not m.group(1).strip():
        raise RuntimeError(tower_id + ": nothing rendered")
    tiers = []
    for line in m.group(1).strip().splitlines():
        _, data = line.split("|", 1)
        raw = base64.b64decode(data.split(",", 1)[1])
        tiers.append(Image.open(io.BytesIO(raw)).convert("RGBA"))
    return tiers


def sniper_tiers():
    """The three Sniper Nest tiers with their gunners, keyed off the concept's magenta."""
    rgb = np.asarray(Image.open(os.path.join(RAW_TOWERS, "sniper_nest_concept.png")).convert("RGB"))
    return [poses.to_pil(fig) for fig in poses.split_three(poses.magenta_key(rgb))]


def squad_picture(soldier):
    figures = poses.load(soldier, "idle")
    if figures is None:
        raise RuntimeError(soldier + ": no idle pose sheet")
    return poses.to_pil(figures[0])  # S, toward the camera


def bbox(img):
    a = np.asarray(img)[..., 3] > 8
    ys, xs = np.nonzero(a)
    return xs.min(), ys.min(), xs.max() + 1, ys.max() + 1


def frame_all(images):
    """Fit every image into SIZE x SIZE with one shared scale and one shared ground line.

    Each image is cut to its own content, then all are scaled by the factor that lets the largest
    fit, centred sideways and standing on the same bottom line, so tiers keep their relative size."""
    crops = [img.crop(bbox(img)) for img in images]
    inner = SIZE * (1 - 2 * MARGIN)
    scale = min(inner / max(c.width for c in crops), inner / max(c.height for c in crops))
    out = []
    for crop in crops:
        w, h = max(1, round(crop.width * scale)), max(1, round(crop.height * scale))
        pic = poses.premult_resize(crop, (w, h))
        canvas = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
        bottom = round(SIZE * (1 - MARGIN))
        canvas.alpha_composite(pic, ((SIZE - w) // 2, bottom - h))
        out.append(canvas)
    return out


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--preview", help="also write a contact sheet of every picture here")
    args = parser.parse_args()
    os.makedirs(OUT, exist_ok=True)

    written = []
    towers = {folder: render_code_tower(tid) for folder, tid in CODE_TOWERS.items()}
    towers["SniperNest"] = sniper_tiers()
    for folder, tiers in towers.items():
        for tier, img in enumerate(frame_all(tiers)):
            path = os.path.join(OUT, f"tower_{folder}_t{tier}.png")
            img.save(path)
            written.append(path)
    squads = frame_all([squad_picture(s) for s in SQUADS.values()])
    for name, img in zip(SQUADS, squads):
        path = os.path.join(OUT, f"squad_{name}.png")
        img.save(path)
        written.append(path)
    print(f"wrote {len(written)} pictures to {os.path.relpath(OUT, ROOT)}")

    if args.preview:
        os.makedirs(args.preview, exist_ok=True)
        cols = 6
        thumb = 256
        rows = (len(written) + cols - 1) // cols
        sheet = Image.new("RGBA", (cols * thumb, rows * thumb), (24, 20, 34, 255))
        for i, path in enumerate(written):
            img = Image.open(path).resize((thumb, thumb), Image.LANCZOS)
            sheet.alpha_composite(img, ((i % cols) * thumb, (i // cols) * thumb))
        sheet.save(os.path.join(args.preview, "collection_portraits.png"))


if __name__ == "__main__":
    main()
