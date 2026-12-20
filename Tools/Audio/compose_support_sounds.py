"""Synthesise the drone and supply-drop sounds for Guardian of Dawn (original, made entirely here).

    DroneAudio/drone_launch.wav   the strike drone spinning up and buzzing off toward its target
    DroneAudio/drone_latch.wav    claws clamping onto the wax: a metal clack and a first crackle of current
    DroneAudio/drone_zap.wav      one jolt of current (played every second while it holds on)
    DroneAudio/drone_blast.wav    the drone's charge going off: an electric thump, a crackling burst, a fizz
    SupplyAudio/supply_land.wav   a crate hitting the ground: a wooden thud, a rattle, the chute settling
    SupplyAudio/supply_boost.wav  the boost taking hold on a tower: a short bright rising chime

The supply plane reuses AirstrikeAudio/airstrike_flyby (SupplyDrop flies at the airstrike's speed).

    python Tools/Audio/compose_support_sounds.py [output_root]

Default output root: Assets/_Game/Audio/Abilities/Resources (DroneStrikeAudio and SupplyDropAudio load
from there with Resources.Load). 44.1 kHz, 16-bit stereo, seeded so a rebuild gives the same files.
"""

import os
import sys
import zlib

import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import compose_structure_sounds as base  # noqa: E402

from compose_structure_sounds import SR, attack, band, decay, finish, norm, place, room, sweep, timeline, write  # noqa: E402

DEFAULT_ROOT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Game", "Audio", "Abilities", "Resources")


def noise(n):
    return base.RNG.standard_normal(n)


def crackle(length, density, low=1800, high=11000, gain=(0.2, 0.6)):
    """Sparse electric ticks: short bursts of bright noise at random times."""
    out = np.zeros(int(length * SR))
    for _ in range(int(length * density)):
        size = base.RNG.uniform(0.0015, 0.006)
        tick = band(noise(int(size * SR)), low, high) * decay(timeline(size), size / 2.5)
        place(out, base.RNG.uniform(0, max(0.001, length - size)), tick, base.RNG.uniform(*gain))
    return out


def buzz(t, f0, f1, tc):
    """Rotor buzz: a sawtooth-ish tone whose pitch glides from f0 to f1."""
    phase = sweep(t, f0, f1, tc)
    out = np.zeros(len(t))
    for k in range(1, 7):
        out += np.sin(k * phase) / k
    return out


def drone_launch():
    length = 1.6
    t = timeline(length)
    rotor = buzz(t, 90, 230, 0.35)
    # four rotors slightly apart so they beat
    rotor += 0.7 * buzz(t, 96, 238, 0.33) + 0.5 * buzz(t, 84, 221, 0.37)
    chop = 0.75 + 0.25 * np.sin(2 * np.pi * 38 * t)
    air = band(noise(len(t)), 400, 4000)
    env = attack(t, 0.25) * np.clip((length - t) / 0.7, 0, 1)
    out = (0.8 * norm(rotor) * chop + 0.35 * norm(air)) * env
    return finish(room(out, 0.4, 0.2), 0.6, fade=0.1)


def drone_latch():
    length = 0.7
    out = np.zeros(int(length * SR))
    t = timeline(0.25)
    clack = band(noise(len(t)), 900, 7000) * decay(t, 0.02)
    ring = (np.sin(2 * np.pi * 1850 * t) + 0.6 * np.sin(2 * np.pi * 2730 * t)) * decay(t, 0.06)
    place(out, 0.0, norm(clack) + 0.4 * norm(ring))
    place(out, 0.03, band(noise(len(t)), 500, 3000) * decay(t, 0.015), 0.5)
    hum_t = timeline(0.6)
    hum = np.sin(2 * np.pi * 120 * hum_t) + 0.5 * np.sign(np.sin(2 * np.pi * 240 * hum_t))
    place(out, 0.05, norm(hum) * attack(hum_t, 0.02) * decay(hum_t, 0.22), 0.25)
    place(out, 0.05, crackle(0.5, 90), 0.8)
    return finish(room(out, 0.4, 0.2), 0.7, fade=0.05)


def drone_zap():
    length = 0.35
    out = np.zeros(int(length * SR))
    t = timeline(length)
    snap = band(noise(len(t)), 2000, 12000) * decay(t, 0.012)
    hum = np.sign(np.sin(2 * np.pi * 180 * t)) * decay(t, 0.09) * attack(t, 0.004)
    place(out, 0.0, norm(snap) + 0.35 * norm(band(hum, 150, 3000)))
    place(out, 0.01, crackle(0.25, 160, gain=(0.15, 0.45)), 0.9)
    return finish(room(out, 0.3, 0.15), 0.55, fade=0.04)


def drone_blast():
    length = 1.8
    out = np.zeros(int(length * SR))
    t = timeline(1.2)
    thump = np.sin(sweep(t, 150, 40, 0.1)) * decay(t, 0.25) * attack(t, 0.002)
    front = band(noise(len(t)), 300, 9000) * decay(t, 0.06)
    zap = np.sin(sweep(t, 2400, 300, 0.12)) * decay(t, 0.18)
    place(out, 0.0, norm(thump) + 0.8 * norm(front) + 0.35 * norm(zap))
    place(out, 0.01, crackle(0.9, 140, gain=(0.15, 0.5)), 0.9)
    fizz_t = timeline(1.2)
    fizz = band(noise(len(fizz_t)), 3000, 12000) * attack(fizz_t, 0.08) * decay(fizz_t, 0.45)
    place(out, 0.1, norm(fizz), 0.25)
    for _ in range(14):  # bits of drone landing
        when = base.RNG.uniform(0.25, 1.1)
        size = base.RNG.uniform(0.01, 0.03)
        clink = np.sin(2 * np.pi * base.RNG.uniform(1800, 4200) * timeline(size)) * decay(timeline(size), size / 3)
        place(out, when, clink, base.RNG.uniform(0.05, 0.15))
    return finish(room(out, 0.8, 0.35), 0.85, fade=0.3)


def supply_land():
    length = 1.0
    out = np.zeros(int(length * SR))
    t = timeline(0.5)
    thud = np.sin(sweep(t, 140, 55, 0.08)) * decay(t, 0.12) * attack(t, 0.002)
    knock = band(noise(len(t)), 200, 2200) * decay(t, 0.03)
    place(out, 0.0, norm(thud) + 0.7 * norm(knock))
    for i in range(4):  # the crate rattling as it settles
        when = 0.07 + i * 0.05 + base.RNG.uniform(0, 0.02)
        place(out, when, band(noise(int(0.03 * SR)), 300, 2500) * decay(timeline(0.03), 0.008), 0.35 / (i + 1))
    cloth_t = timeline(0.7)
    cloth = band(noise(len(cloth_t)), 600, 5000) * attack(cloth_t, 0.15) * decay(cloth_t, 0.25)
    place(out, 0.12, norm(cloth), 0.22)
    return finish(room(out, 0.5, 0.2), 0.75, fade=0.1)


def supply_boost():
    length = 0.9
    out = np.zeros(int(length * SR))
    for i, f in enumerate([523.25, 659.25, 783.99, 1046.5]):
        t = timeline(0.6)
        note = (np.sin(2 * np.pi * f * t) + 0.3 * np.sin(2 * np.pi * 2 * f * t)) * attack(t, 0.005) * decay(t, 0.22)
        place(out, i * 0.055, note, 0.5)
    shimmer_t = timeline(0.7)
    place(out, 0.05, band(noise(len(shimmer_t)), 5000, 12000) * decay(shimmer_t, 0.2), 0.08)
    return finish(room(out, 0.6, 0.3), 0.5, fade=0.15)


SOUNDS = {
    "DroneAudio/drone_launch": drone_launch,
    "DroneAudio/drone_latch": drone_latch,
    "DroneAudio/drone_zap": drone_zap,
    "DroneAudio/drone_blast": drone_blast,
    "SupplyAudio/supply_land": supply_land,
    "SupplyAudio/supply_boost": supply_boost,
}


def main():
    root = os.path.abspath(sys.argv[1] if len(sys.argv) > 1 else DEFAULT_ROOT)
    for name, make in SOUNDS.items():
        base.RNG = np.random.default_rng(zlib.crc32(name.encode()))
        path = os.path.join(root, name + ".wav")
        os.makedirs(os.path.dirname(path), exist_ok=True)
        write(path, make())
        print(path)


if __name__ == "__main__":
    main()
