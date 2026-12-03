"""Split a row of figures that touch each other (a rifle barrel against the next figure's cloak).

The outline is shaved off with a min filter so most figures come apart, cut lines given by hand
separate the pairs that still touch, and every pixel then goes to the figure it reaches first
walking through opaque pixels (cut lines are walls). Needs only numpy and Pillow.
"""
from collections import deque

import numpy as np
from PIL import Image, ImageFilter

import build_squads_from_poses as sq


def split_touching(rgba, n, cuts=(), erode=11, factor=2):
    """rgba: float RGBA from sq.magenta_key. cuts: list of functions y -> x (raw px); a pixel left of a
    cut can never join a figure right of it. Returns n crops, left to right."""
    al = rgba[..., 3]
    H, W = al.shape
    h, w = H // factor, W // factor
    solid = al[:h * factor, :w * factor].reshape(h, factor, w, factor).max(axis=(1, 3)) > 0.3

    # side of every cut for every pixel (small grid)
    ys = (np.arange(h) * factor + factor / 2)[:, None]
    xs = (np.arange(w) * factor + factor / 2)[None, :]
    sides = [xs >= np.array([[cut(y)] for y in ys[:, 0]]) for cut in cuts]

    mask = Image.fromarray((al > 0.5).astype(np.uint8) * 255).filter(ImageFilter.MinFilter(erode))
    core = np.asarray(mask.reduce(factor))[:h, :w] > 127
    for side in sides:  # cuts also split the cores
        edge = np.zeros_like(core)
        edge[:, 1:] = side[:, 1:] != side[:, :-1]
        edge[1:, :] |= side[1:, :] != side[:-1, :]  # steps in the cut run across rows
        core &= ~edge
    labels, sizes = sq.components(core)
    order = np.argsort(sizes[1:])[::-1] + 1
    if len(order) < n:
        raise ValueError(f"found {len(order)} cores, expected {n}")
    mains = sorted(order[:n], key=lambda k: np.nonzero(labels == k)[1].mean())

    owner = np.full((h, w), -1, np.int32)
    q = deque()
    for i, k in enumerate(mains):
        for y, x in zip(*np.nonzero(labels == k)):
            owner[y, x] = i
            q.append((y, x))
    while q:
        y, x = q.popleft()
        o = owner[y, x]
        for yy, xx in ((y - 1, x), (y + 1, x), (y, x - 1), (y, x + 1)):
            if 0 <= yy < h and 0 <= xx < w and solid[yy, xx] and owner[yy, xx] < 0:
                if any(side[yy, xx] != side[y, x] for side in sides):
                    continue
                owner[yy, xx] = o
                q.append((yy, xx))

    full = np.repeat(np.repeat(owner, factor, axis=0), factor, axis=1)
    pad = np.full((H, W), -1, np.int32)
    pad[:h * factor, :w * factor] = full
    figures = []
    for i in range(n):
        part = rgba.copy()
        part[..., 3] = np.where(pad == i, al, 0)
        yy, xx = np.nonzero(part[..., 3] > 0.02)
        figures.append(part[yy.min():yy.max() + 1, xx.min():xx.max() + 1])
    return figures
