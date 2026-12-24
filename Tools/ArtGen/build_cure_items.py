"""Split the painted cure item pictures into layers the game can animate.

Reads the flat pictures (NL1..NL5 and Serum, 1672 x 940) from a folder and writes to
Assets/Art/CureItems/Resources/CureItems:
  NLx.png       the picture with the item removed (the halo behind it filled in)
  NLx_item.png  the item alone, transparent, cropped to ITEM_BOX (the same box for all five)
  Serum.png     unchanged
  Vial.png      the serum vial's body with its glass cut out, and VialLiquid.png, the glass's contents in
                grey, to be tinted and filled from the bottom

    python Tools/ArtGen/build_cure_items.py <folder with the flat pictures>
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage as nd

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Art", "CureItems", "Resources", "CureItems")
CENTER = (836, 366)
ITEM_BOX = (536, 30, 1136, 710)  # 600 x 680
VIAL_BOX = (708, 406, 968, 806)  # 260 x 400


# Where the outline is not closed: NL2's lamp, on the halo's edge, and NL4's left mount, crossed by the light
# beam. In ITEM_BOX pixels.
EXTRA = {2: [[(248, 50), (258, 36), (280, 29), (322, 29), (344, 36), (354, 50), (354, 100), (248, 100)]],
         4: [[(97, 264), (84, 274), (80, 290), (83, 378), (90, 396), (100, 405), (150, 408), (150, 264)]]}


def split(picture, extra=()):
    a = np.asarray(picture).astype(float)
    h, w, _ = a.shape
    yy, xx = np.mgrid[0:h, 0:w]
    r = np.hypot(xx - CENTER[0], yy - CENTER[1])
    # The item is what its thick dark violet outline closes off: from the bright halo around it, and where it
    # stands out over the halo's edge, from the night map (dark too, but never as dark and violet).
    smooth = np.dstack([nd.median_filter(a[..., c], 3) for c in range(3)])
    red, green, blue = smooth[..., 0], smooth[..., 1], smooth[..., 2]
    outline = (smooth.max(axis=2) < 66) & (green < red + 1) & (blue > green + 8)
    around = np.where(r < 286, smooth.max(axis=2) > 92, ~outline)
    labels, _ = nd.label(around)
    ring = labels[(r > 292) & (r < 306)]
    counts = np.bincount(ring[ring > 0])
    halo = np.isin(labels, np.where(counts > 60)[0])
    box = np.zeros((h, w), bool)
    box[ITEM_BOX[1]:ITEM_BOX[3], ITEM_BOX[0]:ITEM_BOX[2]] = True
    solid = ~halo & box
    for points in extra:
        solid |= np.asarray(polygon((w, h), [(x + ITEM_BOX[0], y + ITEM_BOX[1]) for x, y in points], 1)) > 128
    solid = nd.binary_opening(solid, iterations=6)
    labels, _ = nd.label(solid)
    mask = nd.binary_fill_holes(labels == labels[CENTER[1], CENTER[0]])
    return a, mask, r


def fill(a, mask, r):
    """The halo is round, so what is behind the item is the usual colour at that distance from its centre."""
    out = a.copy()
    hole = nd.binary_dilation(mask, iterations=7)
    ri = r.astype(int)
    profile = np.full((ri.max() + 1, 3), np.nan)
    for d in range(0, 460):
        sel = (ri == d) & ~hole
        if sel.sum() > 24:
            profile[d] = np.median(a[sel], axis=0)
    known = np.where(~np.isnan(profile[:, 0]))[0]
    for c in range(3):
        profile[:, c] = np.interp(np.arange(len(profile)), known, profile[known, c])
        profile[:, c] = nd.gaussian_filter1d(profile[:, c], 2)
    out[hole] = profile[ri[hole]]
    soft = nd.gaussian_filter(hole.astype(float), 3)[..., None]
    blur = np.dstack([nd.gaussian_filter(out[..., c], 3) for c in range(3)])
    return Image.fromarray(np.clip(np.where(hole[..., None], blur * soft + out * (1 - soft), a), 0, 255).astype(np.uint8))


def polygon(size, points, scale=4):
    m = Image.new("L", (size[0] * scale, size[1] * scale), 0)
    ImageDraw.Draw(m).polygon([(x * scale, y * scale) for x, y in points], fill=255)
    return m.resize(size, Image.LANCZOS)


def vial(picture):
    crop = picture.crop(VIAL_BOX)
    # Offsets from an earlier 360 x 520 study crop at (660, 360).
    at = lambda pts: [(x - 48, y - 46) for x, y in pts]
    body = polygon(crop.size, at([(102, 60), (110, 52), (250, 52), (258, 60), (258, 86), (283, 94), (290, 112), (299, 124), (299, 166),
        (288, 182), (288, 226), (278, 234), (278, 318), (294, 331), (305, 350), (305, 408), (258, 440), (102, 440), (52, 408), (52, 350),
        (65, 331), (79, 318), (79, 234), (66, 226), (66, 182), (52, 166), (52, 124), (66, 112), (72, 92), (102, 86)]))
    glass = polygon(crop.size, at([(113, 178), (247, 178), (247, 222), (254, 231), (268, 233), (268, 318), (250, 326), (230, 343), (220, 370),
        (133, 370), (123, 341), (103, 326), (88, 318), (88, 233), (106, 231), (113, 222)]))
    frame = crop.convert("RGBA")
    frame.putalpha(Image.fromarray(np.minimum(np.asarray(body), 255 - np.asarray(glass)).astype(np.uint8)))
    grey = np.asarray(crop.convert("L")).astype(float)
    inside = np.asarray(glass) > 128
    lo, hi = np.percentile(grey[inside], (3, 99))
    grey = np.clip(0.62 + 0.38 * (grey - lo) / (hi - lo), 0, 1) * 255
    liquid = Image.merge("RGBA", [Image.fromarray(grey.astype(np.uint8))] * 3 + [glass.filter(ImageFilter.MaxFilter(5))])
    return frame, liquid


def main():
    src = sys.argv[1]
    os.makedirs(OUT, exist_ok=True)
    for i in range(1, 6):
        picture = Image.open(os.path.join(src, f"NL{i}.png")).convert("RGB")
        a, mask, r = split(picture, EXTRA.get(i, ()))
        alpha = np.clip(nd.gaussian_filter(nd.binary_dilation(mask, iterations=1).astype(float), 1.0) * 255, 0, 255).astype(np.uint8)
        item = picture.convert("RGBA")
        item.putalpha(Image.fromarray(alpha))
        item.crop(ITEM_BOX).save(os.path.join(OUT, f"NL{i}_item.png"))
        fill(a, mask, r).save(os.path.join(OUT, f"NL{i}.png"))
        ys, xs = np.where(mask)
        print(f"NL{i}: item {xs.min()}..{xs.max()} x {ys.min()}..{ys.max()}")
    serum = Image.open(os.path.join(src, "Serum.png")).convert("RGB")
    serum.save(os.path.join(OUT, "Serum.png"))
    frame, liquid = vial(serum)
    frame.save(os.path.join(OUT, "Vial.png"))
    liquid.save(os.path.join(OUT, "VialLiquid.png"))


if __name__ == "__main__":
    main()
