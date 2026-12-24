"""Split the serum vial's picture into the two layers the game fills.

Reads Tools/ArtGen/source/ending/vial.png (the vial alone, full of serum, transparent around it) and writes to
Assets/Art/CureItems/Resources/CureItems:
  Vial.png        the vial with its glass cut out
  VialLiquid.png  what is in the glass, in grey, to be tinted and filled from the bottom
Prints where the glass starts and ends up the vial's height: GlassBottom and GlassTop in CampaignEnding.cs.

    python Tools/ArtGen/build_serum_vial.py
"""
import os

import numpy as np
from PIL import Image
from scipy import ndimage as nd

HERE = os.path.dirname(__file__)
SOURCE = os.path.join(HERE, "source", "ending", "vial.png")
OUT = os.path.join(HERE, "..", "..", "Assets", "Art", "CureItems", "Resources", "CureItems")
HEIGHT = 820


def main():
    picture = Image.open(SOURCE).convert("RGBA")
    box = picture.getchannel("A").point(lambda v: 255 if v > 24 else 0).getbbox()
    picture = picture.crop(box)
    picture = picture.resize((round(picture.width * HEIGHT / picture.height), HEIGHT), Image.LANCZOS)
    a = np.asarray(picture).astype(float)
    red, green, blue, alpha = a[..., 0], a[..., 1], a[..., 2], a[..., 3]
    h, w = alpha.shape
    # The serum is the warm colour (yellow, cream, and orange where the glass shades it) that the dark outline
    # closes off around the picture's middle.
    serum = (alpha > 200) & (red > 150) & (red > blue + 50)
    labels, _ = nd.label(serum)
    glass = nd.binary_fill_holes(nd.binary_closing(labels == labels[h // 2, w // 2], iterations=3))
    ys = np.where(glass)[0]
    # A little under the outline, so no gap shows between the two layers.
    under = nd.binary_dilation(glass, iterations=3)
    soft = nd.gaussian_filter(glass.astype(float), 0.8)

    frame = a.copy()
    frame[..., 3] = alpha * (1 - soft)
    Image.fromarray(frame.astype(np.uint8)).save(os.path.join(OUT, "Vial.png"))

    grey = 0.299 * red + 0.587 * green + 0.114 * blue
    lo, hi = np.percentile(grey[glass], (3, 99))
    grey = np.clip(0.6 + 0.4 * (grey - lo) / (hi - lo), 0, 1) * 255
    # Under the outline the picture is dark: carry the serum's own tone out to it.
    near = nd.distance_transform_edt(~glass, return_distances=False, return_indices=True)
    grey = grey[near[0], near[1]]
    liquid = np.dstack([grey, grey, grey, under * 255.0])
    Image.fromarray(liquid.astype(np.uint8)).save(os.path.join(OUT, "VialLiquid.png"))
    print(f"vial {w} x {h} (width / height {w / h:.3f}), glass from {1 - (ys.max() + 1) / h:.3f} to {1 - ys.min() / h:.3f} of its height")


if __name__ == "__main__":
    main()
