"""Draws the squad portraits of the HUD (Lính trấn thủ, Thợ săn, Công binh) as vector art and renders them with
headless Edge: poster busts, not the map sprites. Also the flag planted where a squad is sent.

    python -B Tools/ArtGen/gen_squad_portraits.py <out folder> [size]
"""
import math, os, subprocess, sys, tempfile

INK = "#1a1328"
EDGE = r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"


def p(points, fill, stroke=None, w=0, extra=""):
    s = f' stroke="{stroke}" stroke-width="{w}" stroke-linejoin="round"' if stroke else ""
    return f'<path d="{points}" fill="{fill}"{s} {extra}/>'


def line(d, c, w, extra=""):
    return f'<path d="{d}" fill="none" stroke="{c}" stroke-width="{w}" stroke-linecap="round" stroke-linejoin="round" {extra}/>'


def rays(cx, cy, r0, r1, n, c, o, turn=0.0):
    out = ""
    for i in range(n):
        a, h = turn + i * math.tau / n, math.pi / n * .5
        out += p(f"M{cx + r0 * math.cos(a - h)},{cy + r0 * math.sin(a - h)} L{cx + r1 * math.cos(a - h)},{cy + r1 * math.sin(a - h)} "
                 f"L{cx + r1 * math.cos(a + h)},{cy + r1 * math.sin(a + h)} L{cx + r0 * math.cos(a + h)},{cy + r0 * math.sin(a + h)}Z", c, extra=f'opacity="{o}"')
    return out


def gear(cx, cy, r, n, c, o):
    d = ""
    for i in range(n * 4):
        a = i * math.tau / (n * 4)
        q = r if i % 4 in (0, 1) else r * .8
        d += f"{'L' if d else 'M'}{cx + q * math.cos(a):.1f},{cy + q * math.sin(a):.1f} "
    return p(d + "Z", c, extra=f'opacity="{o}"') + f'<circle cx="{cx}" cy="{cy}" r="{r * .38}" fill="#0f2338" opacity="{o}"/>'


def defs(inner, mid, outer, glow):
    return f'''<defs>
<radialGradient id="bg" cx=".5" cy=".4" r=".75"><stop offset="0" stop-color="{inner}"/><stop offset=".45" stop-color="{mid}"/><stop offset="1" stop-color="{outer}"/></radialGradient>
<linearGradient id="steel" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#c3d0e4"/><stop offset=".45" stop-color="#6d7d9c"/><stop offset="1" stop-color="#2c3350"/></linearGradient>
<linearGradient id="dark" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#5b6787"/><stop offset="1" stop-color="#1f2440"/></linearGradient>
<linearGradient id="gold" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#ffe9a0"/><stop offset=".5" stop-color="#f5a92c"/><stop offset="1" stop-color="#a2521a"/></linearGradient>
<linearGradient id="orange" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#ffb066"/><stop offset=".5" stop-color="#f26a24"/><stop offset="1" stop-color="#8e2a1c"/></linearGradient>
<linearGradient id="lens" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#ffffff"/><stop offset=".45" stop-color="{glow}"/><stop offset="1" stop-color="{mid}"/></linearGradient>
<linearGradient id="foot" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="{outer}" stop-opacity="0"/><stop offset="1" stop-color="{outer}" stop-opacity=".85"/></linearGradient>
<filter id="glow" x="-60%" y="-60%" width="220%" height="220%"><feGaussianBlur stdDeviation="14"/></filter>
<filter id="soft" x="-60%" y="-60%" width="220%" height="220%"><feGaussianBlur stdDeviation="5"/></filter>
<clipPath id="frame"><path d="M70,0 L442,0 L512,70 L512,442 L442,512 L70,512 L0,442 L0,70Z"/></clipPath>
</defs>'''


def shoulders(trim):
    left = "M-12,520 L-12,398 L34,338 L120,318 L188,356 L214,520Z"
    right = "M524,520 L524,398 L478,338 L392,318 L324,356 L298,520Z"
    s = p("M150,520 L170,372 L342,372 L362,520Z", "#232846", INK, 12)
    s += p("M186,430 L326,430 L318,520 L194,520Z", "url(#dark)", INK, 8) + line("M206,462 L306,462 M208,488 L304,488", "#8b98b8", 7)
    s += p(left, "url(#steel)", INK, 13) + p(right, "url(#dark)", INK, 13)
    s += p("M4,404 L42,352 L118,334 L176,364 L100,372 L36,410Z", "#e4ecf8", extra='opacity=".75"')
    s += p("M470,352 L508,404 L508,452 L456,384 L398,362 L394,334Z", "#7f8db0", extra='opacity=".8"')
    s += line("M2,452 L52,398 L122,384 L192,410", INK, 26) + line("M2,452 L52,398 L122,384 L192,410", trim, 14)
    s += line("M510,452 L460,398 L390,384 L320,410", INK, 26) + line("M510,452 L460,398 L390,384 L320,410", trim, 14)
    return s


HELM = "M256,66 C172,66 122,122 118,212 L110,300 L146,372 L214,416 L256,428 L298,416 L366,372 L402,300 L394,212 C390,122 340,66 256,66Z"


def warden():
    s = defs("#ffdf8a", "#d9571f", "#2b0f24", "#ffc93a")
    b = '<rect width="512" height="512" fill="url(#bg)"/>' + rays(256, 205, 150, 480, 18, "#ffe9a0", .30, .09)
    b += '<circle cx="256" cy="205" r="172" fill="#ffd56a"/><circle cx="256" cy="205" r="172" fill="none" stroke="#fff3c9" stroke-width="9" opacity=".8"/>'
    b += shoulders("url(#gold)")
    b += p("M160,372 L214,410 L256,424 L298,410 L352,372 L364,424 L300,458 L212,458 L148,424Z", "url(#orange)", INK, 11)
    # ear guards
    b += p("M96,206 L128,190 L130,322 L104,304 L88,256Z", "url(#steel)", INK, 11) + p("M416,206 L384,190 L382,322 L408,304 L424,256Z", "url(#dark)", INK, 11)
    b += p(HELM, "url(#steel)", INK, 14)
    b += p("M214,82 C160,96 134,140 130,206 L188,220 L206,120Z", "#eef4ff", extra='opacity=".8"')
    b += p("M302,84 C354,100 382,146 384,212 L324,226 L306,130Z", "#39426a", extra='opacity=".85"')
    # cheeks and mouth guard
    b += p("M120,290 L200,316 L222,404 L152,364Z", "#93a3c4") + p("M392,290 L312,316 L290,404 L360,364Z", "#2a3154")
    b += p("M198,308 L314,308 L296,402 L256,418 L216,402Z", "#20253f", INK, 9)
    b += line("M226,336 L230,392 M256,340 L256,402 M286,336 L282,392", "#6d7d9c", 9)
    # crest
    b += p("M226,24 L286,24 L298,196 L256,226 L214,196Z", "url(#orange)", INK, 12) + p("M232,34 L256,34 L256,212 L226,190Z", "#ffc083", extra='opacity=".9"')
    # the brow comes down in the middle over the burning visor
    visor = "M128,220 L256,262 L384,220 L374,276 L282,312 L256,296 L230,312 L138,276Z"
    b += p(visor, "#ffb52e", extra='filter="url(#glow)" opacity=".95"') + p(visor, "url(#lens)", INK, 11)
    b += p("M150,236 L196,252 L190,286 L152,270Z", "#ffffff", extra='opacity=".75"') + p("M212,257 L226,262 L218,297 L206,292Z", "#ffffff", extra='opacity=".6"')
    b += p("M120,196 L256,240 L392,196 L390,224 L256,268 L122,224Z", "#38416a", INK, 9) + line("M130,206 L254,246", "#b9c6de", 6)
    b += line("M362,356 L392,298 L386,240", "#ffcf57", 7, 'opacity=".9"')
    # the shield, held up in front
    b += '<g transform="rotate(7 400 430)">' + p("M296,342 L494,342 L494,560 L296,560Z", "url(#gold)", INK, 14) + p("M318,364 L472,364 L472,560 L318,560Z", "#2b2f52", INK, 8)
    b += p("M318,364 L395,364 L340,560 L318,560Z", "#4a5380", extra='opacity=".9"') + rays(395, 458, 44, 74, 12, "#ffc93a", 1)
    b += '<circle cx="395" cy="458" r="46" fill="#ffc93a" filter="url(#glow)" opacity=".8"/><circle cx="395" cy="458" r="33" fill="#fff6d0" stroke="#f5a92c" stroke-width="7"/>'
    b += "".join(f'<circle cx="{x}" cy="353" r="6" fill="{INK}"/>' for x in (312, 395, 478)) + "</g>"
    return s, b


def hunter():
    s = defs("#d6ff7c", "#2f8a46", "#07161f", "#a6ff4d")
    b = '<rect width="512" height="512" fill="url(#bg)"/><circle cx="300" cy="180" r="176" fill="#c8f58a" opacity=".85"/><circle cx="256" cy="140" r="26" fill="#a5da6c" opacity=".7"/><circle cx="392" cy="236" r="18" fill="#a5da6c" opacity=".7"/>'
    b += "".join(p(f"M{x},520 L{x + 26},{y} L{x + 52},520Z", "#0b2a2c", extra='opacity=".75"') for x, y in ((-10, 220), (30, 270), (430, 200), (468, 250), (400, 290)))
    # the long rifle over the shoulder
    b += '<g transform="rotate(24 420 220)">' + p("M404,-30 L426,-30 L426,420 L404,420Z", "#2c3350", INK, 11) + p("M394,-46 L436,-46 L436,8 L394,8Z", "url(#steel)", INK, 10)
    b += p("M398,120 L446,120 L446,300 L398,300Z", "url(#dark)", INK, 11) + p("M436,140 L470,140 L470,260 L436,260Z", "url(#steel)", INK, 10) + '<circle cx="453" cy="150" r="10" fill="#a6ff4d"/></g>'
    # cloak and hood
    b += p("M-14,520 L-4,424 L74,350 L150,322 L362,322 L438,350 L516,424 L526,520Z", "#22402f", INK, 13)
    b += p("M10,424 L82,364 L150,340 L118,520 L-6,520Z", "#4e7d49") + p("M362,340 L432,364 L502,424 L510,520 L394,520Z", "#17302a")
    hood = "M262,20 C176,44 104,132 92,262 L76,372 L152,440 L256,470 L360,440 L436,372 L420,262 C408,132 346,52 262,20Z"
    b += p(hood, "#2f5a3c", INK, 14) + p("M252,34 C178,62 118,144 106,262 L92,364 L142,408 L140,260 C146,176 188,104 252,74Z", "#79ad5a")
    b += p("M276,38 C346,70 394,150 406,262 L420,364 L372,406 L372,262 C366,180 330,106 268,74Z", "#1b3a30")
    b += line("M256,30 L262,84", "#c8f58a", 6)
    b += p("M256,82 C184,104 146,174 144,262 L142,380 L200,430 L256,444 L312,430 L370,380 L368,262 C366,174 328,104 256,82Z", "#0a0f1e", INK, 9)
    # face: a respirator, one burning eye and a scope over the other
    b += p("M166,226 L256,204 L346,226 L350,318 L306,384 L256,400 L206,384 L162,318Z", "url(#dark)", INK, 9)
    b += p("M172,234 L252,214 L252,290 L180,300Z", "#8291b3", extra='opacity=".7"')
    b += p("M180,246 L240,268 L236,292 L188,280Z", "#a6ff4d", extra='filter="url(#glow)"') + p("M180,246 L240,268 L236,292 L188,280Z", "url(#lens)", INK, 8)
    b += '<circle cx="314" cy="262" r="50" fill="#a6ff4d" filter="url(#glow)" opacity=".55"/>'
    b += f'<circle cx="314" cy="262" r="48" fill="url(#steel)" stroke="{INK}" stroke-width="10"/><circle cx="314" cy="262" r="33" fill="#0c2a1c" stroke="{INK}" stroke-width="7"/><circle cx="314" cy="262" r="25" fill="url(#lens)"/>'
    b += line("M314,232 L314,292 M284,262 L344,262", "#0c3a1c", 5) + '<circle cx="304" cy="250" r="7" fill="#fff"/>'
    b += p("M214,306 L298,306 L312,360 L256,404 L200,360Z", "#3a4468", INK, 10) + p("M222,314 L254,314 L254,392 L212,358Z", "#8291b3")
    for x, f in ((184, "url(#steel)"), (328, "url(#dark)")):
        b += f'<circle cx="{x}" cy="364" r="37" fill="{f}" stroke="{INK}" stroke-width="10"/><circle cx="{x}" cy="364" r="20" fill="#1c2340"/>' + line(f"M{x - 11},357 L{x + 11},357 M{x - 11},371 L{x + 11},371", "#a6ff4d", 5)
    b += line("M236,336 L276,336 M240,352 L272,352", INK, 7)
    b += p("M118,414 L184,408 L256,436 L328,408 L394,414 L410,466 L320,500 L192,500 L102,466Z", "url(#orange)", INK, 12)
    b += p("M126,422 L186,418 L238,440 L204,488 L112,460Z", "#ffb873", extra='opacity=".75"')
    b += line("M412,250 C404,150 350,72 276,34", "#a6ff4d", 7, 'opacity=".85"')
    return s, b


def arm(points, flip):
    d = "M" + " L".join(f"{x},{y}" for x, y in points)
    b = line(d, INK, 44) + line(d, "#6d7d9c" if not flip else "#4a5680", 27) + line("M" + " L".join(f"{x - 5},{y - 4}" for x, y in points), "#c3d0e4", 6)
    return b + "".join(f'<circle cx="{x}" cy="{y}" r="24" fill="url(#gold)" stroke="{INK}" stroke-width="9"/><circle cx="{x}" cy="{y}" r="8" fill="{INK}"/>' for x, y in points[1:-1])


def engineer():
    s = defs("#a9fff2", "#1f8b98", "#0a1430", "#7af3e4")
    b = '<rect width="512" height="512" fill="url(#bg)"/>' + gear(120, 130, 128, 12, "#0f5a6d", .55) + gear(420, 250, 110, 10, "#0f5a6d", .55) + gear(320, 40, 74, 9, "#137084", .5)
    # two machine arms rising from the back pack: a claw and a torch
    b += arm([(150, 400), (52, 262), (92, 92)], False)
    b += p("M66,96 L112,104 L128,44 L110,22 L104,66 L84,62 L82,16 L58,34Z", "url(#steel)", INK, 11)
    b += arm([(362, 400), (462, 268), (424, 118)], True) + p("M400,122 L446,110 L436,58 L412,62Z", "url(#gold)", INK, 11)
    b += '<circle cx="420" cy="42" r="56" fill="#7af3e4" filter="url(#glow)"/>' + rays(420, 42, 0, 62, 8, "#d9fffa", 1, .2) + '<circle cx="420" cy="42" r="19" fill="#fff"/>'
    for a in range(9):
        q = 2.1 + a * .62; r0, r1 = 66 + (a * 37) % 24, 92 + (a * 53) % 34
        b += line(f"M{420 + r0 * math.cos(q):.0f},{42 + r0 * math.sin(q):.0f} L{420 + r1 * math.cos(q):.0f},{42 + r1 * math.sin(q):.0f}", "#fff3b0", 5)
    b += shoulders("url(#orange)")
    b += p("M160,376 L214,412 L256,424 L298,412 L352,376 L360,424 L300,456 L212,456 L152,424Z", "#e8eef8", INK, 11)
    b += p("M98,214 L130,196 L130,320 L104,304Z", "url(#gold)", INK, 11) + p("M414,214 L382,196 L382,320 L408,304Z", "url(#gold)", INK, 11)
    b += p(HELM, "url(#steel)", INK, 14)
    b += p("M212,84 C158,98 134,142 130,200 L194,196 L210,120Z", "#ffffff", extra='opacity=".85"') + p("M302,84 C354,100 382,146 384,206 L318,198 L304,130Z", "#46507c", extra='opacity=".8"')
    b += p("M224,68 L288,68 L294,190 L218,190Z", "url(#orange)", INK, 10) + p("M230,76 L252,76 L250,184 L224,184Z", "#ffc083", extra='opacity=".85"')
    b += f'<circle cx="256" cy="128" r="40" fill="#eafffb" filter="url(#glow)" opacity=".9"/><circle cx="256" cy="128" r="27" fill="url(#steel)" stroke="{INK}" stroke-width="9"/><circle cx="256" cy="128" r="15" fill="#fff"/>'
    # welder's goggles on a leather strap, over a filter mask
    b += p("M114,214 L398,214 L396,286 L116,286Z", "#5a3322", INK, 11) + line("M124,224 L240,224", "#a5673f", 6)
    b += p("M170,296 L342,296 L330,376 L294,408 L256,418 L218,408 L182,376Z", "#2b3356", INK, 10) + p("M178,304 L252,304 L252,406 L220,398 L190,370Z", "#8291b3", extra='opacity=".8"')
    b += "".join(line(f"M216,{y} L296,{y}", INK, 8) for y in (340, 360, 380))
    for x, f in ((192, "url(#gold)"), (320, "url(#gold)")):
        b += f'<circle cx="{x}" cy="252" r="58" fill="#7af3e4" filter="url(#glow)" opacity=".7"/><circle cx="{x}" cy="252" r="58" fill="{f}" stroke="{INK}" stroke-width="11"/><circle cx="{x}" cy="252" r="41" fill="#0c3340" stroke="{INK}" stroke-width="7"/><circle cx="{x}" cy="252" r="35" fill="url(#lens)"/>'
        b += p(f"M{x - 26},262 L{x + 2},220 L{x + 16},222 L{x - 18},276Z", "#ffffff", extra='opacity=".85"')
    # heavy brows make the round lenses look stern
    b += p("M124,190 L252,226 L250,250 L122,218Z", "#46507c", INK, 9) + p("M388,190 L260,226 L262,250 L390,218Z", "#2c3350", INK, 9) + line("M134,199 L242,229", "#c3d0e4", 6)
    # the wrench, resting on the shoulder
    b += '<g transform="rotate(-32 90 430)">' + p("M66,372 L112,372 L108,580 L70,580Z", "url(#gold)", INK, 12)
    b += p("M36,300 L62,286 L66,330 L112,330 L116,286 L142,300 L148,350 L118,388 L60,388 L30,350Z", "url(#gold)", INK, 13) + line("M46,312 L42,348 L64,376", "#fff3c9", 8) + "</g>"
    b += line("M364,356 L394,298 L388,240", "#7af3e4", 7, 'opacity=".9"')
    return s, b


def page(size, d, body):
    return (f'<style>html,body{{margin:0;background:transparent}}svg{{display:block}}</style><svg xmlns="http://www.w3.org/2000/svg" width="{size}" height="{size}" viewBox="0 0 512 512">'
            f'{d}<g clip-path="url(#frame)">{body}<rect y="330" width="512" height="182" fill="url(#foot)" opacity=".55"/></g></svg>')


def flag(k):
    """One frame of the waving flag; 0..1 through the wave. The pole's foot is at (128, 236) of 256."""
    top, bottom = [], []
    for i in range(13):
        x = i / 12
        y = math.sin((x * 1.25 - k) * math.tau) * 11 * x
        top.append((134 + x * 98, 34 + x * 8 + y)); bottom.append((134 + x * 98 - 26 * (abs(1 - x) < .001), 116 - x * 8 + y))
    notch = (134 + 72, sum(q[1] for q in (top[-1], bottom[-1])) / 2)
    cloth = "M" + " L".join(f"{x:.1f},{y:.1f}" for x, y in top) + f" L{notch[0]:.1f},{notch[1]:.1f} L" + f"{top[-1][0]:.1f},{bottom[-1][1]:.1f} L" + " L".join(f"{x:.1f},{y:.1f}" for x, y in reversed(bottom[:-1])) + "Z"
    shade = "M" + " L".join(f"{x:.1f},{y + 52:.1f}" for x, y in top[:10]) + " L" + " L".join(f"{x:.1f},{y:.1f}" for x, y in reversed(bottom[:10])) + "Z"
    sx, sy = 170, (top[4][1] + bottom[4][1]) / 2
    b = '<ellipse cx="130" cy="236" rx="34" ry="11" fill="#1a1328" opacity=".35"/>'
    b += p(cloth, "#ff7a2e", INK, 9) + p(shade, "#c9471d", extra='opacity=".7"') + rays(sx, sy, 17, 27, 8, "#ffe9a0", 1, .2) + f'<circle cx="{sx}" cy="{sy:.1f}" r="13" fill="#ffe9a0"/>'
    b += line("M130,234 L130,24", INK, 19) + line("M130,232 L130,26", "#e8d9b8", 9) + f'<circle cx="130" cy="20" r="12" fill="#ffc93a" stroke="{INK}" stroke-width="7"/>'
    b += p("M106,240 L118,222 L142,222 L156,240Z", "#8a6a3a", INK, 7)
    return b


def shoot(html, w, h, path):
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as tmp:
        src = os.path.join(tmp, "p.html")
        open(src, "w", encoding="utf8").write(html)
        subprocess.run([EDGE, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--default-background-color=00000000", f"--user-data-dir={tmp}/prof",
                        f"--window-size={w},{h}", f"--screenshot={path}", "file:///" + src.replace("\\", "/")], check=True, capture_output=True, timeout=60)


if __name__ == "__main__":
    out, size = os.path.abspath(sys.argv[1]), int(sys.argv[2]) if len(sys.argv) > 2 else 256
    os.makedirs(out, exist_ok=True)
    from PIL import Image
    for name, draw in (("warden", warden), ("hunter", hunter), ("engineer", engineer)):
        path = os.path.join(out, f"portrait_{name}.png")
        shoot(page(size * 2, *draw()), max(600, size * 2), max(600, size * 2), path)
        Image.open(path).convert("RGBA").crop((0, 0, size * 2, size * 2)).resize((size, size), Image.LANCZOS).save(path, optimize=True)
    frames = "".join(f'<svg style="position:absolute;left:{i * 128}px;top:0" width="128" height="128" viewBox="0 0 256 256">{flag(i / 8)}</svg>' for i in range(8))
    path = os.path.join(out, "fx_flag_140.png")
    shoot("<style>html,body{margin:0;background:transparent}</style>" + frames, 1024, 600, path)
    Image.open(path).convert("RGBA").crop((0, 0, 1024, 128)).save(path, optimize=True)
