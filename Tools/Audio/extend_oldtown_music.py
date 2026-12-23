"""Turn the 49-second OldTown track into a 3:15 loop that keeps changing.

    python Tools/Audio/extend_oldtown_music.py <Town in ruins loop.ogg>

Source: "Town in ruins loop" by Brandon Morris, CC0, https://opengameart.org/content/town-in-ruins-loop
Four passes of the same piece: as written; dark, with a low octave under it; opened up, with a
distant high octave; and thinned out, back towards the start. Needs numpy and ffmpeg.
"""

import os
import sys

import numpy as np

from compose_battle_layers import MUSIC, SR, read, room, run, write

FADE = 3.0  # seconds to move from one pass to the next


def band(x, low, high):
    f = np.maximum(np.fft.rfftfreq(x.shape[1], 1.0 / SR), 1.0)
    shape = 1 / np.sqrt(1 + (low / f) ** 4) / np.sqrt(1 + (f / high) ** 4)
    return np.fft.irfft(np.fft.rfft(x, axis=1) * shape, x.shape[1], axis=1)


def octave(x, ratio):
    """The piece an octave away at the same speed; shifted over three loops, so the middle one has no edges."""
    raw = ["-f", "f32le", "-ar", str(SR), "-ac", "2"]
    data = np.concatenate([x, x, x], axis=1).T.astype("<f4").tobytes()
    out = run(["-v", "error"] + raw + ["-i", "-", "-af", f"rubberband=pitch={ratio}"] + raw + ["-"], data).stdout
    y = np.frombuffer(out, dtype="<f4").reshape(-1, 2).T.astype(float)
    n = x.shape[1]
    return y[:, n:2 * n]


def level(values, n):
    """One level per pass, moving smoothly at each join and around the loop end."""
    t = np.arange(4 * n) / n
    out = np.zeros(4 * n)
    half = FADE * SR / n / 2
    for i, value in enumerate(values):
        d = np.abs((t - (i + 0.5) + 2) % 4 - 2)
        out += value * (0.5 - 0.5 * np.sin(0.5 * np.pi * np.clip((d - 0.5) / half, -1, 1)))
    return out


def main():
    x = read(sys.argv[1])
    n = x.shape[1]
    rng = np.random.default_rng(3)
    parts = [
        (x, (1.0, 0.0, 0.9, 0.0)),
        (band(x, 30, 1100), (0.0, 1.0, 0.0, 0.0)),
        (band(x, 260, 9000), (0.0, 0.0, 0.0, 1.0)),
        (band(octave(x, 0.5), 40, 500), (0.0, 0.45, 0.2, 0.0)),
        (room(room(band(octave(x, 2.0), 300, 4000), rng, 3.0), rng, 3.0), (0.0, 0.0, 0.32, 0.16)),
    ]
    mix = sum(np.tile(part, 4) * level(levels, n) for part, levels in parts)
    write(os.path.join(MUSIC, "music_oldtown.ogg"), mix, -16.0, "Town in ruins loop (extended)", 5)


if __name__ == "__main__":
    main()
