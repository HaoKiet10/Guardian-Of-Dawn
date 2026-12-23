"""Compose the percussion layers that play on top of each map's music (GDD 10.2).

For every map: music_<map>_day.ogg (driving drums, faded in by day) and music_<map>_low.ogg
(a heavier layer, added when the wall is below 25%). Both are original, fully synthesised, on the
tempo of the map's track and exactly as many samples long, so the three loop together.

    python Tools/Audio/compose_battle_layers.py [map ...]

Needs numpy and ffmpeg. Run it again if a map's track is replaced, after updating MAPS.
"""

import os
import subprocess
import sys
from concurrent.futures import ThreadPoolExecutor

import numpy as np

SR = 44100
MUSIC = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Game", "Audio", "Music")

# map: (beats in the loop, seconds to the first beat, kit, day loudness in LUFS)
MAPS = {
    "outskirts": (160, 0.024, "hand", -20.0),
    "harbor": (164, 0.012, "metal", -19.0),
    "oldtown": (264, 0.213, "march", -19.0),
    "whiteplains": (120, 0.335, "dry", -19.5),
    "observatory": (192, 0.0, "taiko", -18.0),
}
LOW_LUFS = -17.5

# One bar of 16 sixteenths per voice: 0 = silent, 9 = loudest. Each voice has bars A and B.
KITS = {
    "hand": {
        "boom": ("9.....5.7.......", "9.....5.7...4.4."),
        "tom": ("....5.....3.5...", "....5..3..3.5.53"),
        "shaker": ("3.2.4.2.3.2.4.2.", "3.2.4.2.3.2.4.23"),
    },
    "metal": {
        "boom": ("9.......8.5.....", "9..5....8.....5."),
        "clank": ("....7.......7...", "....7.......7..4"),
        "tom": ("..3...3...3...3.", "..3...3...3.4.45"),
        "shaker": ("2.3.2.3.2.3.2.3.", "2.3.2.3.2.3.2.33"),
    },
    "march": {
        "boom": ("9.......7.......", "9.......7...5..."),
        "snare": ("....6..3....6.33", "....6..3..3.6333"),
        "tom": ("..4...4...4...4.", "..4...4...4.4.4."),
    },
    "dry": {
        "boom": ("9..4....7.4.....", "9..4....7.4...4."),
        "tom": ("......5.....5.4.", "......5...4.5.4."),
        "shaker": ("4.2342.24.2342.2", "4.2342.24.234232"),
    },
    "taiko": {
        "boom": ("9.....7.9...6...", "9.....7.9...6.66"),
        "tom": ("..45..4...45..4.", "..45..4...454545"),
        "clank": ("........3.......", "....3.......3..."),
        "shaker": ("3.3.3.3.3.3.3.3.", "3.3.3.3.3.3.3.33"),
    },
    "low": {
        "boom": ("9.7...6.9.7...6.", "9.7...6.9.7.7.77"),
        "tom": ("4.44546.4.445464", "4.44546.44456678"),
        "snare": ("....7.......7...", "....7.......7.56"),
    },
}


def noise(rng, n, low, high):
    """Band-passed noise with soft edges."""
    spectrum = np.fft.rfft(rng.standard_normal(n))
    f = np.maximum(np.fft.rfftfreq(n, 1.0 / SR), 1.0)
    out = np.fft.irfft(spectrum / np.sqrt(1 + (low / f) ** 4) / np.sqrt(1 + (f / high) ** 4), n)
    return out / np.max(np.abs(out))


def skin(rng, seconds, start, end, drop, decay, slap):
    """A drum: a sine falling from start to end Hz, plus the stick's slap."""
    n = int(seconds * SR)
    t = np.arange(n) / SR
    phase = 2 * np.pi * np.cumsum(end + (start - end) * np.exp(-t / drop)) / SR
    body = (np.sin(phase) + 0.25 * np.sin(1.59 * phase) * np.exp(-t / (decay * 0.4))) * np.exp(-t / decay)
    return (body + slap * noise(rng, n, 300, 2600) * np.exp(-t / 0.018)) * np.clip(t / 0.002, 0, 1)


def voices(rng, voice):
    """A few takes of each voice, so repeated hits are not identical."""
    takes = []
    for _ in range(5):
        k = rng.uniform(0.97, 1.03)
        if voice == "boom":
            s = skin(rng, 1.5, 105 * k, 52 * k, 0.05, 0.38, 0.25)
        elif voice == "tom":
            s = 0.75 * skin(rng, 0.7, 190 * k, 112 * k, 0.03, 0.16, 0.4)
        elif voice == "snare":
            n = int(0.35 * SR)
            t = np.arange(n) / SR
            s = 0.55 * noise(rng, n, 900, 6500) * np.exp(-t / 0.07) + 0.4 * np.sin(2 * np.pi * 185 * k * t) * np.exp(-t / 0.05)
        elif voice == "clank":
            n = int(0.9 * SR)
            t = np.arange(n) / SR
            s = sum(g * np.sin(2 * np.pi * f * k * t) * np.exp(-t / d) for f, g, d in
                    ((412, 0.30, 0.22), (683, 0.24, 0.16), (1127, 0.16, 0.10), (1893, 0.10, 0.06)))
            s = s + 0.25 * noise(rng, n, 1500, 5000) * np.exp(-t / 0.012)
        else:  # shaker
            n = int(0.12 * SR)
            t = np.arange(n) / SR
            s = 0.30 * noise(rng, n, 4500, 10000) * np.sin(np.pi * np.clip(t / 0.09, 0, 1)) ** 2
        s = s * np.clip((len(s) - np.arange(len(s))) / 400.0, 0, 1)
        takes.append(s)
    return takes


PAN = {"boom": 0.0, "tom": -0.3, "snare": 0.15, "clank": 0.4, "shaker": -0.45}


def phrase_gain(bar, bars, voice, low):
    """Eight-bar phrases that build: the drums lead, the lighter voices join from the third bar."""
    if low:
        return 1.0
    step = bar % 8
    rise = 0.8 + 0.2 * step / 7
    if voice == "boom":
        return rise
    return rise * (0.55 if step < 2 else 1.0)


def compose(name, kit, beats, offset, samples, seed):
    rng = np.random.default_rng(seed)
    beat = samples / SR / beats
    out = np.zeros((2, samples))
    bars = beats // 4
    low = kit == "low"
    for voice, patterns in KITS[kit].items():
        takes = voices(rng, voice)
        angle = (PAN[voice] + 1) * 0.25 * np.pi
        for bar in range(bars):
            fill = bar % 4 == 3 or bar == bars - 1
            for step, mark in enumerate(patterns[1 if fill else 0]):
                if mark == ".":
                    continue
                gain = (int(mark) / 9.0) ** 1.3 * phrase_gain(bar, bars, voice, low) * rng.uniform(0.88, 1.0)
                when = offset + (bar * 4 + step / 4.0) * beat + rng.normal(0, 0.003)
                hit = gain * takes[rng.integers(len(takes))]
                # Written around the loop end, so a hit rings on over the restart.
                index = (int(round(when * SR)) + np.arange(len(hit))) % samples
                out[0, index] += hit * np.cos(angle)
                out[1, index] += hit * np.sin(angle)
    return room(out, rng, 1.1 if kit in ("taiko", "low", "metal") else 0.7)


def room(x, rng, seconds):
    """A dark room by circular convolution, so its tail also crosses the loop end."""
    n = x.shape[1]
    out = np.empty_like(x)
    for c in range(2):
        m = int(seconds * 1.5 * SR)
        t = np.arange(m) / SR
        tail = noise(rng, m, 120, 3000) * np.exp(-6.9 * t / seconds) * np.clip(t / 0.012, 0, 1)
        tail /= np.sqrt(np.sum(tail ** 2))
        impulse = np.zeros(n)
        impulse[:m] = 0.35 * tail
        impulse[0] += 1.0
        out[c] = np.fft.irfft(np.fft.rfft(x[c]) * np.fft.rfft(impulse), n)
    return out


def run(args, data=None):
    return subprocess.run(["ffmpeg", "-hide_banner", "-nostats"] + args, input=data, capture_output=True, check=True)


def read(path):
    raw = run(["-v", "error", "-i", path, "-f", "f32le", "-ar", str(SR), "-ac", "2", "-"]).stdout
    return np.frombuffer(raw, dtype="<f4").reshape(-1, 2).T.astype(float)


def loudness(x):
    raw = ["-f", "f32le", "-ar", str(SR), "-ac", "2", "-i", "-"]
    text = run(raw + ["-af", "ebur128", "-f", "null", "-"], x.T.astype("<f4").tobytes()).stderr.decode()
    return float(text.rsplit("I:", 1)[1].split("LUFS")[0])


def write(path, x, lufs, title, quality=3):
    x = x * 10 ** ((lufs - loudness(x)) / 20)
    # Rounds off only the hits above -4 dBFS.
    knee = 0.63
    over = np.abs(x) > knee
    x = np.where(over, np.sign(x) * (knee + (0.94 - knee) * np.tanh((np.abs(x) - knee) / (0.94 - knee))), x)
    run(["-v", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", "2", "-i", "-", "-c:a", "libvorbis", "-q:a", str(quality),
         "-metadata", "title=" + title, "-metadata", "artist=Guardian of Dawn team", path], x.T.astype("<f4").tobytes())
    back = read(path)
    print(f"{os.path.basename(path)}: {back.shape[1]} samples ({'same' if back.shape == x.shape else 'DIFFERENT'} length), "
          f"{loudness(back):.1f} LUFS, peak {np.abs(back).max():.2f}, {os.path.getsize(path) // 1024} KB")


def build(name):
    beats, offset, kit, lufs = MAPS[name]
    samples = read(os.path.join(MUSIC, f"music_{name}.ogg")).shape[1]
    seed = 100 + list(MAPS).index(name)
    write(os.path.join(MUSIC, f"music_{name}_day.ogg"), compose(name, kit, beats, offset, samples, seed), lufs, name + " day drums")
    write(os.path.join(MUSIC, f"music_{name}_low.ogg"), compose(name, "low", beats, offset, samples, seed + 50), LOW_LUFS, name + " low-wall drums")


if __name__ == "__main__":
    with ThreadPoolExecutor(3) as pool:
        list(pool.map(build, sys.argv[1:] or list(MAPS)))
