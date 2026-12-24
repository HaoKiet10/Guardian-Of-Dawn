"""Campaign map screen backdrop: the expedition's regional map, painted on the war table at night.

Laid out on the 1920x1080 menu reference so the land sits under the five map cards
(MainMenuSceneBuilder spots): Dawnhold in the south-west, the green outskirts, the harbour
bay, the old town on the river, the white plains on the coast, the observatory in the
snowy north-east under the wax light. Art bible: #2c2240 outlines, top-left warm light,
3 tones a colour, background darker and less saturated than the cards on it; only the
threat (the north-east light) gets the sickly warm.

Usage: python make_campaign_board.py
Outputs: design/assets/menu/campaign_board.png (1920x1080) + campaign_board_preview.png
"""
import math
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "design" / "assets" / "menu"

W, H = 1920, 1080
S = 2
SW, SH = W * S, H * S
RNG = np.random.default_rng(20261224)

OUTLINE = (44, 34, 64)
AMBER = (242, 163, 58)

# muted night palette (base, light, shade)
GRASS = ((78, 98, 74), (104, 124, 88), (54, 70, 60))
EARTH = ((104, 92, 76), (132, 116, 90), (74, 64, 60))
SNOW = ((136, 142, 150), (170, 174, 180), (102, 106, 122))
SEA = ((30, 46, 68), (46, 72, 92), (20, 30, 50))
ROCK = ((92, 96, 112), (128, 132, 146), (62, 62, 82))
FOREST = ((46, 72, 58), (70, 98, 70), (32, 48, 46))
PINE = ((52, 74, 78), (78, 102, 100), (34, 50, 60))

# the menu's cards on the 1920x1080 reference (centre of each node, y down), from MainMenuSceneBuilder
SPOTS = [(-560, -90), (-210, -290), (70, 40), (420, -230), (690, 130)]
START = (-790, -300)


def to_screen(p):
    return 960 + p[0], 540 - p[1]


CARDS = []   # (x0, y0, x1, y1) of each card photo
LABELS = []  # name + status under each card
for sp in SPOTS:
    cx, cy = to_screen(sp)
    CARDS.append((cx - 150, cy - 130, cx + 150, cy + 50))
    LABELS.append((cx - 210, cy + 50, cx + 210, cy + 132))
DAWNHOLD = to_screen(START)
HEADER = (120, 40, 900, 190)
BACK = (140, 950, 440, 1050)


def sc(v):
    return v * S


# ------------------------------------------------------------------ noise
def fbm(octaves=5, base=6, persistence=0.5, seed=0):
    rng = np.random.default_rng(seed)
    out = np.zeros((SH, SW), np.float32)
    amp, total = 1.0, 0.0
    for o in range(octaves):
        n = base * 2 ** o
        small = rng.random((max(2, int(n * H / W)) + 2, n + 2)).astype(np.float32)
        im = Image.fromarray(small, "F").resize((SW + SW // n * 2, SH + SH // n * 2), Image.BICUBIC)
        a = np.asarray(im)[SH // n // 2:SH // n // 2 + SH, SW // n // 2:SW // n // 2 + SW]
        out += a * amp
        total += amp
        amp *= persistence
    return out / total


YY, XX = np.mgrid[0:SH, 0:SW].astype(np.float32) / S  # in reference pixels


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def lerp_col(c0, c1, t):
    c0, c1 = np.array(c0, np.float32), np.array(c1, np.float32)
    return c0 + (c1 - c0) * t[..., None]


def poly_dist(points):
    """Distance (reference px) from every pixel to a polyline."""
    d = np.full((SH, SW), 1e9, np.float32)
    for (x0, y0), (x1, y1) in zip(points[:-1], points[1:]):
        dx, dy = x1 - x0, y1 - y0
        L2 = dx * dx + dy * dy
        t = np.clip(((XX - x0) * dx + (YY - y0) * dy) / L2, 0, 1)
        px, py = x0 + t * dx, y0 + t * dy
        d = np.minimum(d, np.hypot(XX - px, YY - py))
    return d


# ------------------------------------------------------------------ terrain
def coast_y(x):
    """South coastline (y of the shore) along x; the land is north of it."""
    xs = [0, 420, 520, 610, 700, 760, 830, 930, 1080, 1230, 1400, 1560, 1720, 1840, 1920]
    ys = [1250, 1180, 1010, 905, 880, 848, 872, 905, 930, 905, 845, 860, 790, 700, 650]
    return np.interp(x, xs, ys)


def build_land():
    n1 = fbm(6, 5, 0.55, seed=1)
    wobble = (n1 - 0.5) * 120
    h = coast_y(XX) - YY + wobble          # > 0 on land
    # a couple of islands off the coast
    for (ix, iy, r) in ((1040, 1030, 40), (1600, 1000, 34)):
        h = np.maximum(h, r - np.hypot(XX - ix, (YY - iy) * 1.6) + wobble * 0.7)
    land = h > 0
    land = ndimage.binary_opening(land, iterations=2)
    return land, n1


RIVER = [(1210, -20), (1170, 120), (1100, 250), (1080, 360), (1035, 470), (990, 590), (900, 660),
         (840, 735), (800, 820), (790, 870)]


# ------------------------------------------------------------------ glyphs
def avoid(x, y, pad=0):
    for x0, y0, x1, y1 in CARDS + LABELS + [HEADER, BACK]:
        if x0 - pad < x < x1 + pad and y0 - pad < y < y1 + pad:
            return True
    dx, dy = DAWNHOLD
    return abs(x - dx) < 120 + pad and abs(y - dy) < 110 + pad


def mountain(d, x, y, w, h, snowy, seed):
    r = np.random.default_rng(seed)
    x, y, w, h = sc(x), sc(y), sc(w), sc(h)
    peak = (x + r.uniform(-0.12, 0.12) * w, y - h)
    left, right = (x - w / 2, y), (x + w / 2, y)
    mid = (peak[0] + r.uniform(-0.05, 0.1) * w, y)
    pal = ROCK
    d.polygon([left, peak, mid], fill=pal[1])
    d.polygon([mid, peak, right], fill=pal[2])
    if snowy:
        k = r.uniform(0.32, 0.45)
        sl = (peak[0] + (left[0] - peak[0]) * k, peak[1] + (left[1] - peak[1]) * k)
        sr = (peak[0] + (right[0] - peak[0]) * k, peak[1] + (right[1] - peak[1]) * k)
        jag = [(sl[0] + (sr[0] - sl[0]) * t, sl[1] + (sr[1] - sl[1]) * t + (sc(7) if i % 2 else -sc(2)))
               for i, t in enumerate(np.linspace(0, 1, 6))]
        d.polygon([peak, sl] + jag[1:-1] + [sr], fill=SNOW[1])
        d.polygon([peak] + [p for p in jag[2:-1]] + [sr], fill=SNOW[0])
    d.line([left, peak, right], fill=OUTLINE, width=sc(3), joint="curve")
    d.line([peak, (peak[0] + (mid[0] - peak[0]) * 0.55, peak[1] + (mid[1] - peak[1]) * 0.55)], fill=OUTLINE,
           width=sc(2))


def tree(d, x, y, s, pine, snow_k):
    x, y, s = sc(x), sc(y), sc(s)
    if pine:
        pal = PINE
        d.polygon([(x, y - s * 1.5), (x - s * 0.62, y), (x + s * 0.62, y)], fill=OUTLINE)
        d.polygon([(x, y - s * 1.32), (x - s * 0.48, y - s * 0.08), (x, y - s * 0.08)], fill=pal[1])
        d.polygon([(x, y - s * 1.32), (x + s * 0.48, y - s * 0.08), (x, y - s * 0.08)], fill=pal[2])
        if snow_k > 0.5:
            d.polygon([(x, y - s * 1.32), (x - s * 0.2, y - s * 0.8), (x + s * 0.15, y - s * 0.9)], fill=SNOW[1])
    else:
        pal = FOREST
        d.ellipse((x - s * 0.6, y - s * 1.25, x + s * 0.6, y - s * 0.05), fill=OUTLINE)
        d.ellipse((x - s * 0.48, y - s * 1.13, x + s * 0.48, y - s * 0.17), fill=pal[0])
        d.ellipse((x - s * 0.4, y - s * 1.08, x + s * 0.18, y - s * 0.5), fill=pal[1])


def house(d, x, y, s, ruined, seed):
    r = np.random.default_rng(seed)
    x, y, s = sc(x), sc(y), sc(s)
    w = s * r.uniform(0.9, 1.4)
    d.rectangle((x - w / 2 - sc(2), y - s * 0.7 - sc(2), x + w / 2 + sc(2), y + sc(2)), fill=OUTLINE)
    d.rectangle((x - w / 2, y - s * 0.7, x + w / 2, y), fill=EARTH[1] if not ruined else ROCK[0])
    if ruined:
        bite = [(x - w * 0.1, y - s * 0.72), (x + w * 0.2, y - s * 0.35), (x + w / 2 + sc(3), y - s * 0.5),
                (x + w / 2 + sc(3), y - s * 0.75)]
        d.polygon(bite, fill=(0, 0, 0, 0))
        d.line(bite[:3], fill=OUTLINE, width=sc(2))
    else:
        d.polygon([(x - w / 2 - sc(4), y - s * 0.7), (x, y - s * 1.2), (x + w / 2 + sc(4), y - s * 0.7)],
                  fill=(128, 72, 64), outline=OUTLINE, width=sc(2))


def compass_rose(d, cx, cy, R):
    cx, cy, R = sc(cx), sc(cy), sc(R)
    d.ellipse((cx - R, cy - R, cx + R, cy + R), outline=AMBER + (120,), width=sc(2))
    d.ellipse((cx - R * 0.78, cy - R * 0.78, cx + R * 0.78, cy + R * 0.78), outline=AMBER + (70,), width=sc(1))
    for k in range(32):
        a = 2 * math.pi * k / 32
        r0 = R * (0.86 if k % 4 else 0.8)
        d.line((cx + math.cos(a) * r0, cy + math.sin(a) * r0, cx + math.cos(a) * R, cy + math.sin(a) * R),
               fill=AMBER + (110,), width=sc(2))
    for k in range(8):
        a = -math.pi / 2 + k * math.pi / 4
        L = R * (0.95 if k % 2 == 0 else 0.55)
        wd = R * (0.12 if k % 2 == 0 else 0.08)
        tip = (cx + math.cos(a) * L, cy + math.sin(a) * L)
        lft = (cx + math.cos(a - math.pi / 2) * wd, cy + math.sin(a - math.pi / 2) * wd)
        rgt = (cx + math.cos(a + math.pi / 2) * wd, cy + math.sin(a + math.pi / 2) * wd)
        lc = (226, 160, 84, 200) if k == 0 else (150, 158, 176, 170)
        sc_ = (176, 112, 60, 200) if k == 0 else (96, 104, 126, 170)
        d.polygon([lft, tip, (cx, cy)], fill=lc)
        d.polygon([rgt, tip, (cx, cy)], fill=sc_)
        d.line([lft, tip, rgt], fill=OUTLINE + (220,), width=sc(2))
    d.ellipse((cx - sc(6), cy - sc(6), cx + sc(6), cy + sc(6)), fill=AMBER + (220,), outline=OUTLINE, width=sc(2))
    d.text((cx - sc(5), cy - R - sc(26)), "N", fill=AMBER + (200,), font_size=sc(20))


def dawnhold_fort(d, cx, cy):
    """The outpost the expedition leaves from: a crenellated wall ring with lit windows."""
    cx, cy = sc(cx), sc(cy)
    rx, ry = sc(70), sc(40)
    d.ellipse((cx - rx - sc(14), cy - ry - sc(6), cx + rx + sc(14), cy + ry + sc(18)), fill=(40, 36, 50, 160))
    d.ellipse((cx - rx - sc(4), cy - ry - sc(4), cx + rx + sc(4), cy + ry + sc(4)), fill=OUTLINE)
    d.ellipse((cx - rx, cy - ry, cx + rx, cy + ry), fill=(112, 128, 150))
    d.ellipse((cx - rx + sc(12), cy - ry + sc(10), cx + rx - sc(12), cy + ry - sc(8)), fill=OUTLINE)
    d.ellipse((cx - rx + sc(16), cy - ry + sc(14), cx + rx - sc(16), cy + ry - sc(10)), fill=(70, 66, 74))
    for k in range(14):  # merlons
        a = 2 * math.pi * k / 14
        x, y = cx + math.cos(a) * (rx - sc(4)), cy + math.sin(a) * (ry - sc(3))
        d.rectangle((x - sc(5), y - sc(9), x + sc(5), y), fill=(150, 164, 186), outline=OUTLINE, width=sc(2))
    for (dx, dy) in ((-28, -6), (6, -14), (30, 2), (-6, 10)):  # roofs + lit windows inside
        x, y = cx + sc(dx), cy + sc(dy)
        d.rectangle((x - sc(10), y - sc(8), x + sc(10), y + sc(6)), fill=(96, 84, 80), outline=OUTLINE, width=sc(2))
        d.rectangle((x - sc(3), y - sc(3), x + sc(3), y + sc(3)), fill=(255, 200, 110))


# ------------------------------------------------------------------ main
def main():
    OUT.mkdir(parents=True, exist_ok=True)
    land, n1 = build_land()
    n2 = fbm(5, 10, 0.55, seed=2)
    n3 = fbm(4, 40, 0.6, seed=3)

    # river: cut through the land, wider toward the sea
    rd = poly_dist([(x + 0, y) for x, y in RIVER])
    rwidth = 5 + 9 * np.clip(YY / 870, 0, 1) + (n2 - 0.5) * 6
    river = (rd < rwidth) & (YY < 880)
    water = (~land) | river

    # biomes on land: green west, earth around the old town, snow east and north
    snow_k = smoothstep(1120, 1420, XX + (n1 - 0.5) * 260 - np.clip(500 - YY, 0, 500) * 0.5)
    earth_k = np.clip(smoothstep(0.66, 0.8, n2) * 0.8 + (n3 - 0.5) * 0.4 + np.exp(-((XX - 1030) ** 2 + (YY - 470) ** 2) / (2 * 190 ** 2)) * 0.9,
                      0, 1) * (1 - snow_k)
    shade = (n3 - 0.5) * 0.25 + (n1 - 0.5) * 1.1   # painted value variation
    lit = np.clip(0.5 + shade, 0, 1)
    lit = np.select([lit < 0.4, lit < 0.62], [0.0, 0.5], 1.0).astype(np.float32)  # 3 tones, cel-painted
    earth_k = (earth_k > 0.5).astype(np.float32)
    snow_k = smoothstep(0.42, 0.58, snow_k)

    grass = lerp_col(GRASS[2], GRASS[1], lit)
    earth = lerp_col(EARTH[2], EARTH[1], lit)
    snow = lerp_col(SNOW[2], SNOW[1], lit)
    landc = grass * (1 - earth_k[..., None]) + earth * earth_k[..., None]
    landc = landc * (1 - snow_k[..., None]) + snow * snow_k[..., None]

    # sea: deeper away from shore, ripple lines parallel to the coast
    dist_sea = ndimage.distance_transform_edt(water) / S
    dist_land = ndimage.distance_transform_edt(~water) / S
    depth = np.clip(dist_sea / 160, 0, 1)
    seac = lerp_col(SEA[1], SEA[2], depth)
    seac = seac * (0.95 + 0.1 * n3[..., None])
    for k, off in enumerate((16, 34, 58)):
        band = (np.abs(dist_sea - off - (n2 - 0.5) * 8) < 1.3) & ~river
        seac[band] = seac[band] * 0.6 + np.array(SEA[1], np.float32) * 0.4 + 10 * (3 - k)
    img = np.where(water[..., None], seac, landc)

    # shore: outline + a lighter beach rim, river banks the same
    shore = (dist_land > 0) & (dist_land < 2.6)
    beach = (~water) & (dist_sea < 0.1) & (dist_land < 0.1)
    rim = (~water) & (ndimage.distance_transform_edt(~water) / S < 7) & ~river
    img[rim & (snow_k < 0.5)] = img[rim & (snow_k < 0.5)] * 0.55 + np.array((150, 136, 104), np.float32) * 0.45
    img[rim & (snow_k >= 0.5)] = img[rim & (snow_k >= 0.5)] * 0.6 + np.array(SNOW[1], np.float32) * 0.4
    coast_line = (~water) & (ndimage.distance_transform_edt(~water) / S < 2.6)
    img[coast_line] = OUTLINE

    # contour lines on land (thin, dark, cartographic)
    hgt = n1 * 0.7 + n2 * 0.3 + snow_k * 0.15
    lv = hgt * 22
    contour = (np.abs(lv - np.round(lv)) < 0.045) & ~water
    img[contour] = img[contour] * 0.78

    canvas = Image.fromarray(np.clip(img, 0, 255).astype(np.uint8)).convert("RGBA")

    # roads: old roads between the stops, faint and worn (the amber route dashes sit on top in the UI)
    rd_layer = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    rdd = ImageDraw.Draw(rd_layer)
    stops = [DAWNHOLD] + [to_screen(p) for p in SPOTS]
    for (x0, y0), (x1, y1) in zip(stops[:-1], stops[1:]):
        pts = []
        for t in np.linspace(0, 1, 24):
            x = x0 + (x1 - x0) * t + math.sin(t * math.pi * 2 + x0) * 26 * math.sin(t * math.pi)
            y = y0 + (y1 - y0) * t + math.cos(t * math.pi * 3 + y0) * 18 * math.sin(t * math.pi)
            pts.append((sc(x), sc(y)))
        rdd.line(pts, fill=(36, 30, 40, 150), width=sc(9), joint="curve")
        rdd.line(pts, fill=(150, 132, 104, 120), width=sc(4), joint="curve")
    canvas.alpha_composite(rd_layer)

    gl = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    g = ImageDraw.Draw(gl)

    def on_land(x, y, margin=6):
        xi, yi = int(x * S), int(y * S)
        if not (0 <= xi < SW and 0 <= yi < SH):
            return False
        return not water[yi, xi] and dist_land[yi, xi] > margin

    # mountains: the northern range and the observatory's peaks (back to front)
    peaks = []
    tries = 0
    while len(peaks) < 70 and tries < 6000:
        tries += 1
        x, y = RNG.uniform(1080, 1960), RNG.uniform(40, 640)
        zone = (y < 210 + (x - 1080) * 0.18) or math.hypot(x - 1650, (y - 390) * 1.4) < 300
        if not zone or not on_land(x, y, 30) or avoid(x, y - 20, 20):
            continue
        if any(math.hypot(x - px, (y - py) * 1.6) < 62 for px, py, _ in peaks):
            continue
        peaks.append((x, y, RNG.uniform(70, 118)))
    for x, y, w in sorted(peaks, key=lambda p: p[1]):
        mountain(g, x, y, w, w * RNG.uniform(0.62, 0.85), snowy=x > 1180, seed=int(x * 7 + y))
    # a few low hills in the west
    for _ in range(14):
        x, y = RNG.uniform(60, 760), RNG.uniform(60, 330)
        if on_land(x, y, 20) and not avoid(x, y - 15, 20):
            mountain(g, x, y, RNG.uniform(56, 80), RNG.uniform(26, 38), False, int(x + y))

    # forests: clusters in the west, pines going snowy to the east
    fnoise = fbm(4, 8, 0.5, seed=4)
    trees = []
    for _ in range(9000):
        x, y = RNG.uniform(0, 1920), RNG.uniform(30, 1080)
        xi, yi = int(x * S), int(y * S)
        if fnoise[min(yi, SH - 1), min(xi, SW - 1)] < 0.56 or not on_land(x, y, 10) or avoid(x, y, 8):
            continue
        if rd[yi, xi] < 26 or math.hypot(x - 1030, y - 470) < 220:
            continue
        if any(abs(x - tx) < 13 and abs(y - ty) < 10 for tx, ty in trees[-60:]):
            continue
        trees.append((x, y))
    for x, y in sorted(trees, key=lambda p: p[1]):
        sk = float(snow_k[int(y * S), int(x * S)])
        tree(g, x, y, RNG.uniform(14, 20), pine=sk > 0.35 or y < 260, snow_k=sk)

    # villages in the outskirts, ruins round the old town, piers in the harbour
    for (vx, vy, n, ruined) in ((560, 470, 7, False), (230, 420, 5, False), (640, 640, 5, False),
                                (1030, 470, 26, True), (1250, 560, 5, True), (1460, 580, 4, True)):
        spread = 150 if ruined and n > 10 else 60
        for k in range(n):
            x, y = vx + RNG.normal(0, spread * 0.55), vy + RNG.normal(0, spread * 0.4)
            if on_land(x, y, 8) and not avoid(x, y, 4) and rd[int(y * S), int(x * S)] > 14:
                house(g, x, y, RNG.uniform(14, 22), ruined, int(x * 13 + y))
    for k, px in enumerate((690, 726, 812, 846)):
        py = coast_y(px) - 4
        g.rectangle((sc(px - 5), sc(py - 4), sc(px + 5), sc(py + 46 + 8 * (k % 2))), fill=OUTLINE)
        g.rectangle((sc(px - 2), sc(py - 2), sc(px + 2), sc(py + 43 + 8 * (k % 2))), fill=(132, 108, 80))

    dawnhold_fort(g, DAWNHOLD[0] + 6, DAWNHOLD[1] - 52)
    compass_rose(g, 1755, 965, 74)
    canvas.alpha_composite(gl)

    # ---------------------------------------------------------- light & paper
    a = np.asarray(canvas.convert("RGB")).astype(np.float32)
    # paper grain + soft blotches
    grain = (RNG.random((SH, SW)).astype(np.float32) - 0.5) * 10
    a += grain[..., None]
    a *= (0.92 + 0.12 * fbm(3, 3, 0.5, seed=5))[..., None]
    # night: cool everything, then the desk lamp warms the upper left
    night = np.array((0.62, 0.66, 0.84), np.float32)
    a *= night
    lamp = np.exp(-(((XX - 260) / 900) ** 2 + ((YY - 200) / 700) ** 2))
    a += (np.array((255, 170, 80), np.float32) * 0.34)[None, None, :] * lamp[..., None] * (a / 140 + 0.15)
    # the wax light on the north-east horizon (the threat: sickly warm, pale)
    wax = np.exp(-(((XX - 1980) / 560) ** 2 + ((YY + 60) / 380) ** 2))
    a += np.array((230, 214, 150), np.float32)[None, None, :] * (wax * 0.42)[..., None]
    # keep labels readable: darken under the card names and the header / back button
    dark = np.zeros((SH, SW), np.float32)
    for x0, y0, x1, y1 in LABELS + [HEADER, BACK]:
        cx, cy, rx, ry = (x0 + x1) / 2, (y0 + y1) / 2, (x1 - x0) / 2 + 60, (y1 - y0) / 2 + 40
        dark = np.maximum(dark, np.exp(-(((XX - cx) / rx) ** 2 + ((YY - cy) / ry) ** 2)))
    a *= (1 - 0.26 * dark)[..., None]
    # vignette: the table's edges fall into the dark
    v = np.hypot((XX - 960) / 1150, (YY - 540) / 720)
    a *= np.clip(1.15 - v ** 2.2 * 0.75, 0.25, 1)[..., None]

    im = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).convert("RGBA")

    # blueprint grid + map border on top, faint
    over = Image.new("RGBA", im.size, (0, 0, 0, 0))
    o = ImageDraw.Draw(over)
    for x in range(0, W + 1, 60):
        o.line((sc(x), 0, sc(x), SH), fill=(150, 170, 200, 38 if x % 240 else 60), width=sc(1))
    for y in range(0, H + 1, 60):
        o.line((0, sc(y), SW, sc(y)), fill=(150, 170, 200, 38 if y % 240 else 60), width=sc(1))
    m = 22
    o.rectangle((sc(m), sc(m), SW - sc(m), SH - sc(m)), outline=(232, 220, 196, 70), width=sc(2))
    o.rectangle((sc(m + 8), sc(m + 8), SW - sc(m + 8), SH - sc(m + 8)), outline=(232, 220, 196, 40), width=sc(1))
    for x in range(m + 8, W - m - 8, 30):  # scale ticks along the border
        L = 10 if (x - m - 8) % 120 == 0 else 5
        for yb, sgn in ((m + 8, 1), (H - m - 8, -1)):
            o.line((sc(x), sc(yb), sc(x), sc(yb + sgn * L)), fill=(232, 220, 196, 60), width=sc(1))
    im.alpha_composite(over)

    out = im.convert("RGB").resize((W, H), Image.LANCZOS)
    out.save(OUT / "campaign_board.png")

    # review mock-up: the cards' outlines and labels where the UI puts them
    prev = out.convert("RGBA")
    pd = ImageDraw.Draw(prev)
    for (x0, y0, x1, y1), (lx0, ly0, lx1, ly1) in zip(CARDS, LABELS):
        pd.rectangle((x0, y0, x1, y1), outline=AMBER, width=3)
        pd.rectangle((lx0 + 60, ly0 + 6, lx1 - 60, ly0 + 40), outline=(233, 228, 218, 120), width=1)
    prev.convert("RGB").save(OUT / "campaign_board_layout_check.png")
    print("done ->", OUT)


if __name__ == "__main__":
    main()
