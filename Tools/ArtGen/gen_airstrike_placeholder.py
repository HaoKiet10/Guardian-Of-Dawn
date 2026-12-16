"""Placeholder art for the airstrike skill (T45), drawn by code to the approved spec.

design/assets/specs/airstrike-assets.md:
  ASSET-309 air_ca_voi_fly_e.png              224x224 cells, 9 rows (S SSE SE ESE E ENE NE NNE N) x 4 frames
  ASSET-310 air_ca_voi_fly_w.png              224x224 cells, 7 rows (SSW SW WSW W WNW NW NNW) x 4 frames
  ASSET-311 vfx_airstrike_bomb_heavy_fall.png 32x64 cells, 4 frames
  ASSET-312 vfx_airstrike_blast.png           192x192 cells, 8 frames

The plane is the low-poly block model from the "Ca Voi 16 huong" mockup, projected at the 3/4 camera
(38 degrees), lit from the top left in three tones with the #2c2240 outline. Every row is drawn, none is
mirrored, so the light stays on the top left. Replace the files with the painted art when it exists; the
game slices them by the cell sizes above, so keep those.

Run: python Tools/ArtGen/gen_airstrike_placeholder.py
"""
import math
import os

from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "Assets", "Art", "Airstrike", "Resources", "Airstrike")

OUTLINE = (0x2C, 0x22, 0x40, 255)
SS = 4  # supersampling
ELEVATION = math.radians(38)

PAL = {
    "olive": ["#a6b16c", "#7d8b58", "#545e38"],
    "steel": ["#7d8596", "#4a505e", "#323845"],
    "glass": ["#d8f0ff", "#9fd3ff", "#5f97c4"],
    "amber": ["#ffd27a", "#ff9f1c", "#c26a0a"],
    "ring": ["#2c2240", "#2c2240", "#2c2240"],
    "blade": ["#323845", "#323845", "#323845"],
}


def rgba(hex_color, alpha=255):
    h = hex_color.lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), alpha)


# ---------------------------------------------------------------- plane model (u forward, v left, w up)

def newell(p):
    x = y = z = 0.0
    for i in range(len(p)):
        a, b = p[i], p[(i + 1) % len(p)]
        x += (a[1] - b[1]) * (a[2] + b[2])
        y += (a[2] - b[2]) * (a[0] + b[0])
        z += (a[0] - b[0]) * (a[1] + b[1])
    return [x, y, z]


def add_face(faces, p, hint, col, line=False, bias=0.0, always=False):
    n = newell(p)
    c = [sum(q[i] for q in p) / len(p) for i in range(3)]
    if sum(n[i] * (c[i] - hint[i]) for i in range(3)) < 0:
        n = [-n[0], -n[1], -n[2]]
    length = math.sqrt(sum(v * v for v in n)) or 1.0
    faces.append({"p": p, "n": [v / length for v in n], "col": col, "line": line, "bias": bias, "always": always})


def loft(faces, sections, v0, w0, col_fn):
    def ring(s):
        r = []
        for k in range(8):
            a = math.radians(k * 45 + 22.5)
            r.append([s[0], v0 + math.cos(a) * s[1], w0 + (s[2] if len(s) > 2 else 0) + math.sin(a) * s[1]])
        return r

    rings = [ring(s) for s in sections]
    off = lambda s: s[2] if len(s) > 2 else 0
    for i in range(len(sections) - 1):
        hint = [(sections[i][0] + sections[i + 1][0]) / 2, v0, w0 + (off(sections[i]) + off(sections[i + 1])) / 2]
        for k in range(8):
            add_face(faces, [rings[i][k], rings[i][(k + 1) % 8], rings[i + 1][(k + 1) % 8], rings[i + 1][k]], hint, col_fn(i, k))
    add_face(faces, list(rings[0]), [sections[0][0] + 6, v0, w0 + off(sections[0])], col_fn(0, -1), line=True)
    e = len(sections) - 1
    add_face(faces, list(rings[e]), [sections[e][0] - 6, v0, w0 + off(sections[e])], col_fn(e - 1, -1), line=True)


def slab(faces, poly, w0, w1, col, sides=None):
    cu = sum(q[0] for q in poly) / len(poly)
    cv = sum(q[1] for q in poly) / len(poly)
    hint = [cu, cv, (w0 + w1) / 2]
    add_face(faces, [[q[0], q[1], w1] for q in poly], hint, col, line=True)
    add_face(faces, [[q[0], q[1], w0] for q in poly], hint, col, line=True)
    for i in range(len(poly)):
        if sides is not None and not sides[i]:
            continue
        a, b = poly[i], poly[(i + 1) % len(poly)]
        add_face(faces, [[a[0], a[1], w0], [b[0], b[1], w0], [b[0], b[1], w1], [a[0], a[1], w1]], hint, col, line=True)


def slab_v(faces, poly, v0, v1, col):
    cu = sum(q[0] for q in poly) / len(poly)
    cw = sum(q[1] for q in poly) / len(poly)
    hint = [cu, (v0 + v1) / 2, cw]
    add_face(faces, [[q[0], v1, q[1]] for q in poly], hint, col, line=True)
    add_face(faces, [[q[0], v0, q[1]] for q in poly], hint, col, line=True)
    for i in range(len(poly)):
        a, b = poly[i], poly[(i + 1) % len(poly)]
        add_face(faces, [[a[0], v0, a[1]], [b[0], v0, b[1]], [b[0], v1, b[1]], [a[0], v1, a[1]]], hint, col, line=True)


def plane_mesh():
    faces = []
    fuselage = [[-106, 4, 7], [-84, 11, 4], [-44, 19, 1], [-36, 20, 0.5], [-10, 22, 0], [40, 24, 0],
                [66, 22, -0.5], [84, 18, -1], [98, 11, -2], [106, 4, -3]]

    def fuselage_col(i, k):
        if i == 2:
            return "amber"
        if (i == 7 and 0 <= k <= 2) or (i == 8 and 0 <= k <= 3):
            return "glass"
        return "olive"

    loft(faces, fuselage, 0, 0, fuselage_col)
    for sg in (1, -1):
        span = [18, 55, 92, 128]
        lead = lambda v: 34 + (12 - 34) * (v - 18) / 110
        trail = lambda v: -16 + (-4 + 16) * (v - 18) / 110
        for j in range(3):
            a, b = span[j], span[j + 1]
            poly = [[lead(a), sg * a], [lead(b), sg * b], [trail(b), sg * b], [trail(a), sg * a]]
            slab(faces, poly, -3, 1, "olive", [True, j == 2, True, False])
        slab(faces, [[-74, sg * 8], [-88, sg * 52], [-100, sg * 52], [-98, sg * 8]], 4, 7, "olive", [True, True, True, False])
        for v0, w0 in ((42, -4), (84, -3.5)):
            loft(faces, [[-8, 6], [6, 8.5], [40, 8.5], [48, 6]], sg * v0, w0, lambda i, k: "steel")
        ring, core = [], []
        for i in range(12):
            a = i / 12 * math.pi * 2
            ring.append([8 + math.cos(a) * 11, sg * 96 + math.sin(a) * 11, 1.3])
            core.append([8 + math.cos(a) * 6.5, sg * 96 + math.sin(a) * 6.5, 1.6])
        add_face(faces, ring, [8, sg * 96, 0], "ring", bias=0.6)
        add_face(faces, core, [8, sg * 96, 0], "amber", bias=1.2)
    slab_v(faces, [[-76, 8], [-104, 8], [-106.4, 31], [-88.1, 31]], -1.6, 1.6, "olive")
    slab_v(faces, [[-88.1, 31], [-106.4, 31], [-108, 46], [-96, 46]], -1.6, 1.6, "amber")
    return faces


def propellers(phi):
    faces = []
    for sg in (1, -1):
        for v0, w0 in ((42, -4), (84, -3.5)):
            disc = []
            for i in range(16):
                a = i / 16 * math.pi * 2
                disc.append([50, sg * v0 + math.cos(a) * 20, w0 + math.sin(a) * 20])
            add_face(faces, disc, [49, sg * v0, w0], "disc", line=True, bias=0.5, always=True)
            for off in (0, 180):
                a = math.radians(phi + off)
                ca, sa = math.cos(a), math.sin(a)
                wv, ww = -sa * 1.8, ca * 1.8
                c = (sg * v0, w0)
                tip = (sg * v0 + ca * 19, w0 + sa * 19)
                add_face(faces, [[51, c[0] + wv, c[1] + ww], [51, tip[0] + wv, tip[1] + ww],
                                 [51, tip[0] - wv, tip[1] - ww], [51, c[0] - wv, c[1] - ww]],
                         [49, c[0], c[1]], "blade", bias=1.0, always=True)
            hub = []
            for i in range(8):
                a = i / 8 * math.pi * 2
                hub.append([52, sg * v0 + math.cos(a) * 4, w0 + math.sin(a) * 4])
            add_face(faces, hub, [51, sg * v0, w0], "amber", line=True, bias=1.5, always=True)
    return faces


MESH = plane_mesh()
LIGHT = [-0.55, 0.65, 0.52]
_l = math.sqrt(sum(v * v for v in LIGHT))
LIGHT = [v / _l for v in LIGHT]


def draw_plane(heading_deg, phi, cell, scale):
    """One frame: the plane flying toward heading_deg on the ground (0 = E, 90 = N away, -90 = S toward the
    camera), its middle on the middle of the cell."""
    se, ce = math.sin(ELEVATION), math.cos(ELEVATION)
    h = math.radians(heading_deg)
    ch, sh = math.cos(h), math.sin(h)

    def project(p):
        gx = p[0] * ch - p[1] * sh
        gy = p[0] * sh + p[1] * ch
        z = p[2]
        return [gx, gy * se + z * ce, -gy * ce + z * se]

    visible = []
    for f in MESH + propellers(phi):
        n = project(f["n"])
        if not f["always"] and n[2] < 0.02:
            continue
        t = n[0] * LIGHT[0] + n[1] * LIGHT[1] + n[2] * LIGHT[2]
        if n[2] < 0:
            t = -t
        pts = [project(q) for q in f["p"]]
        depth = sum(q[2] for q in pts) / len(pts) + f["bias"]
        tone = 0 if t > 0.5 else 1 if t > 0.12 else 2
        visible.append((depth, pts, f, tone))
    visible.sort(key=lambda item: item[0])

    size = cell * SS
    k = scale * SS
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)

    def screen(pts):
        return [(q[0] * k + size / 2, -q[1] * k + size / 2) for q in pts]

    # Outer outline: every solid face drawn fat in the outline colour under the colours (art bible: ~2.5 px).
    out_w = int(2.5 * SS * 2)
    for _, pts, f, _ in visible:
        if f["col"] in ("disc", "blade"):
            continue
        xy = screen(pts)
        draw.polygon(xy, fill=OUTLINE)
        draw.line(xy + [xy[0]], fill=OUTLINE, width=out_w, joint="curve")

    overlay = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    odraw = ImageDraw.Draw(overlay)
    for _, pts, f, tone in visible:
        xy = screen(pts)
        if f["col"] == "disc":
            # The spinning disc is see-through: composite it after the solid parts.
            odraw.polygon(xy, fill=(244, 246, 248, 120))
            odraw.line(xy + [xy[0]], fill=(0x2C, 0x22, 0x40, 140), width=int(1 * SS))
            continue
        colour = rgba(PAL[f["col"]][tone])
        draw.polygon(xy, fill=colour)
        if f["line"]:
            draw.line(xy + [xy[0]], fill=OUTLINE, width=int(1.5 * SS * 0.8), joint="curve")
        else:
            draw.line(xy + [xy[0]], fill=colour, width=int(0.8 * SS))
    img = Image.alpha_composite(img, overlay)
    # Blades and hubs go over the discs.
    bdraw = ImageDraw.Draw(img)
    for _, pts, f, tone in visible:
        if f["col"] == "blade" or (f["always"] and f["col"] == "amber"):
            xy = screen(pts)
            bdraw.polygon(xy, fill=rgba(PAL[f["col"]][tone]), outline=OUTLINE)
    return img.resize((cell, cell), Image.LANCZOS)


EAST = [("S", -90), ("SSE", -67.5), ("SE", -45), ("ESE", -22.5), ("E", 0), ("ENE", 22.5), ("NE", 45), ("NNE", 67.5), ("N", 90)]
WEST = [("SSW", -112.5), ("SW", -135), ("WSW", -157.5), ("W", 180), ("WNW", 157.5), ("NW", 135), ("NNW", 112.5)]


def plane_sheet(rows, path, cell=224, frames=4):
    # Sail of the wings ~200 px of the 224 cell (spec), the same scale in every row.
    scale = 200 / 270
    sheet = Image.new("RGBA", (cell * frames, cell * len(rows)), (0, 0, 0, 0))
    for r, (_, heading) in enumerate(rows):
        for f in range(frames):
            sheet.alpha_composite(draw_plane(heading, f * 45 + 10, cell, scale), (f * cell, r * cell))
    sheet.save(path)
    print("wrote", path, sheet.size)


# ---------------------------------------------------------------- bomb

def bomb_sheet(path):
    cw, chh, frames = 32, 64, 4
    sheet = Image.new("RGBA", (cw * frames, chh), (0, 0, 0, 0))
    for f in range(frames):
        big = Image.new("RGBA", (cw * SS, chh * SS), (0, 0, 0, 0))
        d = ImageDraw.Draw(big)
        s = SS
        cx = 16 * s
        # Body: an octagon-ish capsule, nose down; fins at the top.
        body = [(cx - 6 * s, 14 * s), (cx + 6 * s, 14 * s), (cx + 8 * s, 20 * s), (cx + 8 * s, 44 * s),
                (cx + 4 * s, 54 * s), (cx, 57 * s), (cx - 4 * s, 54 * s), (cx - 8 * s, 44 * s), (cx - 8 * s, 20 * s)]
        fins = [[(cx - 10 * s, 6 * s), (cx - 3 * s, 6 * s), (cx - 3 * s, 16 * s), (cx - 10 * s, 12 * s)],
                [(cx + 3 * s, 6 * s), (cx + 10 * s, 6 * s), (cx + 10 * s, 12 * s), (cx + 3 * s, 16 * s)],
                [(cx - 2 * s, 4 * s), (cx + 2 * s, 4 * s), (cx + 2 * s, 16 * s), (cx - 2 * s, 16 * s)]]
        for fin in fins:
            d.polygon(fin, fill=rgba(PAL["steel"][1]), outline=OUTLINE, width=int(1.5 * s))
        d.polygon(body, fill=rgba(PAL["steel"][1]), outline=OUTLINE, width=int(2.5 * s))
        d.polygon([(cx - 8 * s, 20 * s), (cx - 2 * s, 18 * s), (cx - 2 * s, 50 * s), (cx - 6 * s, 46 * s)], fill=rgba(PAL["steel"][0]))
        d.polygon([(cx + 4 * s, 20 * s), (cx + 8 * s, 22 * s), (cx + 8 * s, 44 * s), (cx + 4 * s, 50 * s)], fill=rgba(PAL["steel"][2]))
        d.rectangle([cx - 8 * s, 40 * s, cx + 8 * s, 44 * s], fill=rgba(PAL["amber"][1]))
        d.line(body + [body[0]], fill=OUTLINE, width=int(2.5 * s), joint="curve")
        frame = big.rotate((-6, 0, 6, 0)[f], resample=Image.BICUBIC, center=(cx, 30 * s))
        sheet.alpha_composite(frame.resize((cw, chh), Image.LANCZOS), (f * cw, 0))
    sheet.save(path)
    print("wrote", path, sheet.size)


# ---------------------------------------------------------------- blast

def blast_sheet(path, cell=192, frames=8):
    sheet = Image.new("RGBA", (cell * frames, cell), (0, 0, 0, 0))
    squash = math.sin(ELEVATION)  # the ground ellipse of the 3/4 camera, ~1.6 : 1
    ring_r = [20, 44, 62, 77, 84, 88, 90, 91]  # frame 3 = the damage radius (77 px = 0.6 units at PPU 128)
    for f in range(frames):
        s = SS
        size = cell * s
        img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
        d = ImageDraw.Draw(img)
        cx, gy = size / 2, size * 0.58  # ground point a little below the middle: the fire rises above it
        fade = max(0.0, 1 - max(0, f - 3) / 5)
        # Ground shockwave ring (hard edged, no outline).
        r = ring_r[f] * s
        if f >= 1:
            a = int(230 * fade)
            d.ellipse([cx - r, gy - r * squash, cx + r, gy + r * squash], outline=(255, 210, 122, a), width=int((6 - min(f, 5)) * s + s))
        # Smoke: warm grey puffs from frame 3, rising and fading.
        if f >= 3:
            for i in range(7):
                ang = i / 7 * math.pi * 2 + 0.4
                dist = (30 + (f - 3) * 9) * s
                pr = (16 + (f - 3) * 3) * s
                px = cx + math.cos(ang) * dist
                py = gy + math.sin(ang) * dist * squash - (f - 3) * 6 * s
                alpha = int(170 * max(0.0, 1 - (f - 3) / 5))
                d.ellipse([px - pr, py - pr, px + pr, py + pr], fill=(110, 100, 104, alpha))
        # Fireball frames 1-4, three tones lit from the top left, hard edges.
        if 1 <= f <= 4:
            fr = (28, 46, 54, 40)[f - 1] * s
            fy = gy - (8 + f * 6) * s
            d.ellipse([cx - fr, fy - fr, cx + fr, fy + fr], fill=rgba(PAL["amber"][2], 255))
            d.ellipse([cx - fr * 0.9, fy - fr * 0.92, cx + fr * 0.75, fy + fr * 0.7], fill=rgba(PAL["amber"][1], 255))
            d.ellipse([cx - fr * 0.7, fy - fr * 0.8, cx + fr * 0.2, fy + fr * 0.1], fill=rgba(PAL["amber"][0], 255))
        # Flash frame 0 and its two hard halo rings.
        if f == 0:
            for rr, a in ((42, 90), (30, 150)):
                d.ellipse([cx - rr * s, gy - 10 * s - rr * s, cx + rr * s, gy - 10 * s + rr * s], fill=(255, 227, 168, a))
            d.ellipse([cx - 20 * s, gy - 30 * s, cx + 20 * s, gy + 10 * s], fill=(255, 227, 168, 255))
        # Debris: rock and ice chunks with the outline, flying out frames 2-6.
        if 2 <= f <= 6:
            for i in range(6):
                ang = i / 6 * math.pi * 2 + 0.2
                dist = (24 + (f - 2) * 14) * s
                px = cx + math.cos(ang) * dist
                py = gy + math.sin(ang) * dist * squash - (18 * math.sin((f - 2) / 4 * math.pi)) * s
                cr = 4 * s
                colour = rgba("#c3d0da") if i % 2 else rgba("#8d8a82")
                d.polygon([(px - cr, py), (px, py - cr), (px + cr, py), (px, py + cr)], fill=colour, outline=OUTLINE, width=int(1.5 * s))
        sheet.alpha_composite(img.resize((cell, cell), Image.LANCZOS), (f * cell, 0))
    sheet.save(path)
    print("wrote", path, sheet.size)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    plane_sheet(EAST, os.path.join(OUT, "air_ca_voi_fly_e.png"))
    plane_sheet(WEST, os.path.join(OUT, "air_ca_voi_fly_w.png"))
    bomb_sheet(os.path.join(OUT, "vfx_airstrike_bomb_heavy_fall.png"))
    blast_sheet(os.path.join(OUT, "vfx_airstrike_blast.png"))
