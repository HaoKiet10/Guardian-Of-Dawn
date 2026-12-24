"""Fit the ending's painted pictures to the screen.

Reads Tools/ArtGen/source/ending/scene_<name>.png (any size) and writes
Assets/Art/CureItems/Resources/CureItems/Ending_<Name>.jpg, 1920 x 1080: the middle of each picture, cut to 16:9.
Lab is the room behind the brewing; the others are the film of the last part, in the order CampaignEnding.Film()
shows them.

    python Tools/ArtGen/build_ending_scenes.py
"""
import os

from PIL import Image

HERE = os.path.dirname(__file__)
SOURCE = os.path.join(HERE, "source", "ending")
OUT = os.path.join(HERE, "..", "..", "Assets", "Art", "CureItems", "Resources", "CureItems")
NAMES = ["Lab", "Convoy", "Rain", "Thaw", "Awake", "Colossus", "Dawn"]
SIZE = (1920, 1080)


def main():
    for name in NAMES:
        source = os.path.join(SOURCE, f"scene_{name.lower()}.png")
        if not os.path.exists(source):
            print(f"Ending_{name}: no {os.path.basename(source)}, skipped")
            continue
        picture = Image.open(source).convert("RGB")
        w, h = picture.size
        if w * SIZE[1] > h * SIZE[0]:
            cut = round(h * SIZE[0] / SIZE[1])
            picture = picture.crop(((w - cut) // 2, 0, (w - cut) // 2 + cut, h))
        else:
            cut = round(w * SIZE[1] / SIZE[0])
            picture = picture.crop((0, (h - cut) // 2, w, (h - cut) // 2 + cut))
        picture.resize(SIZE, Image.LANCZOS).save(os.path.join(OUT, f"Ending_{name}.jpg"), quality=90)
        print(f"Ending_{name}: from {w} x {h}")


if __name__ == "__main__":
    main()
