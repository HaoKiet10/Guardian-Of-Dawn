"""Synthesise the airstrike sounds for Guardian of Dawn (original, made entirely here).

    airstrike_flyby.wav        the heavy bomber (Ca Voi) crossing the map: four piston engines droning in,
                               roaring overhead with a Doppler drop, and fading off
    airstrike_whistle_a/b.wav  a bomb falling: a descending whistle, as long as Airstrike.fallSeconds
    airstrike_blast_a/b.wav    a heavy bomb going off: a deep boom, a blast, crackle, debris and a long rumble

Two takes of the whistle and the blast so a strip of four bombs, which land under a tenth of a second
apart, isn't cut short by Sfx's three-voices-per-clip limit and doesn't sound like one sample repeated.

    python Tools/Audio/compose_ability_sounds.py [output_dir]

Default output: Assets/_Game/Audio/Abilities/Resources/AirstrikeAudio (loaded by AirstrikeAudio with
Resources.Load, so no setup step is needed). 44.1 kHz, 16-bit stereo. Everything is seeded, so a rebuild
gives the same files. Timings follow Airstrike's defaults: planeSpeed 7, approachDistance 11 (overhead
1.57 s after the call), fallSeconds 0.55; remake these if those change.
"""

import os
import sys
import zlib

import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import compose_structure_sounds as base  # noqa: E402  (shared building blocks)

from compose_structure_sounds import SR, attack, band, decay, finish, norm, place, room, sweep, timeline, write  # noqa: E402

DEFAULT_OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Game", "Audio", "Abilities", "Resources", "AirstrikeAudio")

OVERHEAD = 1.57   # seconds from the call until the plane is over the target
FLIGHT = 3.3      # until it is off the far edge of the map
FALL = 0.55


def noise(n):
    return base.RNG.standard_normal(n)


def smooth_noise(n, hz):
    """Slow random wobble around 0, about `hz` changes a second."""
    knots = max(2, int(n / SR * hz) + 2)
    return np.interp(np.arange(n), np.linspace(0, n, knots), base.RNG.standard_normal(knots))


def flyby():
    length = FLIGHT + 0.6
    t = timeline(length)
    n = len(t)
    # Geometry: the plane passes `closest` metres away at `speed` m/s, overhead at OVERHEAD.
    speed, closest, c = 75.0, 90.0, 343.0
    x = speed * (t - OVERHEAD)
    dist = np.sqrt(x ** 2 + closest ** 2)
    radial = speed * x / dist                      # > 0 moving away
    doppler = c / (c + radial)
    near = closest / dist                          # 1 overhead, small far off

    # Four radial engines, slightly out of tune with each other so they beat.
    drone = np.zeros(n)
    for engine, base_hz in enumerate((62.0, 63.1, 61.4, 64.0)):
        wobble = 1.0 + 0.004 * smooth_noise(n, 3)
        phase = 2 * np.pi * np.cumsum(base_hz * doppler * wobble) / SR + base.RNG.uniform(0, 2 * np.pi)
        for k in range(1, 16):
            drone += np.sin(k * phase) / k ** 0.85 * (1.0 if k % 2 else 0.7)
    drone = norm(drone)
    dark = band(drone, None, 450)
    bright = band(drone, 450, 3200)

    # Air rushing past the airframe, and the prop wash.
    wind = band(noise(n), 120, 2500)
    hiss = band(noise(n), 2000, 7000)

    fade = attack(t, 0.9) * np.clip((length - t) / 0.9, 0.0, 1.0)
    loud = near ** 1.3
    out = (0.9 * dark * (0.25 + 0.75 * loud)
           + 0.75 * bright * loud ** 2
           + 0.35 * norm(wind) * loud ** 1.5
           + 0.12 * norm(hiss) * loud ** 3)
    return finish(room(out * fade, 0.9, 0.3), 0.8, fade=0.3)


def whistle(seed_shift):
    t = timeline(FALL)
    n = len(t)
    start, end = 1500 + 120 * seed_shift, 520 - 40 * seed_shift
    tone = np.sin(sweep(t, start, end, FALL * 0.9))
    # The whistle is breathy: a tone plus a narrow band of noise that follows it.
    air = np.zeros(n)
    edges = np.linspace(0, n, 10).astype(int)
    for i in range(9):
        a, b = edges[i], edges[i + 1]
        centre = end + (start - end) * np.exp(-(a / SR) / (FALL * 0.9))
        air[a:b] = band(noise(n), centre * 0.85, centre * 1.2)[a:b]
    flutter = 1.0 + 0.12 * np.sin(2 * np.pi * 17 * t)
    env = attack(t, 0.12) * (0.35 + 0.65 * (t / FALL) ** 1.5)
    out = (norm(tone) * 0.8 + 0.45 * norm(air)) * flutter * env
    return finish(room(out, 0.5, 0.2), 0.7, fade=0.02)


def blast(seed_shift):
    length = 3.0
    out = np.zeros(int(length * SR))
    t = timeline(2.2)
    # A deep boom you feel more than hear, and the blast front on top of it.
    boom = np.sin(sweep(t, 110 + 8 * seed_shift, 26, 0.16)) * decay(t, 0.7) * attack(t, 0.002)
    sub = np.sin(sweep(t, 55, 22, 0.3)) * decay(t, 1.0) * attack(t, 0.01)
    front = band(noise(len(t)), 50, 6000) * decay(t, 0.11)
    crack = band(noise(len(t)), 1800, 12000) * decay(t, 0.018)
    place(out, 0.0, norm(boom) + 0.6 * norm(sub) + 1.0 * norm(front) + 0.45 * norm(crack))
    # Fire roaring up for a moment.
    roar_t = timeline(1.2)
    roar = band(noise(len(roar_t)), 150, 1800) * attack(roar_t, 0.05) * decay(roar_t, 0.35)
    place(out, 0.02, norm(roar), 0.45)
    for _ in range(70):  # crackle right after the blast
        place(out, base.RNG.uniform(0.02, 0.8), band(noise(int(0.004 * SR)), 2000, 10000), base.RNG.uniform(0.04, 0.17))
    for _ in range(45):  # rubble and grit raining back down
        when = 0.3 + base.RNG.exponential(0.45)
        if when > length - 0.25:
            continue
        size = base.RNG.uniform(0.01, 0.04)
        grit = band(noise(int(size * SR)), 250, 3500) * decay(timeline(size), size / 3)
        place(out, when, grit, base.RNG.uniform(0.03, 0.13) * np.exp(-(when - 0.3) / 1.2))
    # The echo coming back off the far side of the map, then a long low rumble.
    echo = band(np.concatenate([out[: int(0.4 * SR)], np.zeros(len(out) - int(0.4 * SR))]), 80, 1500)
    place(out, 0.23, echo, 0.3)
    place(out, 0.47, echo, 0.15)
    rumble = band(noise(len(out)), 25, 220) * decay(timeline(length), 0.9) * attack(timeline(length), 0.05)
    out += 0.55 * norm(rumble)
    return finish(room(out, 1.0, 0.5), 0.95, fade=0.5)


SOUNDS = {
    "airstrike_flyby": flyby,
    "airstrike_whistle_a": lambda: whistle(0),
    "airstrike_whistle_b": lambda: whistle(1),
    "airstrike_blast_a": lambda: blast(0),
    "airstrike_blast_b": lambda: blast(1),
}


def main():
    out_dir = os.path.abspath(sys.argv[1] if len(sys.argv) > 1 else DEFAULT_OUT)
    os.makedirs(out_dir, exist_ok=True)
    for name, make in SOUNDS.items():
        base.RNG = np.random.default_rng(zlib.crc32(name.encode()))
        write(os.path.join(out_dir, name + ".wav"), make())


if __name__ == "__main__":
    main()
