"""Shared scene transition: Dawnhold blast gates close, lock, glow while loading, open.

Draws the gate art in the art-bible style (thick #2c2240 outline, warm top-left
light, violet shadows, painted teal steel, hazard stripes), exports the pieces
as PNGs for Unity, and renders a preview MP4:

    previous screen -> gates slam shut -> ring turns, bolts lock -> emblem
    glows (this part loops while the scene loads) -> unlock -> gates open on the map

Usage: python make_gate_transition.py
Outputs: design/assets/transition/
"""
import math
import subprocess
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "Assets" / "Art"
OUT = ROOT / "design" / "assets" / "transition"

W, H = 1920, 1080
S = 2  # supersampling for the art
FPS = 30

OUTLINE = (44, 34, 64, 255)
TEAL = ((58, 118, 124), (96, 160, 160), (34, 74, 86))       # base, light, shadow
STEEL = ((112, 128, 150), (166, 182, 202), (72, 82, 106))
DARK_STEEL = ((70, 78, 98), (104, 114, 136), (46, 50, 70))
HAZARD = (234, 184, 58)
AMBER = (255, 190, 96)
SEAM = W // 2
EMBLEM_R = 170


def sc(v):
    return int(round(v * S))


# ------------------------------------------------------------------ drawing
def panel(d, box, pal, ol=5, bevel=10):
    """Bevelled plate: light on top/left, shadow bottom/right, thick outline."""
    x0, y0, x1, y1 = [sc(v) for v in box]
    b = sc(bevel)
    base, light, shade = pal
    d.rectangle((x0, y0, x1, y1), fill=OUTLINE)
    o = sc(ol)
    x0, y0, x1, y1 = x0 + o, y0 + o, x1 - o, y1 - o
    d.rectangle((x0, y0, x1, y1), fill=shade)
    d.polygon([(x0, y0), (x1, y0), (x1 - b, y0 + b), (x0 + b, y0 + b), (x0 + b, y1 - b), (x0, y1)], fill=light)
    d.rectangle((x0 + b, y0 + b, x1 - b, y1 - b), fill=base)
    return x0 + b, y0 + b, x1 - b, y1 - b


def rivet(d, x, y, r=7):
    x, y, r = sc(x), sc(y), sc(r)
    d.ellipse((x - r - sc(2), y - r - sc(2), x + r + sc(2), y + r + sc(2)), fill=OUTLINE)
    d.ellipse((x - r, y - r, x + r, y + r), fill=STEEL[2])
    d.ellipse((x - r, y - r, x + r * 0.6, y + r * 0.6), fill=STEEL[0])
    d.ellipse((x - r * 0.6, y - r * 0.6, x - r * 0.1, y - r * 0.1), fill=STEEL[1])


def rivet_row(d, x0, x1, y, step=46):
    n = max(2, int((x1 - x0) / step))
    for i in range(n + 1):
        rivet(d, x0 + (x1 - x0) * i / n, y)


def rivet_col(d, x, y0, y1, step=46):
    n = max(2, int((y1 - y0) / step))
    for i in range(n + 1):
        rivet(d, x, y0 + (y1 - y0) * i / n)


def scratches(d, box, rng, n=7):
    x0, y0, x1, y1 = box
    for _ in range(n):
        x, y = rng.uniform(x0 + 20, x1 - 60), rng.uniform(y0 + 20, y1 - 20)
        L, a = rng.uniform(18, 50), rng.uniform(-0.5, 0.3)
        d.line((x, y, x + L * math.cos(a), y + L * math.sin(a)), fill=STEEL[1], width=sc(2.5))


def chipped(d, box, rng, n=3):
    """Paint chips that show bare steel underneath."""
    x0, y0, x1, y1 = box
    for _ in range(n):
        cx, cy = rng.uniform(x0 + 30, x1 - 30), rng.uniform(y0 + 30, y1 - 30)
        pts = [(cx + math.cos(a) * rng.uniform(10, 26) * S / 2, cy + math.sin(a) * rng.uniform(6, 16) * S / 2)
               for a in np.linspace(0, 2 * math.pi, 7, endpoint=False)]
        d.polygon(pts, fill=STEEL[0], outline=STEEL[2])


def hazard_strip(img, box, flip=False):
    x0, y0, x1, y1 = [sc(v) for v in box]
    w, h = x1 - x0, y1 - y0
    strip = Image.new("RGBA", (w, h), HAZARD + (255,))
    sd = ImageDraw.Draw(strip)
    band = sc(34)
    for k in range(-h // band - 2, w // band + h // band + 2):
        x = k * band * 2
        poly = [(x, 0), (x + band, 0), (x + band - h, h), (x - h, h)] if not flip else \
               [(x, h), (x + band, h), (x + band - h, 0), (x - h, 0)]
        sd.polygon(poly, fill=OUTLINE)
    sd.rectangle((0, 0, w - 1, h - 1), outline=OUTLINE, width=sc(5))
    sd.line((sc(5), sc(7), w - sc(5), sc(7)), fill=(255, 226, 140, 255), width=sc(2))
    img.alpha_composite(strip, (x0, y0))


def lamp(d, x, y, on=True):
    x, y = sc(x), sc(y)
    d.rounded_rectangle((x - sc(20), y - sc(14), x + sc(20), y + sc(14)), sc(6), fill=OUTLINE)
    d.rounded_rectangle((x - sc(15), y - sc(9), x + sc(15), y + sc(9)), sc(4),
                        fill=AMBER if on else (120, 96, 70))
    d.rounded_rectangle((x - sc(11), y - sc(6), x - sc(2), y - sc(2)), sc(2), fill=(255, 236, 190))


def emblem(d, cx, cy, r):
    """Dawnhold seal: a crenellated outpost wall guarding against a rising sun."""
    cx, cy, r = sc(cx), sc(cy), sc(r)
    d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=OUTLINE)
    ri = r - sc(14)
    d.ellipse((cx - ri, cy - ri, cx + ri, cy + ri), fill=DARK_STEEL[2])
    ri2 = ri - sc(12)
    d.ellipse((cx - ri2, cy - ri2, cx + ri2, cy + ri2), fill=(38, 32, 62))
    # sun disk + rays behind the wall
    sr = ri2 * 0.46
    sy = cy + ri2 * 0.12
    for k in range(9):
        a = math.pi + math.pi * (k + 0.5) / 9
        x1, y1 = cx + math.cos(a) * ri2 * 0.92, sy + math.sin(a) * ri2 * 0.92
        aa = 0.07
        p = [(cx + math.cos(a - aa) * sr * 1.2, sy + math.sin(a - aa) * sr * 1.2), (x1, y1),
             (cx + math.cos(a + aa) * sr * 1.2, sy + math.sin(a + aa) * sr * 1.2)]
        d.polygon(p, fill=(150, 96, 70))
    d.ellipse((cx - sr, sy - sr, cx + sr, sy + sr), fill=(232, 158, 82))
    d.ellipse((cx - sr * 0.8, sy - sr * 0.85, cx + sr * 0.7, sy + sr * 0.5), fill=(250, 196, 110))
    # crenellated wall in front
    wy = sy + sr * 0.05
    wall = [(cx - ri2, wy)]
    n = 7
    span = ri2 * 1.5
    x = cx - span / 2
    step = span / (2 * n - 1)
    wall = [(cx - ri2 * 1.1, wy + sc(26)), (x, wy + sc(26))]
    for i in range(2 * n - 1):
        top = wy - sc(16) if i % 2 == 0 else wy + sc(4)
        wall += [(x, top), (x + step, top)]
        x += step
    wall += [(x, wy + sc(26)), (cx + ri2 * 1.1, wy + sc(26)), (cx + ri2 * 1.1, cy + ri2 * 1.1),
             (cx - ri2 * 1.1, cy + ri2 * 1.1)]
    mask = Image.new("L", d.im.size, 0)
    ImageDraw.Draw(mask).ellipse((cx - ri2, cy - ri2, cx + ri2, cy + ri2), fill=255)
    tmp = Image.new("RGBA", d.im.size, (0, 0, 0, 0))
    td = ImageDraw.Draw(tmp)
    td.polygon(wall, fill=STEEL[0], outline=OUTLINE)
    td.line(wall[1:-4], fill=OUTLINE, width=sc(5))
    td.rectangle((cx - ri2, wy + sc(26), cx + ri2, wy + sc(32)), fill=STEEL[1])
    for k in (-2, 0, 2):  # gate lamps on the wall
        lx = cx + k * step * 2
        td.ellipse((lx - sc(7), wy + sc(40), lx + sc(7), wy + sc(54)), fill=AMBER, outline=OUTLINE, width=sc(2))
    clipped = Image.composite(tmp, Image.new("RGBA", d.im.size, (0, 0, 0, 0)), mask)
    return clipped


def build_closed_gates(rng):
    """Both gates closed, drawn on one canvas so the seal halves line up."""
    img = Image.new("RGBA", (sc(W), sc(H)), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    for side in (0, 1):
        def X(x):  # mirror x for the right gate, keep boxes ordered
            return x if side == 0 else W - x

        def box(x0, y0, x1, y1):
            a, b = sorted((X(x0), X(x1)))
            return (a, y0, b, y1)

        panel(d, box(-20, -10, SEAM, H + 10), DARK_STEEL, ol=6, bevel=14)  # gate body / frame
        # top and bottom rails
        for y0, y1 in ((-10, 70), (H - 70, H + 10)):
            inner = panel(d, box(-20, y0, SEAM, y1), STEEL, bevel=8)
            rivet_row(d, min(X(40), X(SEAM - 40)), max(X(40), X(SEAM - 40)), (y0 + y1) / 2 if y0 > 0 else 34)
        # big painted plates
        rows = [(92, 372), (392, 688), (708, 988)]
        cols = [(40, 400), (420, 790)]
        for ri, (y0, y1) in enumerate(rows):
            for ci, (x0, x1) in enumerate(cols):
                inner = panel(d, box(x0, y0, x1, y1), TEAL, bevel=12)
                chipped(d, inner, rng, n=2)
                scratches(d, inner, rng, n=5)
                bx0, by0, bx1, by1 = box(x0, y0, x1, y1)
                for (rx, ry) in ((bx0 + 22, by0 + 22), (bx1 - 22, by0 + 22), (bx0 + 22, by1 - 22), (bx1 - 22, by1 - 22)):
                    rivet(d, rx, ry, 8)
                if ri == 1:  # diagonal brace on the middle row
                    p = [(bx0 + 30, by1 - 50), (bx0 + 50, by1 - 30), (bx1 - 30, by0 + 50), (bx1 - 50, by0 + 30)]
                    d.polygon([(sc(a), sc(b)) for a, b in p], fill=STEEL[0], outline=OUTLINE, width=sc(4))
                    d.line((sc(bx0 + 36), sc(by1 - 52), sc(bx1 - 52), sc(by0 + 36)), fill=STEEL[1], width=sc(3))
        # inner column next to the seam with the hazard strip
        inner = panel(d, box(810, 70, SEAM, H - 70), STEEL, bevel=8)
        hazard_strip(img, box(880, 70, SEAM, H - 70), flip=bool(side))
        d = ImageDraw.Draw(img)
        rivet_col(d, X(838), 110, H - 110, step=60)
        # bolt receivers / housings near the seam (top and bottom)
        for by in (200, 880):
            panel(d, box(760, by - 34, 880, by + 34), DARK_STEEL, bevel=6)
            rivet(d, X(778), by - 18, 5)
            rivet(d, X(778), by + 18, 5)
        lamp(d, X(600), 36)
        lamp(d, X(300), 36)
    # seam shadow line
    d.rectangle((sc(SEAM - 2), 0, sc(SEAM + 2), sc(H)), fill=OUTLINE)
    seal = emblem(d, SEAM, H / 2, EMBLEM_R)
    img.alpha_composite(seal)
    return img


def build_ring():
    """Gear ring around the seal: turns when the gates lock."""
    R0, R1, teeth = EMBLEM_R + 6, EMBLEM_R + 44, 16
    size = sc((R1 + 30) * 2)
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    c = size / 2
    pts = []
    for i in range(teeth * 4):
        a = 2 * math.pi * i / (teeth * 4)
        r = R1 + 16 if (i % 4) in (1, 2) else R1
        pts.append((c + math.cos(a) * sc(r), c + math.sin(a) * sc(r)))
    d.polygon(pts, fill=OUTLINE)
    inset = [(c + (x - c) * (1 - 6 / (R1 + 8)), c + (y - c) * (1 - 6 / (R1 + 8))) for x, y in pts]
    d.polygon(inset, fill=STEEL[0])
    d.ellipse((c - sc(R1 - 6), c - sc(R1 - 6), c + sc(R1 - 6), c + sc(R1 - 6)), fill=STEEL[1])
    d.ellipse((c - sc(R1 - 14), c - sc(R1 - 14), c + sc(R1 - 14), c + sc(R1 - 14)), fill=STEEL[0])
    d.ellipse((c - sc(R0 + 4), c - sc(R0 + 4), c + sc(R0 + 4), c + sc(R0 + 4)), fill=OUTLINE)
    d.ellipse((c - sc(R0 - 2), c - sc(R0 - 2), c + sc(R0 - 2), c + sc(R0 - 2)), fill=(0, 0, 0, 0))
    for i in range(8):  # rivets on the ring
        a = 2 * math.pi * (i + 0.5) / 8
        rivet(d, (c + math.cos(a) * sc((R0 + R1) / 2)) / S, (c + math.sin(a) * sc((R0 + R1) / 2)) / S, 6)
    return img, 360 / teeth


def build_bolt():
    w, h = 170, 40
    img = Image.new("RGBA", (sc(w), sc(h)), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle((0, 0, sc(w) - 1, sc(h) - 1), sc(12), fill=OUTLINE)
    d.rounded_rectangle((sc(5), sc(5), sc(w - 5), sc(h - 5)), sc(9), fill=STEEL[2])
    d.rounded_rectangle((sc(5), sc(5), sc(w - 5), sc(h - 14)), sc(9), fill=STEEL[0])
    d.rounded_rectangle((sc(14), sc(9), sc(w - 30), sc(15)), sc(3), fill=STEEL[1])
    return img


def build_glow():
    r = EMBLEM_R * 2.3
    size = int(r * 2)
    yy, xx = np.mgrid[0:size, 0:size] - size / 2
    dist = np.sqrt(xx ** 2 + yy ** 2) / r
    a = np.clip(1 - dist, 0, 1) ** 2.2
    img = np.zeros((size, size, 4), np.uint8)
    img[..., 0], img[..., 1], img[..., 2] = 255, 186, 92
    img[..., 3] = (a * 255).astype(np.uint8)
    return Image.fromarray(img, "RGBA")


def down(img):
    return img.resize((img.width // S, img.height // S), Image.LANCZOS)


# ------------------------------------------------------------------ timeline
def ease_in(x):
    return x ** 3


def ease_in_out(x):
    return 3 * x ** 2 - 2 * x ** 3


def back_out(x, k=1.9):
    x -= 1
    return 1 + (k + 1) * x ** 3 + k * x ** 2


T_CLOSE0, T_CLOSE1 = 0.6, 1.15   # gates slide in
T_LOCK0, T_LOCK1 = 1.35, 1.85    # ring turns, bolts slide
T_GLOW0 = 1.85                   # loading loop starts
T_UNLOCK0, T_UNLOCK1 = 3.55, 3.95
T_OPEN0, T_OPEN1 = 4.0, 4.75
T_END = 5.6


def clamp01(x):
    return max(0.0, min(1.0, x))


def gate_offset(t):
    """0 = closed, 1 = fully open (each gate pushed W/2 off its side)."""
    if t < T_CLOSE0:
        return 1.0
    if t < T_CLOSE1:
        return 1 - ease_in(clamp01((t - T_CLOSE0) / (T_CLOSE1 - T_CLOSE0)))
    if t < T_OPEN0:
        return 0.0
    return ease_in_out(clamp01((t - T_OPEN0) / (T_OPEN1 - T_OPEN0))) * 1.02


def lock_amount(t):
    if t < T_LOCK0:
        return 0.0
    if t < T_UNLOCK0:
        return back_out(clamp01((t - T_LOCK0) / (T_LOCK1 - T_LOCK0)))
    return 1 - ease_in_out(clamp01((t - T_UNLOCK0) / (T_UNLOCK1 - T_UNLOCK0)))


def shake(t):
    s = 0.0
    for t0, amp in ((T_CLOSE1, 16), (T_LOCK0 + 0.12, 4), (T_LOCK0 + 0.32, 4)):
        if t >= t0:
            dt = t - t0
            s += amp * math.exp(-dt * 14) * math.sin(dt * 70)
    return s


# ------------------------------------------------------------------ scenes
def scene_before():
    """Stand-in for the campaign-map screen the player clicks from."""
    im = Image.open(ART / "Maps" / "Harbor" / "map_harbor_background.png").convert("RGB")
    im = im.resize((W, int(im.height * W / im.width)), Image.LANCZOS).crop((0, 0, W, H))
    im = im.filter(ImageFilter.GaussianBlur(3))
    a = np.asarray(im).astype(np.float32) / 255
    a = a * np.array([0.55, 0.52, 0.62]) + 0.03
    return a


def scene_after():
    im = Image.open(ART / "Maps" / "Outskirts" / "map_outskirts_background.png").convert("RGBA")
    for layer in ("map_outskirts_plots.png", "map_outskirts_wall_lv1.png"):
        im.alpha_composite(Image.open(ART / "Maps" / "Outskirts" / layer).convert("RGBA"))
    im = im.convert("RGB").resize((int(W * 1.06), int(W * 1.06 * 1536 / 2560)), Image.LANCZOS)
    return im


class Dust:
    def __init__(self, rng):
        self.p = []
        self.rng = rng

    def burst(self, t0, n, ys, spread=1.0):
        for _ in range(n):
            y = self.rng.choice(ys) + self.rng.uniform(-30, 30)
            a = self.rng.uniform(-math.pi, math.pi)
            sp = self.rng.uniform(80, 420) * spread
            self.p.append(dict(t0=t0, x=SEAM + self.rng.uniform(-10, 10), y=y, vx=math.cos(a) * sp,
                               vy=math.sin(a) * sp * 0.5 - 40, life=self.rng.uniform(0.5, 1.1),
                               r=self.rng.uniform(10, 34), spark=False))

    def sparks(self, t0, n, ys):
        for _ in range(n):
            y = self.rng.choice(ys) + self.rng.uniform(-200, 200)
            a = self.rng.uniform(-math.pi, math.pi)
            sp = self.rng.uniform(300, 900)
            self.p.append(dict(t0=t0, x=SEAM, y=y, vx=math.cos(a) * sp, vy=math.sin(a) * sp - 200,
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
                x = p["x"] + p["vx"] * drag
                y = p["y"] + p["vy"] * drag
                r = p["r"] * (1 + k * 1.5)
                a = int(150 * (1 - k) ** 1.5)
                d.ellipse((x - r, y - r, x + r, y + r), fill=(196, 186, 176, a))
        if layer.getbbox():
            img.alpha_composite(layer.filter(ImageFilter.GaussianBlur(6)))
        if sparks.getbbox():
            img.alpha_composite(sparks)


def paste(dst, src, x, y):
    """alpha_composite that tolerates sprites hanging off any edge."""
    sx0, sy0 = max(0, -x), max(0, -y)
    sx1, sy1 = min(src.width, dst.width - x), min(src.height, dst.height - y)
    if sx1 <= sx0 or sy1 <= sy0:
        return
    dst.alpha_composite(src.crop((sx0, sy0, sx1, sy1)), (x + sx0, y + sy0))


# ------------------------------------------------------------------ main
def main():
    OUT.mkdir(parents=True, exist_ok=True)
    rng = np.random.default_rng(11)

    closed = build_closed_gates(rng)
    ring_hi, tooth_deg = build_ring()
    bolt_hi = build_bolt()
    left_hi = closed.crop((0, 0, sc(SEAM), sc(H)))
    right_hi = closed.crop((sc(SEAM), 0, sc(W), sc(H)))

    left, right, ring, bolt = down(left_hi), down(right_hi), down(ring_hi), down(bolt_hi)
    glow = build_glow()
    ring_l = ring.crop((0, 0, ring.width // 2, ring.height))
    ring_r = ring.crop((ring.width // 2, 0, ring.width, ring.height))
    for name, im in (("gate_left", left), ("gate_right", right), ("gate_ring", ring),
                     ("gate_bolt", bolt), ("gate_glow", glow)):
        im.save(OUT / f"{name}.png")

    before = scene_before()
    after = scene_after()

    dust = Dust(rng)
    dust.burst(T_CLOSE1, 70, [60, H - 60, H / 2])
    dust.sparks(T_CLOSE1, 40, [H / 2])
    dust.burst(T_OPEN0 + 0.05, 30, [H - 60], spread=0.6)

    proc = subprocess.Popen(
        ["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}",
         "-r", str(FPS), "-i", "-", "-c:v", "libx264", "-preset", "slow", "-crf", "18",
         "-pix_fmt", "yuv420p", "-movflags", "+faststart", str(OUT / "gate_transition_preview.mp4")],
        stdin=subprocess.PIPE)

    nframes = int(T_END * FPS)
    for i in range(nframes):
        t = i / FPS
        off = gate_offset(t)

        # background: before-screen until the gates are shut, map afterwards
        if t < T_CLOSE1:
            bg = before
        else:
            z = 1.0 + 0.06 * (1 - ease_in_out(clamp01((t - T_OPEN0) / 1.4)))  # settle-in zoom on the map
            aw, ah = int(W * z), int(H * z)
            im = after.resize((aw, int(aw * 1536 / 2560)), Image.BILINEAR)
            x0 = (im.width - W) // 2
            y0 = max(0, min(im.height - H, int(im.height - H) // 2 + 60))
            bg = np.asarray(im.crop((x0, y0, x0 + W, y0 + H))).astype(np.float32) / 255
        # gates cast a shadow on the scene
        xs = np.arange(W, dtype=np.float32)
        lx = (1 - off) * SEAM
        rx = W - lx
        sh = np.clip(1 - np.minimum(np.abs(xs - lx), np.abs(xs - rx)) / 160, 0, 1) * 0.45
        frame = bg * (1 - sh)[None, :, None]
        img = Image.fromarray(np.clip(frame * 255, 0, 255).astype(np.uint8)).convert("RGBA")

        sy = int(round(shake(t)))
        sx = int(round(shake(t + 0.03) * 0.4))
        dx = dy = 0  # shake is applied to the whole frame at the end
        gx = int(round(off * SEAM))
        if off < 1.0:
            paste(img, left, -gx + dx, dy)
            paste(img, right, SEAM + gx + dx, dy)
            if off > 0.0:  # ring halves ride on the gates while they move
                rh = ring.width // 2
                paste(img, ring_l, SEAM - rh - gx + dx, H // 2 - ring.height // 2 + dy)
                paste(img, ring_r, SEAM + gx + dx, H // 2 - ring.height // 2 + dy)

        lock = lock_amount(t)
        if off == 0.0:
            # ring turns two teeth while locking; bolts slide across the seam
            rot = ring.rotate(-lock * tooth_deg * 2, resample=Image.BICUBIC)
            paste(img, rot, SEAM - rot.width // 2 + dx, H // 2 - rot.height // 2 + dy)
            for k, by in enumerate((200, 880)):
                lk = clamp01(lock * 1.15 - k * 0.15) if t < T_UNLOCK0 else lock
                bx = 760 + int(lk * 140) - 30
                paste(img, bolt, bx + dx, by - bolt.height // 2 + dy)
            # emblem glow: the loading loop
            if t >= T_GLOW0:
                g_in = clamp01((t - T_GLOW0) / 0.3)
                g_out = 1 - clamp01((t - T_UNLOCK0) / 0.3)
                pulse = 0.65 + 0.35 * math.sin((t - T_GLOW0) * 2 * math.pi / 1.2)
                a = g_in * g_out * pulse
                g = glow.copy()
                g.putalpha(g.getchannel("A").point(lambda v: int(v * a * 0.75)))
                arr = np.asarray(img).astype(np.int16)
                garr = np.asarray(g).astype(np.int16)
                x0, y0 = SEAM - g.width // 2 + dx, H // 2 - g.height // 2 + dy
                ga = garr[..., 3:4] / 255
                arr[y0:y0 + g.height, x0:x0 + g.width, :3] = np.clip(
                    arr[y0:y0 + g.height, x0:x0 + g.width, :3] + garr[..., :3] * ga, 0, 255)
                img = Image.fromarray(arr.astype(np.uint8), "RGBA")
        elif 0 < off < 1 and t > T_OPEN0:
            pass
        # flash at the seam on impact
        if T_CLOSE1 <= t < T_CLOSE1 + 0.15:
            k = 1 - (t - T_CLOSE1) / 0.15
            fl = Image.new("RGBA", (W, H), (0, 0, 0, 0))
            fd = ImageDraw.Draw(fl)
            fd.rectangle((SEAM - 40, 0, SEAM + 40, H), fill=(255, 236, 200, int(170 * k)))
            fl = fl.filter(ImageFilter.GaussianBlur(24))
            img.alpha_composite(fl)
        dust.draw(img, t)

        out = np.asarray(img.convert("RGB"))
        if sx or sy:  # whole-frame shake, edges replicated so nothing behind shows through
            pad = 24
            big = np.pad(out, ((pad, pad), (pad, pad), (0, 0)), mode="edge")
            out = big[pad - sy:pad - sy + H, pad - sx:pad - sx + W]
        img = Image.fromarray(np.ascontiguousarray(out))
        proc.stdin.write(out.tobytes())
        if i % 30 == 0:
            print(f"frame {i}/{nframes}", flush=True)
        if i in (int(1.0 * FPS), int(2.6 * FPS), int(4.4 * FPS)):
            img.convert("RGB").save(OUT / f"check_{i:03d}.png")
    proc.stdin.close()
    proc.wait()
    print("done ->", OUT)


if __name__ == "__main__":
    main()
