"""Draws the build-plot marker art into Assets/Art/Maps/Shared:

  plot_flag.png           small pennant planted on an empty foundation (64x72, pole base at x 21, y 66)
  plot_select_ring.png    selection ring: amber band with a cream inner line and a thin dark rim
  plot_select_arcs.png    three tapered light arcs that turn around the ring
  plot_select_fill.png    soft amber light that gets stronger toward the ring
  plot_select_ripple.png  thin cream ring that grows out and fades
  plot_tower_shadow.png   soft dark ground shadow under a standing structure

The selection sprites are circles (256 px = 1 unit at 256 PPU); the level builder squashes their parent into
an ellipse that fits the painted dirt clearing, so the band reads thinner at top and bottom like a ground ring.
Run from the repo root: python Tools/ArtGen/build_plot_marker_art.py
"""
import os

import numpy as np
from PIL import Image, ImageDraw

OUT = 'Assets/Art/Maps/Shared'
AMBER = np.array([242, 163, 58], float)
CREAM = np.array([255, 230, 170], float)
DARK = np.array([58, 36, 16], float)


def flag():
    s, w, h = 8, 64, 72
    im = Image.new('RGBA', (w * s, h * s), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    k = lambda pts: [(x * s, y * s) for x, y in pts]
    d.ellipse(k([(10, 63), (34, 70)]), fill=(40, 28, 18, 90))
    for cx, cy, r in ((14, 66, 2.2), (28, 67, 1.8), (31, 64, 1.5)):
        d.ellipse(k([(cx - r, cy - r), (cx + r, cy + r)]), fill=(120, 112, 100, 255), outline=(60, 52, 44, 255), width=s)
    d.rounded_rectangle(k([(19, 6), (23, 67)]), radius=2 * s, fill=(112, 76, 44, 255), outline=(52, 34, 20, 255), width=s)
    d.line(k([(20.5, 8), (20.5, 64)]), fill=(156, 112, 70, 255), width=s)
    d.ellipse(k([(17.5, 2.5), (24.5, 9.5)]), fill=(232, 190, 90, 255), outline=(110, 74, 30, 255), width=s)
    pennant = [(23, 9), (40, 11), (58, 17), (44, 22), (40, 27), (23, 30)]
    d.polygon(k(pennant), fill=(52, 150, 138, 255))
    d.polygon(k([(23, 9), (40, 11), (58, 17), (40, 17), (23, 17)]), fill=(84, 186, 170, 255))
    d.line(k(pennant + [pennant[0]]), fill=(22, 70, 64, 255), width=int(1.4 * s), joint='curve')
    d.line(k([(23, 31), (23, 8)]), fill=(52, 34, 20, 255), width=s)
    im.resize((w, h), Image.LANCZOS).save(os.path.join(OUT, 'plot_flag.png'))


# ---------- selection: polar fields on a supersampled grid, in units (sprite spans -0.5..0.5) ----------
N, SS = 256, 4
c = (np.arange(N * SS) + 0.5) / (N * SS) - 0.5
X, Y = np.meshgrid(c, -c)
R = np.hypot(X, Y)
T = np.arctan2(Y, X)


def band(r0, half, soft):
    return np.clip((half - np.abs(R - r0)) / soft + 0.5, 0, 1)


def save(name, rgb, a):
    img = np.dstack([rgb * a[..., None], a])  # premultiply so downsampling keeps clean edges
    small = np.asarray(Image.fromarray((img * 255).clip(0, 255).astype(np.uint8), 'RGBA')
                       .resize((N, N), Image.BOX)).astype(float) / 255
    alpha = small[..., 3:4]
    rgb = np.where(alpha > 0, small[..., :3] / np.maximum(alpha, 1e-6), 0)
    out = np.dstack([rgb, alpha]).clip(0, 1)
    Image.fromarray((out * 255).astype(np.uint8), 'RGBA').save(os.path.join(OUT, name))


def ring():
    rim = band(0.40, 0.017, 0.003)
    core = band(0.40, 0.011, 0.003)
    inner = band(0.393, 0.003, 0.002)
    rgb = np.ones(R.shape + (3,)) * DARK
    rgb = rgb * (1 - core[..., None]) + AMBER * core[..., None]
    rgb = rgb * (1 - inner[..., None]) + CREAM * inner[..., None]
    save('plot_select_ring.png', rgb / 255, rim * 0.95)


def arcs():
    a = np.zeros_like(R)
    for k in range(3):
        mid = k * 2 * np.pi / 3
        d = np.angle(np.exp(1j * (T - mid)))  # signed angular distance to the arc centre
        taper = np.clip(1 - np.abs(d) / np.radians(26), 0, 1) ** 0.7
        a = np.maximum(a, taper)
    thick = 0.004 + 0.007 * a
    shape = np.clip((thick - np.abs(R - 0.452)) / 0.004 + 0.5, 0, 1) * (a > 0)
    save('plot_select_arcs.png', np.ones(R.shape + (3,)) * CREAM / 255, shape * a)


def fill():
    a = np.clip((R - 0.05) / 0.35, 0, 1) ** 2.0 * (R < 0.40) * 0.6
    a *= np.clip((0.40 - R) / 0.01, 0, 1)
    save('plot_select_fill.png', np.ones(R.shape + (3,)) * AMBER / 255, a)


def ripple():
    save('plot_select_ripple.png', np.ones(R.shape + (3,)) * CREAM / 255, band(0.40, 0.004, 0.003))


def shadow():
    a = np.clip(1 - R / 0.48, 0, 1) ** 1.6 * 0.55
    save('plot_tower_shadow.png', np.ones(R.shape + (3,)) * np.array([40, 26, 14]) / 255, a)


if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    flag()
    ring()
    arcs()
    fill()
    ripple()
    shadow()
    print('plot marker art written to', OUT)
