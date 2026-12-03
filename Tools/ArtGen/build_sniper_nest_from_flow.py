#!/usr/bin/env python3
"""Sniper Nest tower sprites from the Google Flow art (2026-12-02).

Inputs, in Assets/Art/_ArtDirection/tower_raw/:
  sniper_nest_towers_empty.png  the three tiers side by side, no soldiers (Flow edit of the concept)
  sniper_gunner_aim_raw.png     one gunner standing and aiming, S SE E NE N (orange helmet stripe)
  sniper_nest_concept.png       the approved look (towers with the gunners on), reference only

Writes into Assets/Art/Towers/SniperNest/ the files LevelArtBuilder reads:
  tower_sniper_nest_t{0,1,2}_base_idle.png       2 frames, 128 px cells, pivot (0.5, 0.125)
  tower_sniper_nest_t0_base_build.png            6 frames: the tower rises from the ground
  tower_sniper_nest_t{1,2}_base_upgrade.png      6 frames: flash from the old tier to the new one
  tower_sniper_nest_t{0,1,2}_base_destroy.png    6 frames: flash, shake, sink, rubble
  tower_sniper_nest_t{0,1,2}_head_idle.png       5 rows (S SE E NE N) x 2 frames: breathing
  tower_sniper_nest_t{0,1,2}_head_fire.png       5 rows x 5 frames: muzzle flash and recoil
  vfx_piercing_bolt.png, vfx_cannon_blast.png    the shot (PierceVisual reads these names)
  Preview~/_preview_tower.png                    the three tiers with their gunners, for a quick look

Tier 2 has two gunners, blue and red helmet stripes (recoloured from the orange one).
The head cell's centre sits HEAD_OFFSET px above the base pivot (TowerCatalog headOffset); the
gunner is drawn in it so his feet stand on that tier's deck.

Usage (repo root):  python Tools/ArtGen/build_sniper_nest_from_flow.py [--preview <dir>] [--dry]
"""
import argparse
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

import build_squads_from_poses as sq
import build_sniper_gunner_from_poses as sg
from figure_split import split_touching

ROOT = sq.ROOT
RAW = os.path.join(ROOT, "Assets", "Art", "_ArtDirection", "tower_raw")
ART = os.path.join(ROOT, "Assets", "Art", "Towers", "SniperNest")
PREFIX = "tower_sniper_nest"

CELL = 128
SS = 3                       # compose at 3x, then downsample
PIVOT = (64, 112)            # base pivot in the cell, from the top-left (0.5, 0.125): TowerSpriteImporter TallBasePivot
TOP_MARGIN = 3
FOOT_DEPTH = 0.10            # ground point sits this share of the tower width above its lowest pixel
GUNNER_HEIGHT = 40           # px, standing figure helmet to boots (concept proportion x1.6, to read on the map)
GUNNER_HEIGHT_PAIR = 36      # px, each of the two tier-2 gunners
HIDDEN_LEGS = 0.22           # share of the gunner below the parapet line, not drawn
EYE = 0.30                   # rifle line, share of the gunner height from the top: put on the head cell centre
HEAD_OFFSET_TIER = 1         # the catalog headOffset takes its x from this tier's deck
SQUASH = 0.72
ROWS = ["S", "SE", "E", "NE", "N"]

# Flow watermark (sparkle) and the "AI" badge, in raw px: x, y, radius
WATERMARKS = [(1245, 638, 36), (1320, 718, 34)]
# where E's barrel meets NE's cloak in the gunner raw: a pixel left of the cut stays with E
GUNNER_CUT = [lambda y: 897 if y < 300 else (895 - (y - 300) * 35 / 130 if y < 430 else 820)]
# deck standing point of each tower, as a share of its crop (x from left, y from top)
DECKS = [(0.56, 0.36), (0.50, 0.42), (0.50, 0.36)]
STRIPE_HUES = {"blue": 215.0, "red": 2.0}


# ------------------------------------------------------------------ input
def keyed(name):
    rgb = np.asarray(Image.open(os.path.join(RAW, name)).convert("RGB")).copy()
    k = sq.magenta_key(rgb)
    H, W = k.shape[:2]
    yy, xx = np.mgrid[0:H, 0:W]
    for x, y, r in WATERMARKS:
        k[..., 3][(xx - x) ** 2 + (yy - y) ** 2 < r * r] = 0
    return k


def to_pil(im):
    return sq.to_pil(im)


def resize(pil, scale):
    w, h = pil.size
    return sq.premult_resize(pil, (max(1, round(w * scale)), max(1, round(h * scale))))


def down(canvas):
    return sq.premult_resize(canvas, (canvas.size[0] // SS, canvas.size[1] // SS))


# ------------------------------------------------------------------ base
class Tower:
    def __init__(self, crop, scale, deck):
        self.pil = resize(to_pil(crop), scale * SS)          # at SS
        w, h = self.pil.size
        self.ground = (w / 2, h - FOOT_DEPTH * w)            # ground point inside the image
        self.deck = (deck[0] * w, deck[1] * h)
        # deck in cell px (1x), from the top-left
        self.deck_cell = (PIVOT[0] + (self.deck[0] - self.ground[0]) / SS,
                          PIVOT[1] + (self.deck[1] - self.ground[1]) / SS)

    def place(self, dx=0.0, dy=0.0):
        """Top-left paste position at SS for the tower with its ground point on the pivot."""
        return (round(PIVOT[0] * SS - self.ground[0] + dx * SS), round(PIVOT[1] * SS - self.ground[1] + dy * SS))


def tower_scale(crops):
    """One scale for all tiers, the largest that keeps every tier inside the cell."""
    best = 10.0
    for c in crops:
        h, w = c.shape[:2]
        best = min(best, (PIVOT[1] - TOP_MARGIN) / (h - FOOT_DEPTH * w), (CELL - 6) / w)
    return best


def base_frame(tower, dx=0.0, dy=0.0, tint=None, clip_from=None, alpha=1.0, squash=None):
    W = CELL * SS
    canvas = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    pil = tower.pil
    if squash is not None:  # rubble: flattened onto the ground, darker
        w, h = pil.size
        pil = pil.resize((w, max(1, round(h * squash))), Image.LANCZOS)
        g = (w / 2, pil.size[1] - FOOT_DEPTH * w * squash)
        pos = (round(PIVOT[0] * SS - g[0] + dx * SS), round(PIVOT[1] * SS - g[1] + dy * SS))
    else:
        pos = tower.place(dx, dy)
    layer = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    layer.paste(pil, pos, pil)
    a = np.asarray(layer).astype(np.float32)
    if tint is not None:  # (r, g, b, amount)
        r, g, b, t = tint
        a[..., :3] = a[..., :3] * (1 - t) + np.array([r, g, b]) * t
    if clip_from is not None:  # keep only rows below this y (cell px): the part already built
        a[: round(clip_from * SS), :, 3] = 0
    a[..., 3] *= alpha
    canvas.alpha_composite(Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), "RGBA"))
    return canvas


def dust(canvas, y, spread, count, seed, alpha=150):
    rng = np.random.default_rng(seed)
    d = ImageDraw.Draw(canvas)
    for _ in range(count):
        x = PIVOT[0] * SS + rng.uniform(-spread, spread) * SS
        yy = y * SS + rng.uniform(-3, 2) * SS
        r = rng.uniform(2.0, 4.5) * SS
        d.ellipse([x - r, yy - r * 0.7, x + r, yy + r * 0.7], fill=(222, 206, 176, alpha))
    return canvas


def strip(frames):
    out = Image.new("RGBA", (CELL * len(frames), CELL), (0, 0, 0, 0))
    for i, f in enumerate(frames):
        out.alpha_composite(f if f.size[0] == CELL else down(f), (i * CELL, 0))
    return out


# ---------------------------------------------------------------- gunner
def facing(row):
    a = math.radians((row - 2) * 45)
    v = np.array([math.cos(a), -math.sin(a) * SQUASH])  # screen: y down
    return v / np.linalg.norm(v)


def gunner_cell(fig, height, anchor, shift=(0.0, 0.0)):
    """One figure in a 128 px cell at SS. anchor: cell px of the rifle line centre (x, y)."""
    h, w = fig.shape[:2]
    s = height / h
    keep = fig.copy()
    cut = int(h * (1 - HIDDEN_LEGS))
    keep[cut:, :, 3] = 0
    # soft fade over the last few px so the parapet line is not a hard cut
    fade = max(1, int(h * 0.04))
    keep[cut - fade:cut, :, 3] *= np.linspace(1, 0, fade)[:, None]
    pil = resize(to_pil(keep), s * SS)
    W = CELL * SS
    layer = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    x = (anchor[0] + shift[0]) * SS - pil.size[0] / 2
    y = (anchor[1] + shift[1]) * SS - EYE * height * SS
    layer.paste(pil, (round(x), round(y)), pil)
    return layer


def muzzle_tip(cell_pil, row):
    """Same rule as LevelArtBuilder.HeadMuzzles: farthest opaque pixel along the facing, near the line
    through the cell centre. Cell px (1x), y down."""
    a = np.asarray(cell_pil)[..., 3] > 127
    ys, xs = np.nonzero(a)
    if len(xs) == 0:
        return (64.0, 64.0)
    f = facing(row)
    across = np.array([-f[1], f[0]])
    off = np.stack([xs + 0.5 - 64, ys + 0.5 - 64], 1)
    band = np.abs(off @ across) <= 9
    if not band.any():
        band = np.ones_like(band)
    along = off[band] @ f
    best = along.max()
    tip = off[band][along >= best - 3].mean(0)
    return (64 + tip[0], 64 + tip[1])


def flash(size, strength):
    """Muzzle flash at SS, pointing right; rotated by the caller."""
    S = size * SS
    im = Image.new("RGBA", (S * 2, S * 2), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    c = S
    L = S * 0.95 * strength
    d.polygon([(c, c - S * 0.22), (c + L, c), (c, c + S * 0.22)], fill=(255, 214, 110, 230))
    d.polygon([(c + S * 0.1, c - S * 0.5), (c + S * 0.45, c), (c + S * 0.1, c + S * 0.5)], fill=(255, 190, 80, 170))
    r = S * 0.30 * strength
    d.ellipse([c - r, c - r, c + r, c + r], fill=(255, 250, 225, 255))
    return im.filter(ImageFilter.GaussianBlur(SS * 0.4))


def add_flash(layer, tip, row, strength):
    f = facing(row)
    angle = math.degrees(math.atan2(-f[1], f[0]))
    im = flash(7, strength).rotate(angle, resample=Image.BICUBIC, expand=False)
    layer.alpha_composite(im, (round(tip[0] * SS - im.size[0] / 2), round(tip[1] * SS - im.size[1] / 2)))
    return layer


def head_sheets(figs, tier, towers, rifle_ref):
    """Idle (2 frames) and fire (5 frames) sheets for one tier, rows S..N. rifle_ref: base-cell px of
    the head cell centre (the reference tier's rifle line); the gunner is shifted onto this tier's deck."""
    deck = towers[tier].deck_cell
    pair = tier == 2
    height_here = GUNNER_HEIGHT_PAIR if pair else GUNNER_HEIGHT
    shift_x = deck[0] - rifle_ref[0]
    shift_y = deck[1] - (1 - EYE) * height_here - rifle_ref[1]
    print(f"  t{tier} gunner shift {shift_x:.1f},{shift_y:.1f} px")
    idle_rows, fire_rows = [], []
    for row in range(5):
        f = facing(row)
        across = np.array([-f[1], f[0]])
        if pair:
            # two gunners side by side across the facing; the one further up the screen is drawn first
            spots = [(-11.0, "blue"), (11.0, "red")]
            spots.sort(key=lambda s: (s[0] * across)[1])
            # depth on the ground is drawn at SQUASH, and less again so the back one stays on the deck
            members = [(figs[s[1]][row], across * s[0] * np.array([1.0, 0.5])) for s in spots]
            height = GUNNER_HEIGHT_PAIR
        else:
            members = [(figs["orange"][row], np.zeros(2))]
            height = GUNNER_HEIGHT

        def cell(recoil=0.0, bob=0.0, flash_strength=0.0):
            W = CELL * SS
            out = Image.new("RGBA", (W, W), (0, 0, 0, 0))
            tips = []
            for fig, off in members:
                kick = -f * recoil
                layer = gunner_cell(fig, height, (64 + off[0], 64 + off[1]),
                                    (shift_x + kick[0], shift_y + bob + kick[1]))
                if flash_strength > 0 and row == 0:
                    # facing the camera the barrel is foreshortened onto the chest: flash on the gun
                    tips.append((64 + off[0] + shift_x + 3, 64 + off[1] + shift_y + 0.12 * height))
                elif flash_strength > 0:
                    tips.append(muzzle_tip(down(layer), row))
                out.alpha_composite(layer)
            for tip in tips:
                add_flash(out, tip, row, flash_strength)
            return down(out)

        idle_rows.append([cell(), cell(bob=1.0)])
        fire_rows.append([cell(2.2, 0, 1.0), cell(2.0, 0, 0.6), cell(1.4), cell(0.8), cell(0.3)])
    return grid(idle_rows), grid(fire_rows)


def grid(rows):
    out = Image.new("RGBA", (CELL * len(rows[0]), CELL * len(rows)), (0, 0, 0, 0))
    for r, cells in enumerate(rows):
        for c, im in enumerate(cells):
            out.alpha_composite(im, (c * CELL, r * CELL))
    return out


# -------------------------------------------------------------- effects
def bolt_sheet():
    """2 frames of 64x32: a thin hot streak pointing right."""
    out = Image.new("RGBA", (128, 32), (0, 0, 0, 0))
    for i, (length, glow) in enumerate([(54, 1.0), (60, 0.75)]):
        S = 4
        im = Image.new("RGBA", (64 * S, 32 * S), (0, 0, 0, 0))
        d = ImageDraw.Draw(im)
        x1 = (32 + length / 2) * S
        x0 = (32 - length / 2) * S
        cy = 16 * S
        d.polygon([(x0, cy), (x1 - 6 * S, cy - 3.2 * S), (x1, cy), (x1 - 6 * S, cy + 3.2 * S)],
                  fill=(255, 210, 120, int(150 * glow)))
        d.polygon([(x0 + 10 * S, cy), (x1 - 4 * S, cy - 1.4 * S), (x1, cy), (x1 - 4 * S, cy + 1.4 * S)],
                  fill=(255, 252, 235, 255))
        im = im.filter(ImageFilter.GaussianBlur(S * 0.5)).resize((64, 32), Image.LANCZOS)
        out.alpha_composite(im, (i * 64, 0))
    return out


def blast_sheet():
    """3 frames of 48x48: frame 0 the muzzle flash, then the hit spark."""
    out = Image.new("RGBA", (144, 48), (0, 0, 0, 0))
    S = 4
    out.alpha_composite(down_to(flash(14, 1.0), 48), (0, 0))
    for i, (r, a) in enumerate([(15, 255), (21, 150)]):
        im = Image.new("RGBA", (48 * S, 48 * S), (0, 0, 0, 0))
        d = ImageDraw.Draw(im)
        c = 24 * S
        for k in range(8):
            ang = math.radians(k * 45 + 22.5 * i)
            x, y = c + math.cos(ang) * r * S, c + math.sin(ang) * r * S
            d.line([(c + math.cos(ang) * r * S * 0.35, c + math.sin(ang) * r * S * 0.35), (x, y)],
                   fill=(255, 226, 150, a), width=int(2.2 * S))
        rr = (7 - 3 * i) * S
        d.ellipse([c - rr, c - rr, c + rr, c + rr], fill=(255, 250, 230, a))
        im = im.filter(ImageFilter.GaussianBlur(S * 0.6)).resize((48, 48), Image.LANCZOS)
        out.alpha_composite(im, (48 * (i + 1), 0))
    return out


def down_to(im, size):
    w, h = im.size
    s = size / max(w, h)
    im = im.resize((max(1, round(w * s)), max(1, round(h * s))), Image.LANCZOS)
    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    out.alpha_composite(im, ((size - im.size[0]) // 2, (size - im.size[1]) // 2))
    return out


# ------------------------------------------------------------------ build
def build(dry=False, preview=None):
    towers_raw = keyed("sniper_nest_towers_empty.png")
    crops = sg.split_n(towers_raw, 3)
    scale = tower_scale(crops)
    towers = [Tower(c, scale, DECKS[i]) for i, c in enumerate(crops)]
    for i, t in enumerate(towers):
        print(f"t{i}: {t.pil.size[0] // SS}x{t.pil.size[1] // SS} px, deck at {t.deck_cell[0]:.1f},{t.deck_cell[1]:.1f}")

    gunner = split_touching(keyed("sniper_gunner_aim_raw.png"), 5, cuts=GUNNER_CUT)
    figs = {"orange": gunner,
            "blue": [sg.recolour_stripe(f, STRIPE_HUES["blue"]) for f in gunner],
            "red": [sg.recolour_stripe(f, STRIPE_HUES["red"]) for f in gunner]}

    # reference deck halfway between the lowest and the highest deck, so no tier's gunner sits more than
    # a few px off the head cell centre (LevelArtBuilder looks for the barrel within 9 px of it)
    decks = [t.deck_cell for t in towers]
    ref = (decks[HEAD_OFFSET_TIER][0], (max(d[1] for d in decks) + min(d[1] for d in decks)) / 2)
    # the head cell centre (its pivot) sits on the reference tier's rifle line: feet on the deck, the
    # rifle EYE of the gunner's height below his helmet top
    rifle_ref = (ref[0], ref[1] - (1 - EYE) * GUNNER_HEIGHT)
    head_offset = ((rifle_ref[0] - PIVOT[0]) / CELL, (PIVOT[1] - rifle_ref[1]) / CELL)
    print(f"TowerCatalog headOffset = new Vector2({head_offset[0]:.3f}f, {head_offset[1]:.3f}f)")

    files = {}
    for t, tower in enumerate(towers):
        idle = base_frame(tower)
        files[f"t{t}_base_idle"] = strip([idle, idle])
        heads = head_sheets(figs, t, towers, rifle_ref)
        files[f"t{t}_head_idle"], files[f"t{t}_head_fire"] = heads

        # destroy: flash, shake, sink into the ground, rubble
        top = PIVOT[1] - tower.pil.size[1] / SS
        frames = [base_frame(tower, tint=(255, 250, 235, 0.55)),
                  base_frame(tower, dx=1.5, tint=(60, 40, 50, 0.15)),
                  dust(base_frame(tower, dx=-1.5, dy=4, tint=(60, 40, 50, 0.25)), PIVOT[1], 24, 10, t),
                  dust(base_frame(tower, dy=14, tint=(60, 40, 50, 0.35)), PIVOT[1], 28, 14, t + 10),
                  dust(base_frame(tower, dy=6, squash=0.45, tint=(60, 40, 50, 0.4)), PIVOT[1], 30, 16, t + 20),
                  base_frame(tower, dy=2, squash=0.28, tint=(50, 36, 44, 0.42))]
        # nothing may hang below the cell: clip the sinking frames at the ground line
        files[f"t{t}_base_destroy"] = strip(frames)

        head_e = Image.new("RGBA", (CELL, CELL), (0, 0, 0, 0))
        head_e.alpha_composite(files[f"t{t}_head_idle"].crop((0, 2 * CELL, CELL, 3 * CELL)))
        with_head = lambda base: with_gunner(base, head_e, head_offset)
        if t == 0:
            build_frames = []
            for i in range(6):
                p = (i + 1) / 6
                line = PIVOT[1] - (PIVOT[1] - top) * p
                f = base_frame(tower, alpha=0.18)
                f.alpha_composite(base_frame(tower, clip_from=line))
                if i < 5:
                    f = dust(f, line + 2, 18, 6, 40 + i, 120)
                build_frames.append(f if i < 5 else with_head(down(f)))
            files["t0_base_build"] = strip(build_frames)
        else:
            old = towers[t - 1]
            ups = [base_frame(old), base_frame(old, tint=(255, 250, 235, 0.45)),
                   dust(base_frame(old, tint=(255, 250, 235, 0.85)), PIVOT[1], 26, 12, 60 + t),
                   dust(base_frame(tower, tint=(255, 250, 235, 0.85)), PIVOT[1], 26, 12, 70 + t),
                   base_frame(tower, tint=(255, 250, 235, 0.4))]
            files[f"t{t}_base_upgrade"] = strip(ups + [with_head(down(base_frame(tower)))])

    files["vfx_piercing_bolt"] = bolt_sheet()
    files["vfx_cannon_blast"] = blast_sheet()

    prev = preview_image(files, head_offset)
    if preview:
        os.makedirs(preview, exist_ok=True)
        for name, im in files.items():
            im.resize((im.size[0] * 2, im.size[1] * 2), Image.NEAREST).save(os.path.join(preview, name + ".png"))
        prev.save(os.path.join(preview, "_preview_tower.png"))
    if not dry:
        for name, im in files.items():
            stem = name if name.startswith("vfx_") else f"{PREFIX}_{name}"
            im.save(os.path.join(ART, stem + ".png"))
        os.makedirs(os.path.join(ART, "Preview~"), exist_ok=True)
        prev.save(os.path.join(ART, "Preview~", "_preview_tower.png"))
        print("written to", ART)
    return head_offset


def with_gunner(base_cell, head_cell, head_offset):
    out = base_cell.copy()
    # head pivot = cell centre, head_offset units above the base pivot
    cx = PIVOT[0] + head_offset[0] * CELL
    cy = PIVOT[1] - head_offset[1] * CELL
    out.alpha_composite(head_cell, (round(cx - 64), round(cy - 64)))
    return out


def preview_image(files, head_offset):
    """The three tiers with the gunner facing E and SE, on a light and a dark ground, at 2x."""
    tiles = []
    for t in range(3):
        base = files[f"t{t}_base_idle"].crop((0, 0, CELL, CELL))
        for row in (2, 1):
            head = files[f"t{t}_head_idle"].crop((0, row * CELL, CELL, (row + 1) * CELL))
            tiles.append(with_gunner(base, head, head_offset))
    out = Image.new("RGBA", (CELL * len(tiles), CELL * 2), (0, 0, 0, 255))
    for i, tile in enumerate(tiles):
        for j, bg in enumerate([(240, 234, 220, 255), (30, 34, 60, 255)]):
            cell = Image.new("RGBA", (CELL, CELL), bg)
            cell.alpha_composite(tile)
            out.alpha_composite(cell, (i * CELL, j * CELL))
    return out.resize((out.size[0] * 2, out.size[1] * 2), Image.NEAREST)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--dry", action="store_true", help="do not write into Assets")
    ap.add_argument("--preview", help="folder for 2x previews of every sheet")
    a = ap.parse_args()
    build(a.dry, a.preview)


if __name__ == "__main__":
    main()
