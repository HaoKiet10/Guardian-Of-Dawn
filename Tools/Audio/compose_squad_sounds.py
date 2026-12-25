"""Synthesise the squad sounds for Guardian of Dawn (original, made entirely here).

    squad_shot.wav         a soldier's rifle shot: dry and short (every squad's ordinary shot)
    squad_strike.wav       a blow landing on a wax at close quarters: a whoosh into a heavy thud
    squad_repair.wav       two quiet wrench clicks, once each turn of the wrench while an engineer mends a tower
    squad_hold.wav         Giữ vững: shields locking into a wall, a low thunk and a rising shimmer
    squad_execute_a/b.wav  Kết liễu: one heavy "bùm" per shot; two takes so a burst 0.085 s apart
                           (ExecuteSkill.Gap) keeps every shot under Sfx's three-voices-per-clip limit
    squad_build.wav        Xây khẩn cấp: an upgrade cue, a soft lock and a rising C-E-G-C arpeggio with a shimmer

    python Tools/Audio/compose_squad_sounds.py [output_dir]

Default output: Assets/_Game/Audio/Squads/Resources/SquadAudio (loaded by SquadAudio with Resources.Load, so
no setup step is needed). 44.1 kHz, 16-bit stereo, seeded. The files are full scale; how loud each one plays
is set in SquadAudio.
"""

import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import compose_structure_sounds as base  # noqa: E402  (shared building blocks)

from compose_structure_sounds import SR, attack, band, decay, finish, norm, place, room, sweep, timeline, write  # noqa: E402

DEFAULT_OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Game", "Audio", "Squads", "Resources", "SquadAudio")

base.RNG = np.random.default_rng(2512)


def noise(n):
    return base.RNG.standard_normal(n)


def ring(t, freqs, seconds, amps=None):
    amps = amps or [1.0] * len(freqs)
    return sum(a * np.sin(2 * np.pi * f * t) * decay(t, seconds * (1.0 - 0.12 * i)) for i, (f, a) in enumerate(zip(freqs, amps)))


# 1 Hunter rifle: drier and sharper than the machine gun, a short tail.
def hunter_rifle():
    t = timeline(0.32)
    crack = band(noise(len(t)), 1500, 11000) * decay(t, 0.008)
    body = np.sin(sweep(t, 420, 110, 0.008)) * decay(t, 0.035)
    boom = band(noise(len(t)), 80, 600) * decay(t, 0.06)
    tail = band(noise(len(t)), 400, 3000) * decay(t, 0.12) * 0.12
    out = norm(1.0 * crack + 0.7 * body + 0.5 * boom) + tail
    return finish(room(out * attack(t, 0.0004), 0.35, 0.25), 0.8)


# 2 Warden blow: a blade whoosh into a heavy wet thud on wax.
def warden_strike():
    t = timeline(0.38)
    hit_at = 0.07
    swish = band(noise(len(t)), 1200, 5000) * np.exp(-((t - 0.04) / 0.025) ** 2) * 0.35
    th = t - hit_at
    on = th > 0
    thump = np.where(on, np.sin(sweep(np.clip(th, 0, None), 180, 70, 0.02)) * decay(np.clip(th, 0, None), 0.07), 0)
    slap = np.where(on, band(noise(len(t)), 300, 2500) * decay(np.clip(th, 0, None), 0.02), 0)
    clink = np.where(on, ring(np.clip(th, 0, None), [2350, 3710], 0.05, [0.12, 0.07]), 0)
    out = swish + norm(thump + 0.7 * slap) + clink
    return finish(room(out, 0.3, 0.2), 0.75)


# 3 Engineer repair: two light wrench clicks with a metallic ring.
def engineer_repair():
    t = timeline(0.55)
    out = np.zeros(len(t))
    for at, pitch in ((0.0, 1.0), (0.19, 1.07)):
        s = timeline(0.3)
        click = band(noise(len(s)), 2500, 7000) * decay(s, 0.003) * 0.6
        clank = ring(s, [1870 * pitch, 2960 * pitch, 4410 * pitch], 0.05, [0.5, 0.3, 0.12])
        ratchet = band(noise(len(s)), 3000, 7000) * (np.sin(2 * np.pi * 55 * s) > 0.6) * decay(s, 0.05) * 0.25
        place(out, at, norm(click + clank) + ratchet)
    return finish(room(band(out, None, 6000), 0.25, 0.2), 0.3)


# 4 Hold raised: shields locking into a wall, a low thunk and a rising shimmer.
def hold_raise():
    t = timeline(0.9)
    out = np.zeros(len(t))
    for i, at in enumerate((0.0, 0.06, 0.12)):
        s = timeline(0.4)
        thunk = np.sin(sweep(s, 150, 85, 0.03)) * decay(s, 0.09) + band(noise(len(s)), 300, 2000) * decay(s, 0.015) * 0.6
        place(out, at, norm(thunk), 0.8 - 0.15 * i)
    shimmer = sum(np.sin(2 * np.pi * f * t) for f in (660, 990, 1320)) * attack(t, 0.25) * decay(t, 0.3) * 0.12
    out += shimmer
    return finish(room(out, 0.5, 0.3), 0.8)


# 6 Execute: one heavy "bùm" per shot, deeper and fuller than the rifle, no echo.
def execute_shot():
    t = timeline(0.3)
    crack = band(noise(len(t)), 900, 10000) * decay(t, 0.007)
    body = np.sin(sweep(t, 260, 60, 0.018)) * decay(t, 0.09)
    boom = band(noise(len(t)), 40, 350) * decay(t, 0.11)
    out = norm(0.8 * crack + 1.0 * body + 0.9 * boom)
    return finish(room(out * attack(t, 0.0004), 0.35, 0.2), 0.85)


# 7 Emergency build: an upgrade cue. A soft mechanical lock, then a bright rising arpeggio with a shimmer.
def emergency_build():
    t = timeline(1.3)
    out = np.zeros(len(t))
    c = timeline(0.25)
    lock = band(noise(len(c)), 1500, 6000) * decay(c, 0.01) * 0.5 + ring(c, [880, 1320], 0.06, [0.3, 0.2])
    place(out, 0.0, norm(lock), 0.45)
    notes = [523.25, 659.25, 783.99, 1046.5]  # C E G C, rising
    for i, f in enumerate(notes):
        s = timeline(0.7)
        tone = sum(a * np.sin(2 * np.pi * f * h * s) for h, a in ((1, 1.0), (2, 0.35), (3, 0.12)))
        place(out, 0.12 + i * 0.09, tone * attack(s, 0.005) * decay(s, 0.25 + 0.08 * i), 0.32)
    sh = timeline(0.9)
    shimmer = sum(np.sin(2 * np.pi * f * sh) for f in (2093.0, 2637.0, 3136.0)) * (0.6 + 0.4 * np.sin(2 * np.pi * 14 * sh))
    place(out, 0.4, shimmer * attack(sh, 0.08) * decay(sh, 0.3), 0.08)
    sweep_up = band(noise(len(t)), 2000, 9000) * attack(t, 0.35) * decay(t, 0.25) * 0.08
    out += sweep_up
    return finish(room(out, 0.55, 0.3), 0.7)


SOUNDS = [
    ("squad_shot", hunter_rifle),
    ("squad_strike", warden_strike),
    ("squad_repair", engineer_repair),
    ("squad_hold", hold_raise),
    ("squad_execute_a", execute_shot),
    ("squad_execute_b", execute_shot),  # the RNG has moved on: a second take of the same shot
    ("squad_build", emergency_build),
]


def main():
    out_dir = sys.argv[1] if len(sys.argv) > 1 else DEFAULT_OUT
    os.makedirs(out_dir, exist_ok=True)
    for name, make in SOUNDS:
        write(os.path.join(out_dir, name + ".wav"), make())


if __name__ == "__main__":
    main()
