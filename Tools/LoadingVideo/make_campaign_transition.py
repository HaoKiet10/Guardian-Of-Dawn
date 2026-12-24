"""New-campaign transition: the war-room iris shutter closes over the title, the compass
seal charts the route while the campaign map gets ready, then the iris opens on the map.

Same art bible as the Dawnhold gates (make_gate_transition.py): thick #2c2240 outline,
warm top-left light, painted teal steel, hazard stripes, amber lamps. The seal is a
compass over the campaign board's night-blue blueprint, so the wait already looks like
the screen it opens on.

    title screen -> 8 steel iris blades swirl shut -> compass seal drops in, bezel locks ->
    radar sweep + route ticks light up (loops while loading) -> needle points the way,
    seal sinks -> iris opens on the campaign map

Usage: python make_campaign_transition.py
Inputs: design/assets/transition/campaign/ref_title.png, ref_campaign_map.png (game-view captures)
Outputs: design/assets/transition/campaign/ (seal pieces + campaign_transition_preview.mp4)
"""
import math
import subprocess
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "design" / "assets" / "transition" / "campaign"
SFX = ROOT / "design" / "assets" / "transition" / "sfx"

W, H = 1920, 1080
S = 2
FPS = 30
CX, CY = W / 2, H / 2

OUTLINE = (44, 34, 64)
TEAL = ((58, 118, 124), (96, 160, 160), (34, 74, 86))
STEEL = ((112, 128, 150), (166, 182, 202), (72, 82, 106))
DARK_STEEL = ((70, 78, 98), (104, 114, 136), (46, 50, 70))
HAZARD = (234, 184, 58)
AMBER = (255, 190, 96)
NIGHT = (22, 24, 40)

N_BLADES = 8
SPAN = 2 * math.pi / N_BLADES
R_OPEN = math.hypot(W / 2, H / 2) + 90
SEAL_R = 190


def sc(v):
    return int(round(v * S))


def clamp01(x):
    return max(0.0, min(1.0, x))


def ease_in(x):
    return x ** 3


def ease_out(x):
    return 1 - (1 - x) ** 3


def ease_in_out(x):
    return 3 * x ** 2 - 2 * x ** 3


def back_out(x, k=1.9):
    x -= 1
    return 1 + (k + 1) * x ** 3 + k * x ** 2


# ------------------------------------------------------------------ iris
YY, XX = np.mgrid[0:H, 0:W].astype(np.float32)
XX -= CX
YY -= CY
ANG = np.mod(np.arctan2(YY, XX), 2 * math.pi)
SECTOR = np.floor(ANG / SPAN).astype(np.int32) % N_BLADES
LIGHT = np.array([-0.62, -0.78])  # top-left, screen y down


def blade_color(i, phi):
    """Each blade is lit by which way its face tips toward the top-left light."""
    a = i * SPAN + SPAN * 0.5 + phi
    facing = math.cos(a) * LIGHT[0] + math.sin(a) * LIGHT[1]
    k = 0.5 + 0.5 * facing
    base, light, shade = [np.array(c, np.float32) for c in TEAL]
    return shade + (light - shade) * (0.25 + 0.6 * k), base


def iris_layer(r, phi, rng_marks):
    """RGBA float layer of the 8 blades for aperture radius r and twist phi.

    Blade i covers the half-plane beyond the line at distance r along n(theta_i + phi).
    Stacking: in sector s, blade s is on top, then s-1, s-2 ... (each tail tucks under the
    next blade), and blade s+1 lies underneath them all, so no blade is ever cut off at a
    wedge line. Inner edge: outline, bevel, hazard band, outline, then painted teal with a
    rivet row.
    """
    rgb = np.zeros((H, W, 3), np.float32)
    alpha = np.zeros((H, W), np.float32)
    shadow = np.zeros((H, W), np.float32)
    hz = np.array(HAZARD, np.float32)
    ol = np.array(OUTLINE, np.float32)
    dts = []
    for i in range(N_BLADES):
        a = i * SPAN + phi + SPAN * 0.5
        nx, ny = math.cos(a), math.sin(a)
        dts.append((XX * nx + YY * ny - r, -XX * ny + YY * nx))
    for offset in (-1, 4, 3, 2, 1, 0):  # lowest first; offset = how many sectors behind its own
        for i in range(N_BLADES):
            d, t = dts[i]
            region = SECTOR == (i + offset) % N_BLADES
            m = region & (d >= 0)
            # every blade throws a soft shadow on whatever lies under its edge
            sh = region & (d < 0) & (d > -26)
            shadow[sh] = np.maximum(shadow[sh], (1 + d[sh] / 26) * 0.45)
            if not m.any():
                continue
            face, base = blade_color(i, phi)
            dd, tt = d[m], t[m]
            col = np.empty((dd.size, 3), np.float32)
            col[:] = face
            # painted texture: darker toward the blade's outer reach, crisp scratches, a plate seam
            col *= (0.88 + 0.12 * np.clip(dd / 260, 0, 1))[:, None]
            cell = 110.0
            cu, cv = np.floor(tt / cell), np.floor(dd / cell)
            h = np.mod(np.sin(cu * 12.9898 + cv * 78.233 + i * 3.1) * 43758.5453, 1.0)
            u, v = tt - cu * cell, dd - cv * cell
            sy0 = 25 + h * 60
            along = np.clip((u - 20) / 34, 0, 1)
            dist = np.abs(v - (sy0 - along * 12)) + np.where((u < 20) | (u > 54), 99, 0)
            scratch = (h < 0.45) & (dd > 120) & (dist < 1.4)
            col[scratch] = np.array(TEAL[1], np.float32)
            seam = (dd >= 236) & (dd < 241)
            col[seam] = ol
            col[(dd >= 241) & (dd < 245)] = np.array(TEAL[1], np.float32)
            stripe = (np.floor((tt + dd) / 30) % 2) == 0
            band_h = (dd >= 13) & (dd < 52)
            col[band_h] = np.where(stripe[band_h, None], hz, ol)
            col[(dd >= 7) & (dd < 13)] = np.array(STEEL[1], np.float32)
            col[(dd < 7) | ((dd >= 52) & (dd < 58))] = ol
            col[(dd >= 58) & (dd < 64)] = np.array(TEAL[1], np.float32)
            # rivet row riding on the blade
            rv = (dd > 78) & (dd < 100)
            if rv.any():
                u = np.mod(tt + 2000, 64) - 32
                v = dd - 89
                q = rv & (u * u + v * v < 11 * 11)
                q_in = rv & (u * u + v * v < 8 * 8)
                col[q] = ol
                col[q_in] = np.array(STEEL[0], np.float32)
                hi = rv & ((u + 2.5) ** 2 + (v + 2.5) ** 2 < 3.2 ** 2)
                col[hi] = np.array(STEEL[1], np.float32)
            rgb[m] = col
            alpha[m] = 1.0
            shadow[m] = 0.0
    rgb *= (1 - shadow)[..., None]
    return rgb, alpha, shadow


# ------------------------------------------------------------------ seal
def rivet(d, x, y, r=7):
    x, y, r = sc(x), sc(y), sc(r)
    d.ellipse((x - r - sc(2), y - r - sc(2), x + r + sc(2), y + r + sc(2)), fill=OUTLINE)
    d.ellipse((x - r, y - r, x + r, y + r), fill=STEEL[2])
    d.ellipse((x - r, y - r, x + r * 0.6, y + r * 0.6), fill=STEEL[0])
    d.ellipse((x - r * 0.6, y - r * 0.6, x - r * 0.1, y - r * 0.1), fill=STEEL[1])


def build_bezel(n_ticks=24):
    """Outer gear bezel of the compass seal (turns to lock). Returns image + tooth angle."""
    R0, R1, teeth = SEAL_R - 26, SEAL_R + 14, 20
    size = (R1 + 40) * 2
    img = Image.new("RGBA", (sc(size), sc(size)), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    c = sc(size) / 2
    pts = []
    for i in range(teeth * 4):
        a = 2 * math.pi * i / (teeth * 4)
        r = R1 + 18 if (i % 4) in (1, 2) else R1
        pts.append((c + math.cos(a) * sc(r), c + math.sin(a) * sc(r)))
    d.polygon(pts, fill=OUTLINE)
    inset = [(c + (x - c) * (1 - 7 / (R1 + 10)), c + (y - c) * (1 - 7 / (R1 + 10))) for x, y in pts]
    d.polygon(inset, fill=STEEL[0])
    d.ellipse((c - sc(R1 - 6), c - sc(R1 - 6), c + sc(R1 - 6), c + sc(R1 - 6)), fill=STEEL[1])
    d.ellipse((c - sc(R1 - 13), c - sc(R1 - 13), c + sc(R1 - 13), c + sc(R1 - 13)), fill=STEEL[0])
    d.ellipse((c - sc(R0 + 5), c - sc(R0 + 5), c + sc(R0 + 5), c + sc(R0 + 5)), fill=OUTLINE)
    d.ellipse((c - sc(R0 - 1), c - sc(R0 - 1), c + sc(R0 - 1), c + sc(R0 - 1)), fill=(0, 0, 0, 0))
    for i in range(6):
        a = 2 * math.pi * (i + 0.5) / 6
        rm = (R0 + R1) / 2
        rivet(d, (c + math.cos(a) * sc(rm)) / S, (c + math.sin(a) * sc(rm)) / S, 6)
    return img, 360 / teeth


def build_dial():
    """Night-blue blueprint dial with a compass rose and the Dawnhold sun at its heart."""
    R = SEAL_R - 26
    size = R * 2 + 8
    img = Image.new("RGBA", (sc(size), sc(size)), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    c = sc(size) / 2
    d.ellipse((c - sc(R), c - sc(R), c + sc(R), c + sc(R)), fill=NIGHT)
    grid = Image.new("RGBA", img.size, (0, 0, 0, 0))
    g = ImageDraw.Draw(grid)
    for k in range(-6, 7):  # blueprint grid like the campaign board
        w = sc(2) if k % 3 == 0 else sc(1)
        col = STEEL[0] + ((70,) if k % 3 == 0 else (34,))
        g.line((c + k * sc(26), 0, c + k * sc(26), img.height), fill=col, width=w)
        g.line((0, c + k * sc(26), img.width, c + k * sc(26)), fill=col, width=w)
    mask = Image.new("L", img.size, 0)
    ImageDraw.Draw(mask).ellipse((c - sc(R - 2), c - sc(R - 2), c + sc(R - 2), c + sc(R - 2)), fill=255)
    img.alpha_composite(Image.composite(grid, Image.new("RGBA", img.size, (0, 0, 0, 0)), mask))
    d = ImageDraw.Draw(img)
    # range rings
    for rr, a in ((R * 0.72, 90), (R * 0.46, 60)):
        d.ellipse((c - sc(rr), c - sc(rr), c + sc(rr), c + sc(rr)), outline=AMBER + (a,), width=sc(2))
    # compass rose: 4 long + 4 short points, split light/shade like the art bible
    for k in range(8):
        a = -math.pi / 2 + k * math.pi / 4
        L = R * (0.86 if k % 2 == 0 else 0.5)
        wdt = R * (0.13 if k % 2 == 0 else 0.09)
        tip = (c + math.cos(a) * sc(L), c + math.sin(a) * sc(L))
        lft = (c + math.cos(a - math.pi / 2) * sc(wdt), c + math.sin(a - math.pi / 2) * sc(wdt))
        rgt = (c + math.cos(a + math.pi / 2) * sc(wdt), c + math.sin(a + math.pi / 2) * sc(wdt))
        lightc = (250, 196, 110) if k == 0 else (STEEL[1] if k % 2 == 0 else STEEL[0])
        shadec = (214, 132, 70) if k == 0 else (STEEL[2] if k % 2 == 0 else DARK_STEEL[0])
        d.polygon([lft, tip, (c, c)], fill=lightc, outline=OUTLINE)
        d.polygon([rgt, tip, (c, c)], fill=shadec, outline=OUTLINE)
        d.line((lft, tip, rgt), fill=OUTLINE, width=sc(3))
    # Dawnhold sun hub
    sr = R * 0.2
    d.ellipse((c - sc(sr + 5), c - sc(sr + 5), c + sc(sr + 5), c + sc(sr + 5)), fill=OUTLINE)
    d.ellipse((c - sc(sr), c - sc(sr), c + sc(sr), c + sc(sr)), fill=(232, 158, 82))
    d.ellipse((c - sc(sr * 0.8), c - sc(sr * 0.85), c + sc(sr * 0.55), c + sc(sr * 0.5)), fill=(250, 196, 110))
    # route ticks round the rim (lit one by one while loading)
    return img, R


def build_needle():
    R = SEAL_R - 26
    size = sc(R * 2 + 8)
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    c = size / 2
    L = sc(R * 0.92)
    w = sc(11)
    # pointing up (north) at rotation 0
    d.polygon([(c - w, c), (c, c - L), (c + w, c), (c, c + sc(36))], fill=OUTLINE)
    d.polygon([(c - w + sc(5), c - sc(4)), (c, c - L + sc(12)), (c, c - sc(4))], fill=(255, 214, 140))
    d.polygon([(c + w - sc(5), c - sc(4)), (c, c - L + sc(12)), (c, c - sc(4))], fill=(226, 140, 72))
    d.polygon([(c - w + sc(5), c + sc(3)), (c, c + sc(28)), (c + w - sc(5), c + sc(3))], fill=STEEL[2])
    d.ellipse((c - sc(14), c - sc(14), c + sc(14), c + sc(14)), fill=OUTLINE)
    d.ellipse((c - sc(9), c - sc(9), c + sc(9), c + sc(9)), fill=STEEL[1])
    return img


def build_sweep(R):
    """Radar sweep: an amber fan that trails the needle (alpha only, tinted at draw)."""
    size = int(R * 2 + 8)
    yy, xx = np.mgrid[0:size, 0:size] - size / 2
    dist = np.sqrt(xx ** 2 + yy ** 2)
    ang = np.mod(np.arctan2(xx, -yy), 2 * math.pi)  # 0 at north, clockwise
    trail = np.clip(1 - (2 * math.pi - ang) / 1.4, 0, 1) ** 2  # brightest just behind 0
    trail = np.where(ang > 2 * math.pi - 1.4, trail, 0)
    a = trail * (dist < R - 4) * 0.55
    img = np.zeros((size, size, 4), np.uint8)
    img[..., 0], img[..., 1], img[..., 2] = AMBER
    img[..., 3] = (a * 255).astype(np.uint8)
    return Image.fromarray(img, "RGBA")


def build_glow(r):
    size = int(r * 2)
    yy, xx = np.mgrid[0:size, 0:size] - size / 2
    a = np.clip(1 - np.sqrt(xx ** 2 + yy ** 2) / r, 0, 1) ** 2.2
    img = np.zeros((size, size, 4), np.uint8)
    img[..., 0], img[..., 1], img[..., 2] = 255, 186, 92
    img[..., 3] = (a * 255).astype(np.uint8)
    return Image.fromarray(img, "RGBA")


def down(img):
    return img.resize((img.width // S, img.height // S), Image.LANCZOS)


def ticks_layer(R, lit, t):
    """24 route ticks on the dial rim; the first `lit` are amber, the next one blinks."""
    size = int(R * 2 + 8)
    img = Image.new("RGBA", (sc(size), sc(size)), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    c = sc(size) / 2
    n = 24
    for k in range(n):
        a = -math.pi / 2 + 2 * math.pi * k / n
        r0, r1 = R - 20, R - 6
        on = k < lit
        blink = k == int(lit) and (t * 6) % 1 < 0.5
        col = AMBER if on else ((255, 226, 160) if blink else STEEL[2])
        d.line((c + math.cos(a) * sc(r0), c + math.sin(a) * sc(r0), c + math.cos(a) * sc(r1), c + math.sin(a) * sc(r1)),
               fill=OUTLINE, width=sc(9))
        d.line((c + math.cos(a) * sc(r0 + 1.5), c + math.sin(a) * sc(r0 + 1.5), c + math.cos(a) * sc(r1 - 1.5),
                c + math.sin(a) * sc(r1 - 1.5)), fill=col, width=sc(4.5))
    return down(img)


# ------------------------------------------------------------------ timeline
T_CLOSE0, T_CLOSE1 = 0.55, 1.2    # iris swirls shut
T_SEAL0, T_SEAL1 = 1.08, 1.42     # seal punches in as the blades meet
T_LOCK0, T_LOCK1 = 1.55, 1.95     # bezel turns, locks
T_LOAD0 = 1.95                    # loading loop (sweep, ticks)
T_POINT0, T_POINT1 = 3.75, 4.05   # needle swings to the route, seal sinks
T_SINK0, T_SINK1 = 4.05, 4.3
T_OPEN0, T_OPEN1 = 4.25, 5.0
T_END = 5.8
PHI_SHUT = math.pi / 2            # shut: each blade's edge runs across its sector -> pinwheel of hazard edges
PHI_OPEN = PHI_SHUT - 0.8         # the blades swirl 46 degrees as they close
R_SHUT = 96                       # aperture left under the seal


def aperture(t):
    """1 = open, 0 = shut."""
    if t < T_CLOSE0:
        return 1.0
    if t < T_CLOSE1:
        return 1 - ease_in(clamp01((t - T_CLOSE0) / (T_CLOSE1 - T_CLOSE0)))
    if t < T_OPEN0:
        return 0.0
    return ease_in_out(clamp01((t - T_OPEN0) / (T_OPEN1 - T_OPEN0)))


def seal_scale(t):
    if t < T_SEAL0 or t >= T_SINK1:
        return 0.0
    if t < T_SEAL1:
        return back_out(clamp01((t - T_SEAL0) / (T_SEAL1 - T_SEAL0)), 2.4)
    if t < T_SINK0:
        return 1.0
    return 1 - ease_in(clamp01((t - T_SINK0) / (T_SINK1 - T_SINK0)))


def shake(t):
    s = 0.0
    for t0, amp in ((T_CLOSE1, 15), (T_LOCK1 - 0.05, 5)):
        if t >= t0:
            dt = t - t0
            s += amp * math.exp(-dt * 14) * math.sin(dt * 70)
    return s


class Dust:
    def __init__(self, rng):
        self.p, self.rng = [], rng

    def burst(self, t0, n, r=40):
        for _ in range(n):
            a = self.rng.uniform(-math.pi, math.pi)
            sp = self.rng.uniform(120, 480)
            self.p.append(dict(t0=t0, x=CX + math.cos(a) * r, y=CY + math.sin(a) * r, vx=math.cos(a) * sp,
                               vy=math.sin(a) * sp - 30, life=self.rng.uniform(0.5, 1.0),
                               r=self.rng.uniform(12, 34), spark=False))

    def sparks(self, t0, n):
        for _ in range(n):
            a = self.rng.uniform(-math.pi, math.pi)
            sp = self.rng.uniform(350, 950)
            self.p.append(dict(t0=t0, x=CX, y=CY, vx=math.cos(a) * sp, vy=math.sin(a) * sp - 200,
                               life=self.rng.uniform(0.25, 0.5), r=self.rng.uniform(2, 4), spark=True))

    def draw(self, img, t):
        layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
        sparks = Image.new("RGBA", img.size, (0, 0, 0, 0))
        d, ds = ImageDraw.Draw(layer), ImageDraw.Draw(sparks)
        for p in self.p:
            dt = t - p["t0"]
            if dt < 0 or dt > p["life"]:
                continue
            k = dt / p["life"]
            if p["spark"]:
                x = p["x"] + p["vx"] * dt
                y = p["y"] + p["vy"] * dt + 900 * dt * dt
                x2, y2 = x - p["vx"] * 0.03, y - (p["vy"] + 1800 * dt) * 0.03
                ds.line((x2, y2, x, y), fill=(255, 220, 140, int(255 * (1 - k))), width=int(p["r"]))
            else:
                drag = (1 - math.exp(-dt * 4)) / 4
                x, y = p["x"] + p["vx"] * drag, p["y"] + p["vy"] * drag
                r = p["r"] * (1 + k * 1.5)
                d.ellipse((x - r, y - r, x + r, y + r), fill=(196, 186, 176, int(140 * (1 - k) ** 1.5)))
        if layer.getbbox():
            img.alpha_composite(layer.filter(ImageFilter.GaussianBlur(6)))
        if sparks.getbbox():
            img.alpha_composite(sparks)


def paste(dst, src, x, y):
    sx0, sy0 = max(0, -x), max(0, -y)
    sx1, sy1 = min(src.width, dst.width - x), min(src.height, dst.height - y)
    if sx1 > sx0 and sy1 > sy0:
        dst.alpha_composite(src.crop((sx0, sy0, sx1, sy1)), (x + sx0, y + sy0))


def scaled(img, k):
    if k <= 0.01:
        return None
    return img.resize((max(1, int(img.width * k)), max(1, int(img.height * k))), Image.BILINEAR)


def add_glow(img, glow, a):
    if a <= 0:
        return img
    arr = np.asarray(img).astype(np.int16)
    g = np.asarray(glow).astype(np.float32)
    x0, y0 = int(CX - glow.width / 2), int(CY - glow.height / 2)
    ga = g[..., 3:4] / 255 * a
    arr[y0:y0 + glow.height, x0:x0 + glow.width, :3] = np.clip(
        arr[y0:y0 + glow.height, x0:x0 + glow.width, :3] + g[..., :3] * ga, 0, 255)
    return Image.fromarray(arr.astype(np.uint8), "RGBA")


def load_ref(name):
    im = Image.open(OUT / name).convert("RGB")
    if im.size != (W, H):
        im = im.resize((W, H), Image.LANCZOS)
    return np.asarray(im).astype(np.float32) / 255


# ------------------------------------------------------------------ audio (preview only, reuses the gate sfx)
def mux_audio(video, out):
    cues = [("gate_close.wav", T_CLOSE1 - 0.08), ("gate_lock.wav", T_LOCK0), ("gate_loading_loop.wav", T_LOAD0),
            ("gate_open.wav", T_OPEN0 - 0.1)]
    cues = [(SFX / f, t) for f, t in cues if (SFX / f).exists()]
    if not cues:
        video.replace(out)
        return
    args = ["ffmpeg", "-y", "-loglevel", "error", "-i", str(video)]
    for f, _ in cues:
        args += ["-i", str(f)]
    parts, labels = [], []
    for k, (f, t) in enumerate(cues):
        trim = f",atrim=0:{T_POINT1 - T_LOAD0:.2f},afade=t=out:st={T_POINT1 - T_LOAD0 - 0.3:.2f}:d=0.3" \
            if "loop" in f.name else ""
        parts.append(f"[{k + 1}:a]aresample=48000{trim},adelay={int(t * 1000)}|{int(t * 1000)}[a{k}]")
        labels.append(f"[a{k}]")
    parts.append("".join(labels) + f"amix=inputs={len(cues)}:normalize=0[aout]")
    args += ["-filter_complex", ";".join(parts), "-map", "0:v", "-map", "[aout]", "-c:v", "copy", "-c:a", "aac",
             "-b:a", "192k", "-shortest", str(out)]
    subprocess.run(args, check=True)
    video.unlink()


# ------------------------------------------------------------------ main
def main():
    OUT.mkdir(parents=True, exist_ok=True)
    rng = np.random.default_rng(7)

    bezel_hi, tooth_deg = build_bezel()
    dial_hi, dial_r = build_dial()
    bezel, dial, needle = down(bezel_hi), down(dial_hi), down(build_needle())
    sweep = build_sweep(dial_r)
    glow = build_glow(SEAL_R * 2.4)
    for name, im in (("seal_bezel", bezel), ("seal_dial", dial), ("seal_needle", needle), ("seal_sweep", sweep),
                     ("seal_glow", glow)):
        im.save(OUT / f"{name}.png")

    before = load_ref("ref_title.png")
    after = load_ref("ref_campaign_map.png")
    after_img = Image.fromarray((after * 255).astype(np.uint8))

    dust = Dust(rng)
    dust.burst(T_CLOSE1, 60)
    dust.sparks(T_CLOSE1, 36)
    dust.burst(T_OPEN0 + 0.05, 24, r=120)

    silent = OUT / "_silent.mp4"
    proc = subprocess.Popen(
        ["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}",
         "-r", str(FPS), "-i", "-", "-c:v", "libx264", "-preset", "slow", "-crf", "18",
         "-pix_fmt", "yuv420p", "-movflags", "+faststart", str(silent)],
        stdin=subprocess.PIPE)

    nframes = int(T_END * FPS)
    checks = {int(0.95 * FPS), int(1.25 * FPS), int(2.8 * FPS), int(4.0 * FPS), int(4.6 * FPS)}
    for i in range(nframes):
        t = i / FPS
        ap = aperture(t)

        if t < T_CLOSE1:
            bg = before
        else:  # the map settles in from a slight zoom as the iris opens
            z = 1.0 + 0.05 * (1 - ease_out(clamp01((t - T_OPEN0) / 1.3)))
            if z > 1.0005:
                aw, ah = int(W * z), int(H * z)
                im = after_img.resize((aw, ah), Image.BILINEAR)
                x0, y0 = (aw - W) // 2, (ah - H) // 2
                bg = np.asarray(im.crop((x0, y0, x0 + W, y0 + H))).astype(np.float32) / 255
            else:
                bg = after
        frame = bg.copy()

        if ap < 1.0:
            r = R_SHUT + ap * (R_OPEN - R_SHUT)
            phi = PHI_SHUT + (PHI_OPEN - PHI_SHUT) * ap
            rgb, alpha, shadow = iris_layer(r, phi, rng)
            # blades darken the scene near their edges, then cover it
            frame *= (1 - shadow * 0.8)[..., None]
            frame = frame * (1 - alpha[..., None]) + (rgb / 255) * alpha[..., None]
            # the aperture rim catches a bit of ambient occlusion on the scene inside it
            dist = np.sqrt(XX ** 2 + YY ** 2)
            ao = np.clip(1 - (r - dist) / 140, 0, 1) * 0.35 * (alpha == 0)
            frame *= (1 - ao)[..., None]

        img = Image.fromarray(np.clip(frame * 255, 0, 255).astype(np.uint8)).convert("RGBA")

        # impact flash in the middle
        if T_CLOSE1 <= t < T_CLOSE1 + 0.16:
            k = 1 - (t - T_CLOSE1) / 0.16
            img = add_glow(img, glow, 1.3 * k)

        k = seal_scale(t)
        if k > 0:
            # loading loop: glow pulse, sweep and needle turn, ticks light up
            loading = clamp01((t - T_LOAD0) / 0.25) * (1 - clamp01((t - T_POINT0) / 0.25))
            pulse = 0.6 + 0.4 * math.sin((t - T_LOAD0) * 2 * math.pi / 1.3)
            img = add_glow(img, glow, 0.7 * loading * pulse * k)

            lock = 0.0
            if t >= T_LOCK0:
                lock = back_out(clamp01((t - T_LOCK0) / (T_LOCK1 - T_LOCK0)))
            b = scaled(bezel.rotate(-lock * tooth_deg * 2 + (1 - k) * 40, resample=Image.BICUBIC), k)
            # needle: idles north, spins with the sweep while loading, then swings to the route (east-north-east)
            if t < T_LOAD0:
                na = 0.0
            elif t < T_POINT0:
                na = (t - T_LOAD0) * 360 / 1.3
            else:
                spun = (T_POINT0 - T_LOAD0) * 360 / 1.3
                target = math.ceil(spun / 360) * 360 + 62  # the expedition heads out north-east
                na = spun + (target - spun) * back_out(clamp01((t - T_POINT0) / (T_POINT1 - T_POINT0)), 1.2)
            dl = dial.copy()
            if loading > 0:
                sw = sweep.rotate(-na, resample=Image.BICUBIC)
                sw.putalpha(sw.getchannel("A").point(lambda v: int(v * loading)))
                dl.alpha_composite(sw, ((dl.width - sw.width) // 2, (dl.height - sw.height) // 2))
            lit = 0 if t < T_LOAD0 else min(24, (t - T_LOAD0) / (T_POINT0 - T_LOAD0) * 24)
            if t >= T_POINT0:
                lit = 24
            tk = ticks_layer(dial_r, lit, t)
            dl.alpha_composite(tk, ((dl.width - tk.width) // 2, (dl.height - tk.height) // 2))
            nd = needle.rotate(-na, resample=Image.BICUBIC)
            dl.alpha_composite(nd, ((dl.width - nd.width) // 2, (dl.height - nd.height) // 2))
            d2 = scaled(dl, k)
            # drop shadow under the seal
            sh = Image.new("RGBA", img.size, (0, 0, 0, 0))
            rr = (SEAL_R + 24) * k
            ImageDraw.Draw(sh).ellipse((CX - rr + 10, CY - rr + 14, CX + rr + 10, CY + rr + 14), fill=OUTLINE + (150,))
            img.alpha_composite(sh.filter(ImageFilter.GaussianBlur(14)))
            paste(img, d2, int(CX - d2.width / 2), int(CY - d2.height / 2))
            paste(img, b, int(CX - b.width / 2), int(CY - b.height / 2))

        dust.draw(img, t)

        out = np.asarray(img.convert("RGB"))
        sy = int(round(shake(t)))
        sx = int(round(shake(t + 0.03) * 0.4))
        if sx or sy:
            pad = 24
            big = np.pad(out, ((pad, pad), (pad, pad), (0, 0)), mode="edge")
            out = np.ascontiguousarray(big[pad - sy:pad - sy + H, pad - sx:pad - sx + W])
        proc.stdin.write(out.tobytes())
        if i % 30 == 0:
            print(f"frame {i}/{nframes}", flush=True)
        if i in checks:
            Image.fromarray(out).save(OUT / f"check_{i:03d}.png")
    proc.stdin.close()
    proc.wait()
    mux_audio(silent, OUT / "campaign_transition_preview.mp4")
    print("done ->", OUT)


if __name__ == "__main__":
    main()
