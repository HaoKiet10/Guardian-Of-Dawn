"""Draws the pictures of the drone and supply drop buttons on the HUD in the style of the squad portraits
(gen_squad_portraits.py): a figure on a clear ground, and the backdrop that stays still behind it while it moves.

    python -B Tools/ArtGen/gen_ability_icons.py <Assets/Art/Abilities/Resources> [size]
"""
import math, os, sys
from gen_squad_portraits import INK, defs, line, p, rays, shoot


def bolt(points, c, w):
    d = "M" + " L".join(f"{x},{y}" for x, y in points)
    return line(d, c, w * 2.6, 'filter="url(#glow)" opacity=".9"') + line(d, INK, w + 9) + line(d, c, w) + line(d, "#ffffff", w * .4)


def rotor(x, y, rx, ry, hub):
    s = f'<ellipse cx="{x}" cy="{y}" rx="{rx}" ry="{ry}" fill="#dff4ff" opacity=".34"/><ellipse cx="{x}" cy="{y}" rx="{rx}" ry="{ry}" fill="none" stroke="{INK}" stroke-width="9"/>'
    s += f'<ellipse cx="{x}" cy="{y}" rx="{rx - 7}" ry="{ry - 6}" fill="none" stroke="#e9fbff" stroke-width="5" opacity=".9"/>'
    s += p(f"M{x},{y - 5} L{x - rx + 12},{y - 13} L{x - rx + 10},{y + 3} L{x},{y + 6} L{x + rx - 12},{y + 13} L{x + rx - 10},{y - 3}Z", "#ffffff", INK, 5, 'opacity=".95"')
    return s + p(f"M{x - 17},{y - 14} L{x + 17},{y - 14} L{x + 21},{y + hub} L{x - 21},{y + hub}Z", "url(#orange)", INK, 8) + f'<ellipse cx="{x}" cy="{y - 13}" rx="17" ry="8" fill="#ffd08a" stroke="{INK}" stroke-width="6"/>'


def drone():
    d = defs("#8fe9ff", "#1f62b8", "#0b1033", "#ff4a3a")
    bg = '<rect width="512" height="512" fill="url(#bg)"/>' + rays(256, 230, 120, 520, 16, "#c9f6ff", .22, .1)
    bg += '<circle cx="256" cy="230" r="186" fill="none" stroke="#c9f6ff" stroke-width="7" opacity=".45" stroke-dasharray="74 43"/>'
    f = ""
    # far arms and rotors
    f += line("M210,214 L128,150 M302,214 L384,150", INK, 44) + line("M210,214 L128,150", "#c3d0e4", 23) + line("M302,214 L384,150", "#5b6787", 23)
    f += rotor(122, 128, 92, 27, 30) + rotor(390, 128, 92, 27, 30)
    # the claws, with the current jumping between them
    for m in (1, -1):
        x = lambda v: 256 + m * v
        f += p(f"M{x(48)},318 L{x(96)},338 L{x(112)},408 L{x(58)},470 L{x(44)},456 L{x(74)},404 L{x(62)},366 L{x(30)},350Z", "url(#steel)" if m < 0 else "url(#dark)", INK, 12)
        f += p(f"M{x(58)},470 L{x(44)},456 L{x(62)},424 L{x(82)},440Z", "#ffc93a", INK, 8)
    f += bolt([(206, 446), (232, 426), (240, 452), (268, 422), (280, 452), (306, 444)], "#6fe9ff", 11)
    # near arms and rotors
    f += line("M196,270 L92,284 M316,270 L420,284", INK, 50) + line("M196,270 L92,284", "#c3d0e4", 28) + line("M316,270 L420,284", "#6d7d9c", 28)
    f += rotor(82, 254, 78, 24, 36) + rotor(430, 254, 78, 24, 36)
    # body
    f += p("M184,196 L224,162 L288,162 L328,196 L346,266 L312,334 L256,356 L200,334 L166,266Z", "url(#steel)", INK, 14)
    f += p("M194,202 L228,174 L256,174 L256,218 L190,250Z", "#f2f7ff", extra='opacity=".85"') + p("M322,204 L338,264 L308,326 L256,346 L256,320 L304,284Z", "#262c4a", extra='opacity=".7"')
    f += p("M222,150 L290,150 L300,186 L212,186Z", "url(#orange)", INK, 11) + line("M232,161 L268,161", "#ffd9a8", 7)
    # the eye
    f += '<circle cx="256" cy="264" r="64" fill="#ff4a3a" filter="url(#glow)" opacity=".75"/>'
    f += f'<circle cx="256" cy="264" r="58" fill="#20253f" stroke="{INK}" stroke-width="11"/><circle cx="256" cy="264" r="45" fill="none" stroke="#8b98b8" stroke-width="7"/><circle cx="256" cy="264" r="33" fill="#ff4a3a"/><circle cx="256" cy="264" r="17" fill="#ffd2a0"/>'
    f += '<circle cx="241" cy="248" r="10" fill="#fff"/>'
    f += p("M182,212 L256,236 L330,212 L326,238 L256,264 L186,238Z", "#38416a", INK, 9) + line("M194,221 L254,241", "#b9c6de", 6)
    f += "".join(f'<circle cx="{x}" cy="312" r="7" fill="#7dff8a" stroke="{INK}" stroke-width="4"/>' for x in (206, 306))
    return d, bg, f


def supply():
    d = defs("#f2ffb0", "#3aa35a", "#08271f", "#7dff5a")
    bg = '<rect width="512" height="512" fill="url(#bg)"/>' + rays(256, 200, 110, 520, 18, "#f6ffcf", .26, .08)
    for x, y, r in ((40, 440, 62), (120, 480, 56), (470, 430, 66), (390, 486, 54)):
        bg += f'<circle cx="{x}" cy="{y}" r="{r}" fill="#dff7d2" opacity=".28"/>'
    f = ""
    # cords
    for x0, x1 in ((66, 196), (160, 222), (256, 256), (352, 290), (446, 316)):
        f += line(f"M{x0},222 L{x1},338", INK, 13) + line(f"M{x0},222 L{x1},338", "#fff3c9", 5)
    # canopy: five gores, scalloped at the hem
    hem = [40, 108, 206, 306, 404, 472]
    ys = [212, 226, 234, 234, 226, 212]
    outer = "M40,212 C44,92 138,22 256,22 C374,22 468,92 472,212 "
    scallop = " ".join(f"Q{(hem[i] + hem[i - 1]) / 2},{ys[i] - 30} {hem[i - 1]},{ys[i - 1]}" for i in range(5, 0, -1))
    f += p(outer + scallop + "Z", "#2fae4e", INK, 15)
    tops = [256] * 6
    bend = [44, 116, 212, 300, 396, 468]
    for i, c in enumerate(("#2fae4e", "#fff6dc", "#3fcb5e", "#f3e4bd", "#1f8440")):
        f += p(f"M256,30 C{bend[i]+ (40 if i == 0 else 0)},{40 if i == 0 else 62} {bend[i]},{118} {hem[i]},{ys[i]} Q{(hem[i] + hem[i + 1]) / 2},{ys[i + 1] - 30 if i > 2 else ys[i] - 30} {hem[i + 1]},{ys[i + 1]} C{bend[i + 1]},{118} {bend[i + 1] - (40 if i == 4 else 0)},{40 if i == 4 else 62} 256,30Z", c, INK, 7)
    f += p("M150,62 C98,92 70,138 62,186 C84,126 122,92 178,66Z", "#c6ffb0", extra='opacity=".85"') + f'<ellipse cx="256" cy="27" rx="25" ry="12" fill="url(#gold)" stroke="{INK}" stroke-width="8"/>'
    # crate
    f += '<ellipse cx="256" cy="410" rx="130" ry="82" fill="#7dff5a" filter="url(#glow)" opacity=".5"/>'
    f += p("M156,350 L190,322 L354,322 L356,350Z", "#ffd58f", INK, 12) + p("M150,348 L330,348 L330,486 L150,486Z", "#d98a3c", INK, 14) + p("M330,348 L366,322 L366,456 L330,486Z", "#8a4a22", INK, 12)
    f += line("M164,394 L316,394 M164,440 L316,440", "#9c5a28", 7) + p("M158,356 L322,356 L322,372 L158,372Z", "#ffc27a", extra='opacity=".8"')
    for x in (150, 304):
        f += p(f"M{x},348 L{x + 26},348 L{x + 26},486 L{x},486Z", "url(#steel)", INK, 8) + "".join(f'<circle cx="{x + 13}" cy="{y}" r="5" fill="{INK}"/>' for y in (366, 418, 468))
    arrow = "M240,364 L286,412 L260,412 L260,468 L220,468 L220,412 L194,412Z"
    return d, bg, f + p(arrow, "#7dff5a", extra='filter="url(#glow)"') + p(arrow, "#b8ff8a", INK, 10) + p("M240,376 L240,460 L228,460 L228,404 L212,404Z", "#ffffff", extra='opacity=".7"')


if __name__ == "__main__":
    from PIL import Image
    out, size = os.path.abspath(sys.argv[1]), int(sys.argv[2]) if len(sys.argv) > 2 else 256
    for folder, name, draw in (("DroneStrike", "drone", drone), ("SupplyDrop", "supply", supply)):
        d, bg, fig = draw()
        os.makedirs(os.path.join(out, folder), exist_ok=True)
        for kind, body in (("icon", fig), ("icon_back", bg)):
            path = os.path.join(out, folder, f"{name}_{kind}.png")
            s = size * 2
            shoot(f'<style>html,body{{margin:0;background:transparent}}</style><svg width="{s}" height="{s}" viewBox="0 0 512 512">{d}{body}</svg>', max(600, s), max(600, s), path)
            Image.open(path).convert("RGBA").crop((0, 0, s, s)).resize((size, size), Image.LANCZOS).save(path, optimize=True)
