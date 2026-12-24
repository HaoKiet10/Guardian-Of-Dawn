"""The pictures of the five lands in the ending's last part (CampaignEnding).

Reads one 1920 x 1080 capture of each campaign map as it stands defended (towers built, squads posted, no HUD,
no wax), named land_<Scene>_night.jpg, and writes Assets/Art/CureItems/Resources/CureItems/Land_<Scene>.jpg:
640 x 360, a little brighter and richer, since the game dims them itself for the night.

    python Tools/ArtGen/build_ending_lands.py <folder with the captures>
"""
import os
import sys

from PIL import Image, ImageEnhance

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Art", "CureItems", "Resources", "CureItems")
SCENES = ("Outskirts", "Harbor", "OldTown", "WhitePlains", "Observatory")


def main(folder):
    for scene in SCENES:
        picture = Image.open(os.path.join(folder, "land_%s_night.jpg" % scene)).convert("RGB")
        picture = picture.resize((640, 360), Image.LANCZOS)
        picture = ImageEnhance.Brightness(picture).enhance(1.1)
        picture = ImageEnhance.Color(picture).enhance(1.12)
        path = os.path.join(OUT, "Land_%s.jpg" % scene)
        picture.save(path, quality=92)
        print("wrote", os.path.normpath(path))


if __name__ == "__main__":
    main(sys.argv[1])
