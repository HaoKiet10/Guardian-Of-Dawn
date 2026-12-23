"""Trial: the three squads at ranks 1-3, made the way the Ca Voi plane is (gen_airstrike_placeholder.py).

One 3D model in code, seen from 8 headings, lit from the top left in hard tones with the #2c2240 outline.
The look follows Assets/Art/_ArtDirection/sheets/squads_concept_final.png. No heading is mirrored, so the
light and the weapons stay on the right side. What differs from the plane:
  - depth is kept per pixel (a z-buffer), because arms, shield and cape pass behind the body;
  - parts cast shadows on each other (the helmet on the chest, the shield on the legs);
  - the camera is 28 degrees, not 38, as in the concept: from higher up the helmet hides the face.

Writes a preview only, never into Assets, per kind (warden, hunter, engineer) and rank r:
  <kind>_r<r>_walk.png   8 rows (S SE E NE N NW W SW) x 8 walk frames
  <kind>_r<r>_fight.png  8 rows x 13 frames: 0-2 from the walk into the guard, 3 on guard,
                         4-12 blow (wind up 4-6, lunge 7, hit 8-9, recover 10-12)
  <kind>_r<r>_shoot.png  16 rows (headings 22.5 degrees apart from S) x 7 frames: 0-1 gun to the shoulder, 2 aim,
                         3 fire, 4-6 recoil dying away; 16 headings so the barrel points where the bullet goes
  <kind>_r<r>_fall.png   8 rows x 7 frames: struck, reeling, toppling, down, a small bounce, still
  engineer_r<r>_work.png 8 rows x 8 frames of mending: wrench turning, one arm welding
  <kind>_r<r>_turn.png   1 row x 16 headings on guard, 22.5 degrees apart from S, so he turns without a jump

Run: python Tools/ArtGen/gen_soldier_lowpoly.py <output folder> [cell size, default 128] [ranks, default 123] [kinds, default warden,hunter,engineer] [sheets, default all]
"""
import math
import os
import sys
from collections import namedtuple
from multiprocessing import Pool

os.environ.setdefault("OPENBLAS_NUM_THREADS", "1")  # one process per frame is all the threads needed

import numpy as np
from PIL import Image, ImageFilter

ELEVATION = math.radians(28)
OUTLINE = (0x2C, 0x22, 0x40)
HEADINGS = [("S", -90), ("SE", -45), ("E", 0), ("NE", 45), ("N", 90), ("NW", 135), ("W", 180), ("SW", -135)]
CYCLE = 72.0  # ground covered by one walk cycle, in model units
UNITS = {"warden": 152.0, "hunter": 184.0, "engineer": 184.0}  # model units across one cell; the long rifle and the arms need more room
FEET = 0.83  # how far down the cell the feet stand

# glint, light, middle, dark. Names sharing the text before "." get no line between them.
PAL = {
    "suit": ["#a9c0d6", "#87a0b9", "#6b829a", "#4f647d"], "suit.low": ["#8fa7bf", "#728aa3", "#5b7088", "#45586f"],
    "shell": ["#b4c6d8", "#7d93aa", "#61758b", "#465870"], "frame": ["#7a8296", "#5a6275", "#464c5e", "#343848"],
    "plate": ["#a29eb8", "#77738d", "#5d5973", "#474459"], "rib": ["#8b87a0", "#66627b", "#524e65", "#403d50"],
    "glove": ["#b8a4bd", "#957f9a", "#76637d", "#594960"], "boot": ["#a594ab", "#84738b", "#69596f", "#4f4256"],
    "sole": ["#4b4157", "#4b4157", "#3d3448", "#30283b"],
    "steel": ["#eef1f6", "#b4bbc8", "#8a91a1", "#626979"], "gun": ["#a7abb5", "#7e828d", "#62656f", "#484a55"],
    "white": ["#ffffff", "#f3f7fa", "#c9d9e5", "#9db6c8"], "cream": ["#f3e6c8", "#ecdcb8", "#d3c09a", "#ab9877"],
    "orange": ["#ffb27a", "#ff8a3d", "#ea6c28", "#b94a1c"], "gold": ["#fff0b8", "#ffcf57", "#eea62c", "#b8761d"],
    "glass": ["#fff3a6", "#f0c93a", "#d3a62c", "#a87d22"], "glass.mid": ["#ffd27a", "#ffa62b", "#f08e1f", "#c26a16"],
    "glass.glint": ["#fffbe0", "#fff3a6", "#f3d862", "#d1a437"],
    "skin": ["#c98a66", "#ae7050", "#925a3e", "#70432d"], "skin.low": ["#824d34", "#824d34", "#6d3f2a", "#542f20"],
    "beard": ["#c4c2c8", "#a3a1a9", "#85838d", "#686671"], "beard.mouth": ["#4a2a22"] * 4, "brow": ["#77747f", "#65626d", "#57545f", "#48454f"],
    "fair": ["#ffe8d4", "#fdd2b2", "#f2b996", "#cc8f70"], "fair.low": ["#7a4a3c"] * 4, "tan": ["#f8c8a0", "#e8ab7e", "#d39366", "#a36a47"], "tan.low": ["#b4574a"] * 4,
    "hair": ["#6f6876", "#4c4654", "#3a3542", "#2c2734"], "acid": ["#e2ffb8", "#a6ff4d", "#7fd330", "#559b20"], "acid.glow": ["#d4ff9c"] * 4,
    "teal": ["#86dbd2", "#38aca2", "#288a83", "#1b6361"], "teal.glow": ["#9ff5ea"] * 4,
    "leather": ["#b39a86", "#8f7866", "#766152", "#574639"], "dark": ["#2c2240"] * 4, "hazard.black": ["#3a3447", "#322c40", "#2c2638", "#262032"],
    "hazard": ["#ffdc7a", "#ffc23c", "#eea62c", "#bd7d1e"], "lamp": ["#fffbe0", "#fff0b0", "#ffe08a", "#ffc95a"],
}
NAMES = list(PAL)
LUT = np.array([[[int(h[i:i + 2], 16) for i in (1, 3, 5)] for h in PAL[n]] for n in NAMES], dtype=np.uint8)
C = {n: i for i, n in enumerate(NAMES)}
_roots = [n.split(".")[0] for n in NAMES]
GROUP = np.array([_roots.index(r) for r in _roots])
LIT = np.array([n in ("lamp", "beard.mouth", "acid.glow", "teal.glow", "fair.low", "tan.low") for n in NAMES])  # never shaded


def v3(*p):
    return np.array(p, dtype=float)


def turn(yaw=0.0, pitch=0.0, roll=0.0):
    """yaw about up, pitch lifts the front, roll about forward."""
    cy, sy, cp, sp, cr, sr = math.cos(yaw), math.sin(yaw), math.cos(pitch), math.sin(pitch), math.cos(roll), math.sin(roll)
    return (np.array([[cy, -sy, 0], [sy, cy, 0], [0, 0, 1]]) @ np.array([[cp, 0, -sp], [0, 1, 0], [sp, 0, cp]])
            @ np.array([[1, 0, 0], [0, cr, -sr], [0, sr, cr]]))


# ---------------------------------------------------------------- shapes (u forward, v left, w up)

class Model:
    """Triangles with smooth normals, plus the local coordinates that colour functions pick colours by."""

    def __init__(self):
        self.parts = []
        self.stack = [(np.eye(3), np.zeros(3))]

    def at(self, origin, rot=None):
        r, o = self.stack[-1]
        self.stack.append((r @ (np.eye(3) if rot is None else rot), r @ np.asarray(origin, float) + o))
        return self

    def __enter__(self):
        return self

    def __exit__(self, *_):
        self.stack.pop()

    def add(self, verts, normals, local, tris, colour, two_sided=False):
        r, o = self.stack[-1]
        self.parts.append((np.asarray(verts, float) @ r.T + o, np.asarray(normals, float) @ r.T,
                           np.asarray(local, float), np.asarray(tris, int), colour, two_sided))

    def grid(self, verts, normals, local, colour, two_sided=False):
        rows, cols = verts.shape[:2]
        i = np.arange((rows - 1) * cols).reshape(rows - 1, cols)[:, :-1].ravel()
        tris = np.concatenate([np.stack([i, i + 1, i + cols], 1), np.stack([i + 1, i + cols + 1, i + cols], 1)])
        self.add(verts.reshape(-1, 3), normals.reshape(-1, 3), local.reshape(-1, 3), tris, colour, two_sided)

    def surface(self, verts, colour, local=None, two_sided=True):
        """A grid whose normals come from its own shape."""
        n = np.cross(np.gradient(verts, axis=0), np.gradient(verts, axis=1))
        n /= np.linalg.norm(n, axis=2, keepdims=True) + 1e-9
        self.grid(verts, n, verts if local is None else local, colour, two_sided)

    def ball(self, centre, radii, colour, floor=None, rows=11, cols=19):
        a = np.linspace(0, math.pi, rows)[:, None]
        b = np.linspace(0, 2 * math.pi, cols)[None, :]
        unit = np.stack([np.sin(a) * np.cos(b), np.sin(a) * np.sin(b), np.cos(a) * np.ones_like(b)], -1)
        radii = np.asarray(radii, float)
        n = unit / radii
        verts = unit * radii + centre
        if floor is not None:
            verts[..., 2] = np.maximum(verts[..., 2], floor)
        self.grid(verts, n / np.linalg.norm(n, axis=-1, keepdims=True), unit * radii, colour)

    def limb(self, a, b, ra, rb, colour):
        a, b = np.asarray(a, float), np.asarray(b, float)
        axis = b - a
        length = np.linalg.norm(axis) or 1.0
        axis = axis / length
        side = np.cross(axis, v3(0, 0, 1) if abs(axis[2]) < 0.9 else v3(1, 0, 0))
        side /= np.linalg.norm(side)
        up = np.cross(side, axis)
        rows = [(0, t) for t in np.linspace(-math.pi / 2, 0, 4)] + [(1, t) for t in np.linspace(0, math.pi / 2, 4)]
        ang = np.linspace(0, 2 * math.pi, 13)[:, None]
        ringn = side * np.cos(ang) + up * np.sin(ang)
        verts, normals, local = [], [], []
        for end, tilt in rows:
            r = rb if end else ra
            n = ringn * math.cos(tilt) + axis * math.sin(tilt)
            verts.append((b if end else a) + n * r)
            normals.append(n)
            local.append(np.concatenate([np.full((13, 1), end + math.sin(tilt) * r / length), ringn @ np.stack([v3(1, 0, 0), v3(0, 1, 0)], 1)], 1))
        self.grid(np.array(verts), np.array(normals), np.array(local), colour)

    def block(self, centre, half, colour, r=1.5, rot=None):
        """A box with rounded edges."""
        half = np.asarray(half, float)
        r = min(r, half.min() * 0.98)
        q = lambda k, n: np.concatenate([np.linspace(i * math.pi / 2, (i + 1) * math.pi / 2, 3) for i in range(n)])
        a, b = q(0, 2)[:, None], q(0, 4)[None, :]
        n = np.stack([np.sin(a) * np.cos(b), np.sin(a) * np.sin(b), np.cos(a) * np.ones_like(b)], -1)
        su = np.repeat([1, -1, -1, 1], 3)[None, :] * np.ones((6, 1))
        sv = np.repeat([1, 1, -1, -1], 3)[None, :] * np.ones((6, 1))
        sw = np.repeat([1, -1], 3)[:, None] * np.ones((1, 12))
        verts = np.stack([su, sv, sw], -1) * (half - r) + n * r
        with self.at(centre, rot):
            wrap = lambda g: np.concatenate([g, g[:, :1]], 1)
            self.grid(wrap(verts), wrap(n), wrap(verts), colour)
            for s in (1, -1):
                k = half - r
                cap = np.array([[k[0], k[1], s * half[2]], [-k[0], k[1], s * half[2]], [-k[0], -k[1], s * half[2]], [k[0], -k[1], s * half[2]]])
                self.add(cap, np.tile(v3(0, 0, s), (4, 1)), cap, [[0, 1, 2], [0, 2, 3]], colour)

    def panel(self, outline, thick, colour, bevel=1.2, bulge=0.0):
        """A plate facing u: a convex outline of (v, w) points, `thick` deep, bulging forward by `bulge`."""
        o = np.asarray(outline, float)
        mid = o.mean(0)
        size = np.abs(o - mid).max()
        inner = mid + (o - mid) * (1 - bevel / size)
        out = o - mid
        out /= np.linalg.norm(out, axis=1, keepdims=True)
        n = len(o)
        for sign, x in ((1, thick / 2), (-1, -thick / 2)):
            rings, norms = [], []
            for t in (1, .75, .5, .25, 0.0):
                pts = mid + (inner - mid) * t
                rings.append(np.column_stack([np.full(n, x) + bulge * (1 - t * t), pts]))
                tilt = bulge * 2 * t / size
                nn = np.column_stack([np.ones(n) * sign, out * tilt * sign])
                norms.append(nn / np.linalg.norm(nn, axis=1, keepdims=True))
            rings, norms = np.array(rings), np.array(norms)
            wrap = lambda g: np.concatenate([g, g[:, :1]], 1)
            self.grid(wrap(rings), wrap(norms), wrap(rings), colour)
        rim = [(inner, thick / 2, .8), (o, thick / 2 - bevel, .15), (o, -thick / 2 + bevel, -.15), (inner, -thick / 2, -.8)]
        verts = np.array([np.column_stack([np.full(n, x), p]) for p, x, _ in rim])
        norms = np.array([np.column_stack([np.full(n, t), out * math.sqrt(1 - t * t)]) for _, _, t in rim])
        wrap = lambda g: np.concatenate([g, g[:, :1]], 1)
        self.grid(wrap(verts), wrap(norms), wrap(verts), colour)


def rounded(w, h, r, point=0.0):
    """The outline of a plate 2w wide and 2h tall with corners of radius r and a pointed foot."""
    pts = []
    for cx, cy, a0 in ((w - r, h - r, 0), (-w + r, h - r, 90), (-w + r, -h + r, 180), (w - r, -h + r, 270)):
        for a in np.radians(np.linspace(a0, a0 + 90, 5)):
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
        if a0 == 180 and point:
            pts.append((0, -h - point))
    return pts


# ---------------------------------------------------------------- movement

def foot(p, step):
    """Planted and carried back by the ground for half the cycle, then lifted and swung forward."""
    p %= 1
    if p < 0.5:
        return step * (0.5 - 2 * p), 0.0, 0.0
    q = (p - 0.5) * 2
    return step * (q * q * (3 - 2 * q) - 0.5), math.sin(q * math.pi) * 10, math.sin(q * math.pi) * (-.55 if q < .5 else .15)


def bend(a, b, length, toward):
    """The joint of a two-part limb whose parts add up to `length`."""
    d = b - a
    dist = np.linalg.norm(d)
    out = toward - d * np.dot(toward, d) / max(dist * dist, 1e-6)
    out /= np.linalg.norm(out)
    return (a + b) / 2 + out * math.sqrt(max(0.0, length ** 2 - dist ** 2)) / 2


def wrist(elbow, hand):
    d = hand - elbow
    return hand - d / np.linalg.norm(d) * 10


# ---------------------------------------------------------------- colours by place

def pick(n, base, *rules):
    out = np.full(n, C[base])
    for mask, name in rules:
        out[mask] = -1 if name is None else C[name]
    return out


def helmet_colour(rank):
    shell = "steel" if rank == 3 else "shell"

    def f(p):
        u, v, w = p.T
        a = np.abs(v)
        face = (u > 2) & (w < 5.5) & (a < 15.5)
        frame = (u > 0) & (w < 8) & (a < 18)
        return pick(len(p), shell, ((np.abs(a - 14.5) < .7) & (w > 5), "dark"), (frame, "frame"), (a < 5.5, "orange"),
                    (frame & (w < 5.5), "frame"), (face, None), (w < -15.5, "frame"))
    return f


def young_face(skin):
    def f(p):
        u, v, w = p.T
        a = np.abs(v)
        front = u > 0
        lash = (a > 7.6) & (a < 9.6) & (np.abs(w - 3.4 - (a - 7.6) * .3) < .7) if skin == "tan" else np.zeros(len(p), bool)
        return pick(len(p), skin, (front & (np.abs(a - 6.2) < 1.9) & (np.abs(w - .8) < 3.1), "dark"), (front & lash, "dark"),
                    (front & (np.abs(a - 6.8) < .7) & (np.abs(w - 2.2) < .9), "white"))
    return f


def chin_colour(skin):
    def f(p):
        u, v, w = p.T
        a = np.abs(v)
        mouth = (np.abs(w - .4 + a * .12) < 1.15) & (a < 3.4) if skin == "tan" else (np.abs(w - .4 + a * .1) < .6) & (a < 3.6)
        return pick(len(p), skin, ((u > 0) & mouth, skin + ".low"))
    return f


def face_colour(p):
    u, v, w = p.T
    a = np.abs(v)
    front = u > 0
    return pick(len(p), "skin",
                (front & (a > 8.4) & (a < 13) & (np.abs(w - .4 - (a - 10) * .25) < .45), "skin.low"),
                (front & (a > 9) & (np.abs(w + 1.4) < .4), "skin.low"),
                (front & (np.abs(a - 6.2) < 1.9) & (np.abs(w - 1.2) < 2.9), "dark"),
                (front & (np.abs(a - 6.8) < .65) & (np.abs(w - 2.4) < .8), "white"))


def beard_colour(p):
    u, v, w = p.T
    a = np.abs(v)
    return pick(len(p), "beard", ((w > 3.5) & (a > 3) & (a < 8.5) & (u > 0) & (w > 6.2 - a * .1), None),
                ((np.abs(w - 1.2 + a * .18) < .85) & (a < 5) & (u > 0), "beard.mouth"))


def visor_colour(p, notch=1.15):
    """Goggles pushed up on the helmet: a bright rim, two panes, the orange stripe between, two glints."""
    u, v, w = p.T
    a = np.abs(v)
    low = 6.2 + np.clip(5.2 - a, 0, 3) * notch  # the notch over the nose
    high = 17.5 - a * .07
    out = (u < 1.5) | (w < low) | (w > high)
    rim = (u < 3.4) | (w < low + 1.4) | (w > high - 1.4)
    slant = v - w * .55
    return pick(len(p), "glass", (a < 4.6, "glass.mid"), ((np.abs(slant - 6) < 1.7) | (np.abs(slant + 14) < 1.2), "glass.glint"),
                (rim, "gold"), (out, None))


def sleeve_colour(p):
    return pick(len(p), "suit", ((np.abs(p[:, 0] - .42) < .035) | (np.abs(p[:, 0] - .8) < .03), "suit.low"))


def patch_colour(p):
    return pick(len(p), "suit", ((np.abs(p[:, 0] - .3) < .26) & (np.abs(p[:, 2]) > .45), "cream"), ((np.abs(p[:, 0] - .85) < .04), "suit.low"))


def shield_colour(rank, w, h):
    def f(p):
        u, v, z = p.T
        a = np.abs(v)
        inset = np.minimum(w - a, h - np.abs(z))
        if rank == 3:
            inset = np.minimum(inset, (z + h + 9) * .8 - a * .55)
            r = np.hypot(v, z - 3)
            ray = np.mod(np.arctan2(z - 3, v) / (math.pi / 6) + .5, 1)
            return pick(len(p), "plate", ((np.abs(a - 9.5) < .5) & (z < -8), "rib"),
                        ((r > 8.5) & (r < 13.5) & (np.abs(ray - .5) < .2), "gold"), (inset < 4, "gold"), (u < 0, "rib"))
        stripes = np.where(np.mod(v * .9 + z, 11) < 6, C["hazard"], C["hazard.black"])
        out = pick(len(p), "suit", ((np.abs(v - z * .4 - 4) < .5) & (z < -h + 11) & (z > -h + 7), "suit.low"))
        rim = inset < 4.3
        out[rim] = stripes[rim]
        out[u < 0] = C["plate"]
        return out
    return f


# ---------------------------------------------------------------- the soldiers

def glove(m, at, rot, curl=1.0):
    """A closed hand: the palm at the origin, fingers wrapped round something along local v."""
    with m.at(at, rot):
        m.limb((-9, 0, 0), (-4, 0, 0), 6.6, 6.2, "glove")
        m.block((0, 0, 0), (5, 5.8, 4.6), "glove", r=3)
        for i in range(4):
            y = -4.8 + i * 3.2
            m.limb((4, y, 1.6), (6.6, y, -1.8 * curl), 2.1, 1.9, "glove")
            m.limb((6.6, y, -1.8 * curl), (3.6, y, -4.6 * curl), 1.9, 1.7, "glove")
        m.limb((-1, 5.5, 0), (4.5, 7, -2.5), 2.3, 2, "glove")


def gun(m, rank):
    """A stubby carbine along u, the grip at the origin."""
    L = (0, 2, 4)[rank - 1]
    m.block((-13, 0, 2), (6, 2.6, 4.2), "gun", r=1.4)                     # stock
    m.block((-18.5, 0, 1), (1.4, 3, 5.4), "rib", r=.9)                    # butt pad
    m.block((2, 0, 3.4), (11, 3.4, 4.2), "gun", r=1.3)                    # receiver
    m.block((2, -3.4, 4), (4.4, .8, 1.7), "rib", r=.4)                    # ejection port
    m.block((3, 0, 8.6), (6.5, 1.5, 1.2), "plate", r=.6)                  # rail
    m.block((-1, 0, 11), (2.6, 1.9, 1.9), "plate", r=.8)                  # sight
    m.block((0, 0, -4), (2, 2, 4.5), "rib", r=1, rot=turn(pitch=.25))      # grip
    m.block((8.5, 0, -4.5), (2.6, 1.9, 5.5 + L * .5), "orange" if rank > 1 else "rib", r=.9, rot=turn(pitch=-.15))
    m.block((20 + L, 0, 3.6), (8 + L, 3.9, 3.8), "gun", r=1.4)             # handguard
    for i in range(3):
        m.block((15 + L + i * 5, 0, -.6), (1.4, 3, 1.4), "rib", r=.6)     # ridges under it
        m.block((15 + L + i * 5, -3.7, 4.2), (1.5, .7, 1), "rib", r=.3)
    m.block((28 + 2 * L, 0, 3.6), (2.2, 4.4, 4.4), "plate", r=1.2)
    m.limb((29 + 2 * L, 0, 3.6), (35 + 2 * L, 0, 3.6), 2.2, 2.2, "steel")
    m.limb((35.5 + 2 * L, 0, 3.6), (37.3 + 2 * L, 0, 3.6), 1.2, 1.2, "dark")
    m.block((27 + 2 * L, 0, 8.6), (1.2, .8, 1.6), "plate", r=.4)          # front sight


def shield(m, rank):
    w, h = ((15, 25), (16.5, 29), (18.5, 31))[rank - 1]
    m.panel(rounded(w, h, 5 if rank < 3 else 3, 9 if rank == 3 else 0), 5, shield_colour(rank, w, h), bevel=1.4, bulge=0 if rank < 3 else 2.5)
    if rank < 3:
        with m.at((2.8, 0, 0)):
            m.panel(rounded(w - 5, h - 5, 3), 1.6, "suit", bevel=.7)       # raised face
            with m.at((.9, 0, h * .46)):
                m.panel(rounded(w - 7.5, 5.4, 1.8), 1.6, "frame", bevel=.6)
                m.panel(rounded(w - 9.6, 3.1, .8), 2, "dark", bevel=.2)    # the slot to look through
        if rank == 2:
            with m.at((4.6, 0, -6)):                                       # lamp and riveted foot plate
                m.ball((0, 0, 0), (2.4, 6.4, 6.4), "plate")
                m.ball((1.4, 0, 0), (2.6, 4.4, 4.4), "orange")
            with m.at((4.2, 0, -h + 10)):
                m.panel(rounded(w - 6.5, 3.6, 1.2), 1.6, "steel", bevel=.6)
    else:
        m.ball((4.8, 0, 3), (3, 8, 8), "gold")
        m.ball((6.4, 0, 3), (2.8, 5.8, 5.8), "lamp")
        with m.at((3.6, 0, h - 4)):
            m.panel(rounded(8, 3.6, 1.2), 3, "gold", bevel=.8)
    with m.at((-4, 0, 3)):                                                 # arm straps on the back
        m.block((0, 0, 6), (1.2, 8, 1.8), "leather", r=.6)
        m.block((0, 0, -6), (1.2, 8, 1.8), "leather", r=.6)


def cape(m, rank, top, sway, wind, cut=1.0):
    """Hangs from the shoulders, opens downward and folds deeper toward the hem."""
    length = (40, 45, 51)[rank - 1] * cut
    t = np.linspace(0, 1, 23)[:, None]
    a = np.linspace(-1, 1, 41)[None, :]
    spread = 21 + 7 * t
    fold = (np.sin(a * 9.5 + sway) * 2.6 + np.sin(a * 4.2 - sway * .7) * 1.6) * t ** 1.4
    u = -13 - (9 + wind) * t ** 1.25 * (1 - .3 * a * a) + 15 * np.abs(a) ** 2.6 * (1 - .25 * t) - fold
    v = np.sin(a * 1.35) * spread + sway * .8 * t
    w = top - 3 * np.abs(a) ** 2 - length * t - np.cos(a * 9.5 + sway) * 1.3 * t
    verts = np.stack(np.broadcast_arrays(u, v, w), -1)
    local = np.stack(np.broadcast_arrays(t, a, t), -1).astype(float)
    cloth, hem = ("white", "white", "orange")[rank - 1], (None, "orange", "gold")[rank - 1]
    m.surface(verts, (lambda p: pick(len(p), cloth, *(((p[:, 0] > 1 - .12 / max(cut, .6), hem),) if hem else ()))), local)


def scarf(m, rank, z):
    """The cloth wound round the neck, thicker in front, with folds."""
    a = np.linspace(0, 2 * math.pi, 41)[:, None]
    b = np.linspace(0, 2 * math.pi, 13)[None, :]
    thick = 5.4 + 1.5 * np.cos(a) + .7 * np.sin(a * 5)
    ru, rv = 11.5 + thick * np.cos(b), 15.5 + thick * np.cos(b)
    verts = np.stack([ru * np.cos(a) + 1, rv * np.sin(a), z + thick * .8 * np.sin(b) - 2.4 * np.cos(a) + .8 * np.sin(a * 3)], -1)
    n = np.stack([np.cos(a) * np.cos(b), np.sin(a) * np.cos(b), np.sin(b) * np.ones_like(a)], -1)
    m.grid(verts, n, verts, "orange" if rank == 3 else "white")


def pauldron(m, rank, side, at):
    if rank == 1:
        return
    col, rim = ("orange", "steel") if rank == 2 else ("gold", "steel")
    with m.at(at, turn(roll=-side * .35)):
        for i in range(rank):
            m.ball((0, side * i * 2.4, -i * 4.6), (10.5 - i * .8, 9.4 - i * .4, 7.4), lambda p, c=col, r=rim: pick(len(p), c, (p[:, 2] < 1.2, r), (p[:, 2] < -.8, None)), rows=17, cols=23)
        if rank == 3:
            m.ball((0, side * 2, 7), (2.4, 2.4, 2.4), "steel")


Pose = namedtuple("Pose", "z lean mix strike drive aim kick sway chest work")


def soldier(kind="warden", rank=1, phase=None, guard=1.0, strike=0.0, aim=0.0, kick=0.0, fall=0.0, work=None):
    """`phase` walks; otherwise he stands, `guard` 0 (as he walks) to 1 (weapon up).
    `strike` -1 (wound up) to 1 (the blow driven home); `aim` 0..1 brings the gun to the shoulder, `kick` 0..1 is the recoil of a shot,
    `fall` 0..1 topples him onto his back, `work` 0..1 is one turn of the engineer's wrench."""
    m = Model()
    walking = phase is not None
    p = phase or 0.0
    g = 0.0 if walking else guard
    mix = lambda walk, stand: walk + (stand - walk) * g
    drive = max(0.0, strike)
    advance = strike * (9 if strike > 0 else 5)  # the body goes with the shield, the feet hold the ground
    if walking:
        right, left = foot(p, CYCLE / 2), foot(p + 0.5, CYCLE / 2)
    else:
        right, left = (mix(-18, -12) - advance, 0, -.35 * drive), (mix(18, 12) - advance + drive * 13, 0, 0)
    if aim or work is not None:
        right, left = (-17, 0, 0), (14, 0, 0)
    bob = abs(math.sin(p * 2 * math.pi)) * 3 if walking else -3.2 * abs(strike) - 2 * aim + 1.2 * kick
    lean = mix(3, 5) + strike * 6 + 3 * aim - 8 * kick
    pitch = mix(-.05, -.1) - strike * .15 - .06 * aim + .1 * kick
    if work is not None:  # bent over the job, rocking with the wrench
        pull = math.cos(work * 2 * math.pi)
        bob, lean, pitch = -4 + pull * .8, 10 + pull * 1.6, -.24 - .03 * pull
    sway = math.sin(p * 4 * math.pi) * 1.1 if walking else strike
    z = bob
    m.at((advance, 0, 0))
    if fall:  # what he carries on his back keeps him off the ground
        load = {"warden": 0, "hunter": .5 * (rank > 1), "engineer": 1}[kind]
        m.at((44 * fall, 0, (14 + 10 * load) * fall), turn(pitch=(1.5 - .28 * load) * fall))

    # Legs: baggy trousers tucked into boots, square knee pads.
    for side, (along, lift, tilt) in ((-1, right), (1, left)):
        hip, ankle = v3(0, side * 8, 31 + z), v3(along, side * 9, 10 + lift)
        knee = bend(hip, ankle, 25, v3(1, side * .12, 0))
        m.limb(hip, knee, 9, 8.2, "suit")
        m.limb(knee, ankle + v3(0, 0, 3), 8.2, 7.2, sleeve_colour)
        shin = ankle - knee
        with m.at(knee + v3(6.6, 0, -.5), turn(pitch=math.atan2(shin[0], -shin[2]) * .6)):
            m.block((0, 0, 0), (2.2, 5.2, 5.6), "steel" if rank == 3 else "plate", r=1.8)
            m.block((1.6, 0, 0), (1.4, 3.4, 3.6), "gold" if rank == 3 else "orange" if rank == 2 else "rib", r=1)
        with m.at(ankle, turn(pitch=tilt)):
            m.limb((0, 0, 1), (0, 0, -4), 7, 6.8, "boot")
            m.ball((0, 0, 3.4), (7.8, 7.6, 2.2), "boot")
            m.ball((4, 0, -4.6), (11, 7.2, 6.6), "boot", floor=-8.6)
            m.block((3.6, 0, -8.6), (10.6, 6.6, 1.4), "sole", r=1.2)
            m.block((8, 0, -1.6), (3, 5, .6), "sole", r=.5, rot=turn(pitch=-.45))

    # Body: suit, armour in steps, belt with buckle and pouches.
    with m.at((lean * .25, 0, 31 + z), turn(pitch=pitch)):
        m.ball((0, 0, 13), (13.5, 18, 20), "suit")
        m.block((8.5, 0, 21.5), (5.4, 13.5, 8), "steel" if rank == 3 else "plate", r=3.4)
        for i in range(3):
            m.block((9.6 - i * .7, 0, 10.6 - i * 4.4), (4, 12.4 - i * .5, 2.5), "rib", r=1.5)
        m.block((-9.5, 0, 16), (4, 13, 11), "plate", r=3)
        for s in (-1, 1):
            m.limb((8, s * 10.5, 27), (-7, s * 10.5, 29), 2.6, 2.6, "rib")
            m.block((9.5, s * 10, 27), (2.6, 2.4, 2.8), "leather", r=.8)
        if rank > 1:
            m.block((14, 0, 22), (.9, 5.5, 1.4), "orange" if rank == 2 else "gold", r=.6)
            m.block((14, 0, 18.6), (.9, 3.4, 1.2), "orange" if rank == 2 else "gold", r=.6)
        m.ball((0, 0, 0), (15, 18.6, 4.4), "leather")
        m.block((14.6, 0, 0), (1.6, 4, 3.4), "gold" if rank == 3 else "teal" if kind == "engineer" else "acid" if kind == "hunter" else "orange", r=.8)
        for v, u in ((-14.5, 8), (13.5, 9), (-18, -4))[:2 if kind == "hunter" else 3]:
            with m.at((u, v, -3.5), turn(yaw=math.atan2(v, u + 6))):
                m.block((1, 0, 0), (3.6, 4.6, 5.4), "leather", r=1.3)
                m.block((2, 0, 3.2), (3.6, 5, 2.4), "leather", r=1.1)
                m.block((5.8, 0, 1.6), (.7, 1.5, 1), "steel", r=.4)

    chest = v3(lean * .55, 0, z)
    cape(m, rank, 62 + z, sway * 2, mix(7, 3) + strike * 8 + 9 * kick, {"warden": 1, "hunter": .66, "engineer": .42}[kind])
    scarf(m, rank, 62.5 + z)

    # Head: helmet with its frame and ear shells, goggles pushed up, and a face of their own.
    with m.at((2 + lean, -3.5 * aim, 83 - 2 * aim + z), turn(yaw=.05 * aim, pitch=.07 - .2 * (work is not None) - strike * .08 - .08 * aim + .12 * kick, roll=-.1 * aim)):
        m.limb((0, 0, -20), (0, 0, -14), 11, 12, "suit")
        m.ball((0, 0, 0), (22.5, 21.5, 22), helmet_colour(rank), rows=49, cols=81)
        skin = {"warden": "skin", "hunter": "fair", "engineer": "tan"}[kind]
        with m.at((2.4, 0, -4)):
            m.ball((0, 0, 0), (18, 16.6, 16.5), face_colour if kind == "warden" else young_face(skin), rows=49, cols=81)
            if kind == "warden":
                m.ball((17.8, 0, -2.2), (3.4, 3, 3.4), skin)
                m.ball((2.6, 0, -8.4), (16.4, 13.8, 9.4), beard_colour, rows=37, cols=61)
            else:
                m.ball((18, 0, -2.6), (2, 1.7, 1.9), skin)
                m.ball((2.6, 0, -8.6), (15.9, 13, 8.8), chin_colour(skin), rows=37, cols=61)
            for s in (-1, 1):
                thick, slope = {"warden": (1.25, .3), "hunter": (.95, .24), "engineer": (.75, -.05)}[kind]
                m.block((16.6, s * 6.4, 5.4), (1.4, 3.8, thick), "brow" if kind == "warden" else "hair", r=.7, rot=turn(yaw=s * .36, roll=s * slope))
                if kind == "warden":
                    m.ball((17.4, s * 2.6, -3.4), (2, 1.8, 1.6), skin)
        m.ball((0, 0, 0), (24.4, 23, 23.6), visor_colour if kind == "warden" else lambda p: visor_colour(p, 0), rows=61, cols=121)
        for s in (-1, 1):
            m.ball((-3, s * 18, -5), (10, 6, 11), "shell" if rank < 3 else "steel")
            m.block((-1, s * 23.2, 6), (3.4, 2.2, 6), "frame", r=1.4)
            m.block((4, s * 21, -11), (1.8, 1.6, 4), "rib", r=.8)
        if rank == 2 and kind == "warden":
            m.block((-6, -22, 13), (5, 2.6, 2.8), "gun", r=1.2)
            m.ball((-.6, -22, 13), (1.6, 2.2, 2.2), "lamp")
        if rank == 3 and kind == "warden":
            t = np.linspace(-.35, 2.35, 25)[:, None]
            h = np.linspace(0, 1, 5)[None, :]
            grow_ = np.sin((t + .35) / 2.7 * math.pi) ** .55
            r = 21 + h * 12 * grow_ + np.sin(t * 16) * .5 * h
            for v, flip in ((2.2, 1), (-2.2, -1)):
                m.surface(np.stack([np.cos(t + .35) * r, np.broadcast_to(v * (1 - h * .75), r.shape), np.sin(t + .35) * r], -1), "orange")
            m.block((21, 0, 16), (2.2, 3.4, 4), "gold", r=1.2, rot=turn(pitch=-.6))

        if kind == "hunter" and rank > 1:                                   # a scope folded down beside the goggles
            m.limb((4, -21, 10), (15, -18, 9), 3, 3, "gun")
            m.limb((15, -18, 9), (22, -16, 8), 3.8, 4.2, "plate")
            m.ball((24.4, -15.4, 7.8), (2, 3.2, 3.2), "acid.glow")
        if kind == "engineer":
            for i in range(5):                                             # ponytail, swinging behind the step
                k = i / 4
                m.ball((-21 - 9 * k ** .7, sway * 2.4 * k, -9 - 17 * k), (4.6 - 1.6 * k, 4.8 - 2 * k, 5.6 - 1.4 * k), "hair")
            m.ball((-20.5, 0, -8), (3, 5.2, 3), "teal")
            if rank == 3:
                m.block((19.5, 0, 19), (3, 5, 4), "frame", r=1.5, rot=turn(pitch=.75))
                m.ball((21.6, 0, 21), (2.6, 3.4, 3.4), "teal.glow")
    GEAR[kind](m, rank, Pose(z, lean, mix, strike, drive, aim, kick, sway, chest, work))
    pauldron(m, rank, 1, chest + v3(0, 21, 59))
    pauldron(m, rank, -1, chest + v3(0, -21, 59))
    return m


def arm(m, shoulder, hand, toward, reach=10):
    """A sleeve from shoulder to wrist; returns the elbow."""
    elbow = bend(shoulder, hand, 31, toward)
    m.limb(shoulder, elbow, 8.4, 7, patch_colour)
    d = hand - elbow
    m.limb(elbow, hand - d / np.linalg.norm(d) * reach, 7, 5.6, sleeve_colour)
    return elbow


def fist(m, elbow, hand, roll):
    d = hand - elbow
    with m.at(hand, turn(yaw=math.atan2(d[1], d[0]), pitch=math.atan2(d[2], math.hypot(d[0], d[1])))):
        glove(m, (0, 0, 0), turn(roll=roll))


def warden_gear(m, rank, q):
    z, lean, mix, strike, drive, aim, kick, chest = q.z, q.lean, q.mix, q.strike, q.drive, q.aim, q.kick, q.chest
    # Left arm holds the shield by its straps; right hand has the carbine.
    size = (0, 2, 3)[rank - 1]
    sc = v3(24 + strike * (15 if strike > 0 else 6), 11 - drive * 5 + 7 * aim, mix(35, 32) + drive * 5 - 5 * aim + 2 * kick + size + z)
    with m.at(sc, turn(yaw=.14 - strike * .22 + .3 * aim, pitch=-strike * .16)):
        shield(m, rank)
    grip, sh = sc + v3(-8.5, 2, 5), chest + v3(1, 19, 56)
    elbow = bend(sh, grip, 31, v3(-.3, 1, -.5))
    m.limb(sh, elbow, 8.4, 7, patch_colour)
    m.limb(elbow, wrist(elbow, grip), 7, 5.6, sleeve_colour)
    glove(m, grip, turn(yaw=-.2))
    hand = v3(13 + lean * .55 - strike * 6, -16, 40 + z) * (1 - aim) + v3(27 - 10 * kick, -9, 55 + 3 * kick) * aim
    sh = chest + v3(0, -19, 56)
    elbow = bend(sh, hand, 31, v3(-1 + aim, -.75 - .5 * aim, -.3 - .4 * aim))
    m.limb(sh, elbow, 8.4, 7, patch_colour)
    m.limb(elbow, wrist(elbow, hand), 7, 5.6, sleeve_colour)
    barrel = mix(-.5, -.16) * (1 - aim) + .26 * kick
    with m.at(hand, turn(yaw=mix(.16, .04) * (1 - aim), pitch=barrel)):
        gun(m, rank)
    d = hand - elbow
    with m.at(hand + v3(0, -1.5, -1), turn(yaw=math.atan2(d[1], d[0]), pitch=math.atan2(d[2], math.hypot(d[0], d[1])))):
        glove(m, (0, 0, 0), turn(roll=1.2))


# ---- Hunter: a long rifle with a blade, fed with solvent

def tube(m, points, radius, colour, steps=9):
    """A hose along a curve through three control points."""
    a, b, c = (np.asarray(p, float) for p in points)
    t = np.linspace(0, 1, steps)[:, None]
    line = a * (1 - t) ** 2 + 2 * b * t * (1 - t) + c * t ** 2
    for p, q in zip(line, line[1:]):
        m.limb(p, q, radius, radius, colour)


def rifle(m, rank, glow):
    L = (0, 2, 4)[rank - 1]
    m.block((-13, 0, 1), (7, 2.7, 4.6), "gun", r=1.4, rot=turn(pitch=.08))
    m.block((-20, 0, .4), (1.4, 3, 5.6), "rib", r=.9)
    m.block((3, 0, 3.2), (11, 3.6, 4.6), "gun", r=1.3)
    m.block((2, -3.7, 4), (4.6, .8, 1.8), "rib", r=.4)
    m.block((0, 0, -4), (2, 2, 4.5), "rib", r=1, rot=turn(pitch=.25))
    m.block((9, 0, -3.6), (3, 2, 4), "rib", r=.9)
    m.block((22, 0, 3.4), (10, 3.8, 3.9), "gun", r=1.4)
    for i in range(4):
        m.block((15 + i * 4.6, 0, -.9), (1.2, 2.9, 1.2), "rib", r=.5)
        m.block((15 + i * 4.6, -3.7, 4.4), (1.3, .7, 1), "acid" if rank == 3 else "rib", r=.3)
    m.block((9, 0, 8.4), (10, 1.5, 1.1), "plate", r=.6)
    if rank == 1:
        m.block((2, 0, 11), (2.8, 1.9, 1.9), "plate", r=.8)
    else:                                                                  # telescope
        m.limb((-3, 0, 12.6), (11, 0, 12.6), 2.5, 2.5, "plate")
        m.limb((11, 0, 12.6), (14, 0, 12.6), 3.4, 3.4, "gun")
        m.ball((16.8, 0, 12.6), (1.2, 2.7, 2.7), "acid.glow")
    m.limb((32, 0, 4), (40 + L, 0, 4), 2.3, 2.3, "gun")
    m.limb((40 + L, 0, 4), (43 + L, 0, 4), 3.3, 3.3, "acid" if rank == 3 else "plate")
    m.limb((45 + L, 0, 4), (46.4 + L, 0, 4), 1.3, 1.3, "dark")
    m.block((36, 0, -1), (2.2, 2.2, 2.8), "plate", r=.8)                    # blade under the barrel
    h, col = (2.6, 3, 4)[rank - 1], "acid" if rank == 3 else "steel"
    tip = 54 + L
    blade = np.array([[37, 1.1, -2 + h], [37, 1.1, -2 - h], [tip - 7, .9, -2 - h], [tip, 0, -1.4 + h * .4], [tip - 9, .9, -2 + h]])
    for side in (1, -1):
        pts = blade * [1, side, 1]
        m.add(pts, np.tile(v3(.2, side, .35), (5, 1)), pts, [[0, 1, 2], [0, 2, 4], [4, 2, 3]], col, True)
    m.limb((39, 0, -2), (tip - 9, 0, -2), 1.35, .9, "acid.glow" if glow or rank == 3 else "acid" if rank == 2 else "steel")


def canister(m, at, radius, height, liquid="acid"):
    with m.at(at):
        m.limb((0, 0, -height / 2), (0, 0, height / 2), radius, radius, liquid)
        m.limb((0, 0, height / 2 + 1), (0, 0, height / 2 + 4), radius * .8, radius * .5, "steel")
        m.ball((0, 0, height / 2 + radius * .62), (radius * 1.05, radius * 1.05, 2), "steel")
        m.ball((0, 0, -height / 2 - radius * .4), (radius * 1.05, radius * 1.05, 2.4), "steel")
        m.limb((radius * .8, 0, -height * .3), (radius * .8, 0, height * .3), .9, .9, "acid.glow")


def hunter_gear(m, rank, q):
    back = max(0.0, -q.strike)
    hand = (v3(8, -15, 40) + (v3(10, -14, 44) - v3(8, -15, 40)) * q.mix(0, 1) + v3(q.lean * .5, 0, q.z)) * (1 - q.aim) + v3(20 - 10 * q.kick, -9, 55 + 3 * q.kick) * q.aim
    hand = hand + v3(-9, -1, 2) * back + (v3(19, -6, 45 + q.z) - hand) * q.drive
    rot = turn(yaw=q.mix(.42, .22) * (1 - q.aim) * (1 - q.drive), pitch=q.mix(-.42, -.16) * (1 - q.aim) * (1 - q.drive) + .24 * q.kick)
    with m.at(hand, rot):
        rifle(m, rank, q.drive > .4)
    fore = hand + rot @ v3(15, 0, -1.5)
    twist = max(q.aim, q.drive)
    elbow = arm(m, q.chest + v3(1 + 9 * twist, 19 - 3 * twist, 56), fore, v3(-.2, .9, -.9))
    fist(m, elbow, fore, -1.2)
    palm = hand + v3(0, -1.5, -1)
    elbow = arm(m, q.chest + v3(-4 * twist, -19, 56), palm, v3(-1 + q.aim, -.75 - .5 * q.aim, -.3 - .4 * q.aim))
    fist(m, elbow, palm, 1.2)
    # Solvent: a can on the hip feeding the rifle; tanks on the back from rank 2.
    hip = v3(1 + q.lean * .25, -22, 30 + q.z)
    canister(m, hip, 5.6, 9)
    inlet = hand + rot @ v3(6, -4.4, 1)
    tube(m, (hip + v3(5, -2, 1), (hip + inlet) / 2 + v3(14, -9, -13), inlet), 1.7, "acid")
    m.limb(inlet, inlet + rot @ v3(0, 2, 0), 2.6, 2.6, "steel")
    if rank > 1:
        for side in ((0,) if rank == 2 else (-8.5, 8.5)):
            canister(m, q.chest + v3(-23.5, side, 47), 7.6 if rank == 2 else 8, 19 if rank == 2 else 23)
        m.block(q.chest + v3(-20, 0, 47), (4, 10 if rank == 2 else 17, 3), "leather", r=1.2)
    if rank == 3:                                                          # pennant on a whip aerial
        foot_, top = q.chest + v3(-20, 14, 62), q.chest + v3(-25 - 3 * q.kick, 15, 112)
        m.limb(foot_, top, 1.3, .9, "steel")
        t = np.linspace(0, 1, 13)[:, None]
        h = np.linspace(-1, 1, 5)[None, :]
        wave = np.sin(t * 6 - q.sway * 1.5) * 2.6 * t
        m.surface(np.stack([top[0] - 1 - 25 * t * np.ones_like(h), top[1] + wave * np.ones_like(h), top[2] - 8 - 2 * t + h * 7 * (1 - t * .85)], -1), "acid")


# ---- Engineer: pack, folding arms, wrench and pistol

def wrench(m, rank):
    """Handle along u from the hand, open jaws at the far end."""
    k, col = (1, 1.1, 1.22)[rank - 1], "gold" if rank == 3 else "steel"
    m.limb((-15 * k, 0, 0), (21 * k, 0, 0), 2.7 * k, 2.9 * k, col)
    m.limb((-16 * k, 0, 0), (-9 * k, 0, 0), 3.5 * k, 3.5 * k, "teal")
    m.ball((24 * k, 0, 0), (7.4 * k, 3.4 * k, 7.6 * k), col)
    for s in (-1, 1):
        m.block((31 * k, 0, s * 5.4 * k), (6 * k, 3 * k, 2.6 * k), col, r=1.3, rot=turn(pitch=-s * .16))
    m.block((29.5 * k, 0, 0), (1.6 * k, 3.5 * k, 3 * k), "dark", r=.6)
    if rank > 1:
        m.block((13 * k, 0, 0), (2.6, 3.8, 3.8), "orange" if rank == 2 else "teal", r=1.2)
    if rank == 3:                                                          # hammer block on the back of the head
        m.block((22 * k, 0, 11 * k), (5 * k, 4.6 * k, 4 * k), "steel", r=1.4)


def pistol(m, rank):
    m.block((5, 0, 3.4), (9, 2.6, 3), "gun", r=1.1)
    m.block((0, 0, -2.6), (2.4, 2.1, 4.6), "rib", r=1, rot=turn(pitch=.2))
    m.block((3, 0, 6.6), (6, 1, .8), "plate", r=.4)
    m.block((8, 0, .2), (4, 1.6, 1.3), "teal", r=.6)
    m.limb((14, 0, 3.8), (16.5, 0, 3.8), 1.9, 1.9, "teal.glow" if rank == 3 else "steel")


def folding_arm(m, base, elbow, knee, claw, tool):
    """Two steel links with teal bearings and a claw; `tool` welds instead."""
    for a, b in ((base, elbow), (elbow, knee), (knee, claw)):
        m.limb(a, b, 3.5, 3.1, "steel")
    for p, size in ((base, 5), (elbow, 5.4), (knee, 4.8)):
        m.ball(p, (size, size, size), "gun")
        for s in (-1, 1):
            m.ball(p + v3(0, s * size * .72, 0), (2.7, 2, 2.7), "teal")
    d = (claw - knee) / np.linalg.norm(claw - knee)
    m.ball(claw, (4, 4, 4), "gun")
    if tool:
        m.limb(claw, claw + d * 9, 2.8, 2, "orange")
        m.ball(claw + d * 12, (2, 2, 2), "teal.glow")
        return
    side = np.cross(d, v3(0, 1, 0))
    side /= np.linalg.norm(side)
    for s in (-1, 1):
        mid = claw + d * 5 + side * s * 5.4
        m.limb(claw, mid, 2.2, 2, "steel")
        m.limb(mid, claw + d * 12 + side * s * 2.4, 2, 1.2, "steel")


def engineer_gear(m, rank, q):
    # Pack on the back with side pouches, tools and a lit core at rank 3.
    with m.at(q.chest + v3(-25, 0, 46), turn(pitch=-.05)):
        m.block((0, 0, 0), (8.5, 15, 18), "plate", r=4)
        m.block((-1, 0, 15), (8.6, 15.6, 5), "suit", r=3)
        m.block((-8.4, 0, -5), (2.4, 9.5, 8), "teal", r=1.6)
        m.block((-9.8, 0, 1.6), (1.8, 9.9, 2), "suit", r=.9)
        for s in (-1, 1):
            m.block((0, s * 16.4, -6), (5.6, 3.6, 9), "teal", r=1.8)
            m.block((0, s * 16.8, 2.4), (6, 3.8, 1.9), "suit", r=.9)
        m.limb((-1, -17.5, 4), (-1, -17.5, 17), 1.7, 1.7, "steel")          # spanner and screwdriver in the pocket
        m.block((-1, -17.5, 19), (3.6, 1.5, 2.6), "steel", r=.8)
        m.limb((2, 17.5, 4), (2, 17.5, 11), 1.2, 1.2, "steel")
        m.limb((2, 17.5, 11), (2, 17.5, 17), 2.1, 2.1, "orange")
        if rank == 3:
            m.ball((-9.4, 0, 9), (3, 6.4, 6.4), "gold")
            m.ball((-11, 0, 9), (2.6, 4.4, 4.4), "teal.glow")
    top = q.chest + v3(-25, 0, 63)
    b = q.sway * 1.6
    r_ = q.drive * 22
    arms = [(v3(0, -9, 0), v3(-13, -22, 27), v3(-3 + r_, -31, 55 + b - q.drive * 12), v3(15 + r_, -33, 41 + b - q.drive * 18), False),
            (v3(0, 9, 0), v3(-14, 23, 25), v3(-5, 32, 52 - b), v3(12, 35, 40 - b), False),
            (v3(-3, 0, 0), v3(-21, 1, 27), v3(-15, 1, 54 + b * .6), v3(1, 1, 60 + b * .6), True)]
    if q.work is not None:  # the first arm welds beside the wrench, the others hold the plate steady
        jig = math.sin(q.work * 4 * math.pi) * 2.5
        arms[0] = (v3(0, -9, 0), v3(-4, -25, 32), v3(32, -29, 22), v3(52, -19 + jig, -8), True)
        arms[1] = (v3(0, 9, 0), v3(-6, 25, 30), v3(28, 31, 26), v3(52, 25, 2), False)
    for base, elbow, knee, claw, tool in arms[:rank]:
        folding_arm(m, top + base, top + elbow, top + knee, top + claw, tool)
    # Left hand: the wrench rests on the shoulder, swings up and slams down.
    if q.work is not None:
        turn_ = .2 + .75 * math.cos(q.work * 2 * math.pi)
        bolt, along = v3(47, 4, 41), v3(math.cos(turn_), 0, math.sin(turn_))
        hand = bolt - along * 27
        with m.at(hand, turn(pitch=turn_)):
            wrench(m, rank)
        for side, grip in ((1, hand + along * 5 + v3(0, 1, 0)), (-1, hand - along * 7 - v3(0, 1, 0))):
            elbow = arm(m, q.chest + v3(6, side * 18, 55), grip, v3(-.4, side, -.8))
            fist(m, elbow, grip, -.6 * side)
        with m.at(q.chest + v3(-1, -21, 27), turn(pitch=-1.4)):
            pistol(m, rank)
        return
    up, down = max(0.0, -q.strike), q.drive
    rest = q.chest + v3(15, 22, 54)
    hand = rest + (q.chest + v3(4, 20, 80) - rest) * up + (v3(29, 6, 40 + q.z) - rest) * down
    with m.at(hand, turn(yaw=.3 * (1 - down) - .1 * down, pitch=.62 + 1.15 * up - 1.15 * down)):
        wrench(m, rank)
    elbow = arm(m, q.chest + v3(1, 19, 56), hand, v3(-.2, 1, -.8))
    fist(m, elbow, hand, -.5)
    # Right hand: a pistol held low, raised to fire.
    low = q.chest + v3(q.mix(9, 14), -21, q.mix(32, 38))
    hand = low * (1 - q.aim) + v3(36 - 8 * q.kick, -10, 57 + 4 * q.kick) * q.aim + v3(-6, 0, 3) * down
    with m.at(hand, turn(yaw=.1 * (1 - q.aim), pitch=q.mix(-.75, -.4) * (1 - q.aim) + .42 * q.kick) * 1.25):  # a size up, to read in the game
        pistol(m, rank)
    palm = hand + v3(-1, -.5, -1)
    elbow = arm(m, q.chest + v3(5 * q.aim, -19, 56), palm, v3(-.7, -.8, -.5))
    fist(m, elbow, palm, 1.2)


GEAR = {"warden": warden_gear, "hunter": hunter_gear, "engineer": engineer_gear}


# ---------------------------------------------------------------- camera

LIGHT = v3(-0.5, 0.62, 0.6)
LIGHT /= np.linalg.norm(LIGHT)


def grow(mask, radius):
    size = 2 * int(math.ceil(radius)) + 1
    img = Image.fromarray((mask * 255).astype(np.uint8))
    if radius < 1:
        return mask
    return np.asarray(img.filter(ImageFilter.MaxFilter(size)).filter(ImageFilter.GaussianBlur(radius * .5))) > 127


def raster(x, y, depth, tris, size, allowed=None):
    """The nearest triangle at every pixel a mesh covers: pixel rows and columns, triangle, weights, depth."""
    x, y, d = x[tris], y[tris], depth[tris]
    x0, x1 = np.maximum(0, np.ceil(x.min(1) - .5)).astype(int), np.minimum(size - 1, np.floor(x.max(1) - .5)).astype(int)
    y0, y1 = np.maximum(0, np.ceil(y.min(1) - .5)).astype(int), np.minimum(size - 1, np.floor(y.max(1) - .5)).astype(int)
    area = (x[:, 1] - x[:, 0]) * (y[:, 2] - y[:, 0]) - (x[:, 2] - x[:, 0]) * (y[:, 1] - y[:, 0])
    ok = (x0 <= x1) & (y0 <= y1) & (np.abs(area) > 1e-6)
    if allowed is not None:
        ok &= allowed
    ids = np.nonzero(ok)[0]
    wide = (x1 - x0 + 1)[ids]
    count = wide * (y1 - y0 + 1)[ids]
    t = np.repeat(ids, count)
    step = np.arange(count.sum()) - np.repeat(np.cumsum(count) - count, count)
    w = np.repeat(wide, count)
    px, py = x0[t] + step % w, y0[t] + step // w
    gx, gy = px + .5, py + .5
    a = ((x[t, 2] - x[t, 1]) * (gy - y[t, 1]) - (gx - x[t, 1]) * (y[t, 2] - y[t, 1])) / area[t]
    b = ((x[t, 0] - x[t, 2]) * (gy - y[t, 2]) - (gx - x[t, 2]) * (y[t, 0] - y[t, 2])) / area[t]
    c = 1 - a - b
    hit = (a >= -1e-6) & (b >= -1e-6) & (c >= -1e-6)
    t, px, py, bary = t[hit], px[hit], py[hit], np.stack([a[hit], b[hit], c[hit]], 1)
    z = (bary * d[t]).sum(1)
    order = np.lexsort((-z, py * size + px))
    cell = (py * size + px)[order]
    first = order[np.concatenate([[True], cell[1:] != cell[:-1]])] if len(order) else order
    return py[first], px[first], t[first], bary[first], z[first]


def sheet_cell(cell, units):
    """All soldiers are drawn at one scale, so a wider view gets a larger cell."""
    return int(round(cell * units / UNITS["warden"] / 2)) * 2


def render(model, heading_deg, cell, units):
    cell = sheet_cell(cell, units)
    ss = 3 if cell <= 160 else 2
    size = cell * ss
    k = size / units
    h = math.radians(heading_deg)
    ch, sh, se, ce = math.cos(h), math.sin(h), math.sin(ELEVATION), math.cos(ELEVATION)
    cam = np.array([[ch, -sh, 0], [sh * se, ch * se, ce], [-sh * ce, -ch * ce, se]])  # right, up, toward camera
    ox, oy = size / 2, size * FEET

    # The light's own view of the soldier, to find what stands in its way.
    lx = np.cross(v3(0, 1, 0), LIGHT)
    lx /= np.linalg.norm(lx)
    ly = np.cross(LIGHT, lx)
    lsize, lk = 260, 260 / 190
    lz = np.full((lsize, lsize), -1e9)
    seen = [(verts @ cam.T, normals @ cam.T) for verts, normals, *_ in model.parts]
    mid = v3(0, 45, 0)
    for (q, _), (_, _, local, tris, col, _) in zip(seen, model.parts):
        allowed = col(local[tris].mean(1)) >= 0 if callable(col) else None
        ys, xs, _, _, z = raster((q - mid) @ lx * lk + lsize / 2, (q - mid) @ ly * lk + lsize / 2, q @ LIGHT, tris, lsize, allowed)
        lz[ys, xs] = np.maximum(lz[ys, xs], z)

    zbuf = np.full((size, size), -1e9)
    part = np.zeros((size, size), int)
    colour = np.zeros((size, size), int)
    lit = np.zeros((size, size))
    for pid, ((q, n), (_, _, local, tris, col, two_sided)) in enumerate(zip(seen, model.parts), 1):
        front = None if two_sided else n[tris, 2].max(1) >= 0
        ys, xs, t, bary, z = raster(q[:, 0] * k + ox, oy - q[:, 1] * k, q[:, 2], tris, size, front)
        near = z > zbuf[ys, xs]
        ys, xs, t, bary, z = ys[near], xs[near], tris[t[near]], bary[near][:, :, None], z[near]
        if not len(ys):
            continue
        cols = col((bary * local[t]).sum(1)) if callable(col) else np.full(len(ys), C[col])
        nn = (bary * n[t]).sum(1)
        nn /= np.linalg.norm(nn, axis=1, keepdims=True) + 1e-9
        if two_sided:
            nn[nn[:, 2] < 0] *= -1
        keep = cols >= 0
        ys, xs = ys[keep], xs[keep]
        zbuf[ys, xs], part[ys, xs], colour[ys, xs], lit[ys, xs] = z[keep], pid, cols[keep], (nn @ LIGHT)[keep]

    solid = part > 0
    ys, xs = np.nonzero(solid)
    pos = np.stack([(xs + .5 - ox) / k, (oy - ys - .5) / k, zbuf[solid]], 1)
    gx = ((pos - mid) @ lx * lk + lsize / 2).astype(int)
    gy = ((pos - mid) @ ly * lk + lsize / 2).astype(int)
    here, blocked = pos @ LIGHT + 7, np.zeros(len(pos))
    for i in (-1, 0, 1):
        for j in (-1, 0, 1):
            blocked += lz[np.clip(gy + i, 0, lsize - 1), np.clip(gx + j, 0, lsize - 1)] > here
    veil = np.zeros((size, size), np.uint8)
    veil[solid] = blocked / 9 * 255
    shaded = np.asarray(Image.fromarray(veil).filter(ImageFilter.GaussianBlur(size / 260))) > 128
    tone = np.where(lit > .965, 0, np.where(lit > .5, 1, np.where(lit > -.08, 2, 3)))
    tone = np.where(shaded, np.minimum(tone + (tone == 0) + 1, 3), tone)
    tone[LIT[colour]] = 1
    rgb = LUT[colour, tone]

    # Inner lines: a step in depth, or two materials meeting.
    group = GROUP[colour]
    fine, bold = np.zeros((size, size), bool), np.zeros((size, size), bool)
    for ax in (0, 1):
        a, b = (np.s_[1:, :], np.s_[:-1, :]) if ax == 0 else (np.s_[:, 1:], np.s_[:, :-1])
        both = solid[a] & solid[b]
        step = np.abs(zbuf[a] - zbuf[b])
        fine[a] |= both & ((group[a] != group[b]) | ((step > 1.6) & (part[a] != part[b])))
        bold[a] |= both & (step > 7)
    px = size / 128 * 152 / units  # lines as thick on every soldier
    rgb[(grow(fine, .3 * px) | grow(bold, .65 * px)) & solid] = OUTLINE
    out = np.zeros((size, size, 4), np.uint8)
    yy, xx = np.mgrid[0:size, 0:size]
    out[((xx - ox - 2 * k) / (29 * k)) ** 2 + ((yy - oy) / (29 * se * k)) ** 2 < 1] = (*OUTLINE, 82)
    out[grow(solid, 1.55 * px)] = (*OUTLINE, 255)
    out[solid] = np.concatenate([rgb[solid], np.full((solid.sum(), 1), 255, np.uint8)], 1)
    # Resize with premultiplied alpha, so no dark or white fringe appears.
    return Image.fromarray(out).convert("RGBa").resize((cell, cell), Image.LANCZOS).convert("RGBA")


def frame(job):
    kind, rank, pose, heading, cell = job
    return render(soldier(kind, rank, **pose), heading, cell, FALL_UNITS[kind] if "fall" in pose else UNITS[kind])


WALK = [{"phase": f / 8} for f in range(8)]
FIGHT = ([{"guard": g} for g in (.3, .65, .9)] + [{}]
         + [{"strike": s} for s in (-.4, -.85, -.7, .5, 1, .95, .65, .3, .08)])
SHOOT = [{"aim": .35}, {"aim": .75}, {"aim": 1.0}] + [{"aim": 1.0, "kick": k} for k in (1, .7, .38, .13)]


FALL = [{"strike": -.6, "fall": .05}, {"strike": -1.0, "fall": .2}, {"strike": -.7, "fall": .46}, {"strike": -.35, "fall": .78},
        {"fall": 1.0}, {"fall": .93}, {"fall": 1.0}]
WORK = [{"work": f / 8} for f in range(8)]
FALL_UNITS = {"warden": 204.0, "hunter": 236.0, "engineer": 204.0}  # lying down takes a wider cell, the pennant most of all


def render_all(jobs):
    with Pool(max(1, (os.cpu_count() or 2) // 2)) as pool:
        return pool.map(frame, jobs, chunksize=2)


if __name__ == "__main__":
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    folder, cell = sys.argv[1], int(sys.argv[2]) if len(sys.argv) > 2 else 128
    os.makedirs(folder, exist_ok=True)
    kinds = sys.argv[4].split(",") if len(sys.argv) > 4 else list(UNITS)
    for kind in kinds:
        for rank in [int(c) for c in (sys.argv[3] if len(sys.argv) > 3 else "123")]:
            eight = [h for _, h in HEADINGS]
            sixteen = [-90 + i * 22.5 for i in range(16)]
            sheets = [("walk", [(p, h) for h in eight for p in WALK], len(WALK)), ("fight", [(p, h) for h in eight for p in FIGHT], len(FIGHT)),
                      ("shoot", [(p, h) for h in sixteen for p in SHOOT], len(SHOOT)), ("turn", [({}, h) for h in sixteen], 16), ("fall", [(p, h) for h in eight for p in FALL], len(FALL))]
            if kind == "engineer":
                sheets.append(("work", [(p, h) for h in eight for p in WORK], len(WORK)))
            if len(sys.argv) > 5:
                sheets = [s for s in sheets if s[0] in sys.argv[5].split(",")]
            frames = iter(render_all([(kind, rank, p, h, cell) for _, poses, _ in sheets for p, h in poses]))
            for name, poses, columns in sheets:
                size = sheet_cell(cell, FALL_UNITS[kind] if name == "fall" else UNITS[kind])
                img = Image.new("RGBA", (size * columns, size * (len(poses) // columns)))
                for i in range(len(poses)):
                    img.paste(next(frames), (i % columns * size, i // columns * size))
                path = os.path.join(folder, f"{kind}_r{rank}_{name}.png")
                img.save(path)
                print("wrote", path, img.size)
