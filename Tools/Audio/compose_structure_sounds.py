"""Synthesise the structure sounds for Guardian of Dawn (original, made entirely here).

Common to every structure:
    destroyed.wav     shattered by a storm or a lens: a boom, cracking and falling debris

One attack sound per structure that attacks (Fortifier and Sun Rod never fire):
    machine_gun, flame_thrower, mortar (rocket launch), net_launcher, cryo_aura,
    solvent_sprayer, heat_decoy, piercing_cannon (sniper shot)
and mortar_impact, the shell exploding where it lands.

    python Tools/Audio/compose_structure_sounds.py [output_dir]

The construction sounds (build_start, build_done) and Chain Tesla's chain_tesla are made from
recordings instead: see assemble_build_sounds.py and assemble_tesla_sound.py.

Default output: Assets/_Game/Audio/Structures (44.1 kHz, 16-bit stereo). Everything is seeded,
so a rebuild gives the same files.
"""

import os
import sys
import wave
import zlib

import numpy as np

SR = 44100
RNG = np.random.default_rng(1203)
DEFAULT_OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Game", "Audio", "Structures")


# ---------- building blocks ----------

def timeline(seconds):
    return np.arange(int(seconds * SR)) / SR


def noise(n):
    return RNG.standard_normal(n)


def band(x, low, high):
    """Zero-phase band-pass in the frequency domain (low or high may be None)."""
    spectrum = np.fft.rfft(x)
    freqs = np.maximum(np.fft.rfftfreq(len(x), 1.0 / SR), 1.0)
    gain = np.ones_like(freqs)
    if low is not None:
        gain *= 1.0 / np.sqrt(1.0 + (low / freqs) ** 4)
    if high is not None:
        gain *= 1.0 / np.sqrt(1.0 + (freqs / high) ** 4)
    return np.fft.irfft(spectrum * gain, len(x))


def sweep(t, start_hz, end_hz, time_constant):
    """Phase of a tone gliding exponentially from start_hz toward end_hz."""
    freq = end_hz + (start_hz - end_hz) * np.exp(-t / time_constant)
    return 2 * np.pi * np.cumsum(freq) / SR


def decay(t, seconds):
    return np.exp(-t / seconds)


def attack(t, seconds):
    return np.clip(t / max(seconds, 1e-4), 0.0, 1.0)


def place(buffer, start, signal, gain=1.0):
    i = int(start * SR)
    end = min(len(buffer), i + len(signal))
    buffer[i:end] += gain * signal[: end - i]


def norm(x):
    peak = np.max(np.abs(x))
    return x / peak if peak > 0 else x


def room(x, size=0.6, mix=0.25):
    """A short noise-burst room response per channel: turns mono into a little stereo space."""
    length = 0.25 + 0.9 * size
    t = timeline(length)
    out = []
    for _ in range(2):
        ir = noise(len(t)) * decay(t, 0.08 + 0.35 * size)
        ir[0] = 0.0
        ir /= np.sqrt(np.sum(ir ** 2))
        n = len(x) + len(t)
        wet = np.fft.irfft(np.fft.rfft(x, n) * np.fft.rfft(ir, n), n)[: len(x)]
        out.append(x + mix * wet)
    return np.vstack(out)


def finish(stereo, peak=0.85, fade=0.02):
    stereo = stereo - stereo.mean(axis=1, keepdims=True)
    n = min(stereo.shape[1], int(fade * SR))
    stereo[:, -n:] *= np.linspace(1.0, 0.0, n) ** 2
    return stereo / np.max(np.abs(stereo)) * peak


def thud(pitch=80.0, length=0.4):
    t = timeline(length)
    body = np.sin(sweep(t, pitch * 1.8, pitch, 0.03)) * decay(t, 0.09)
    knock = band(noise(len(t)), 200, 1500) * decay(t, 0.015)
    return norm(body + 0.5 * knock) * attack(t, 0.001)


# ---------- common ----------


def destroyed():
    length = 1.9
    out = np.zeros(int(length * SR))
    t = timeline(1.2)
    boom = np.sin(sweep(t, 120, 38, 0.12)) * decay(t, 0.45)
    place(out, 0.0, boom, 1.0)
    crack = band(noise(len(t)), 300, 6000) * decay(t, 0.07)
    place(out, 0.0, crack, 0.9)
    # Glassy shatter: many short high pings.
    for _ in range(22):
        p = RNG.uniform(1800, 5200)
        tt = timeline(0.12)
        ping = np.sin(2 * np.pi * p * tt) * decay(tt, RNG.uniform(0.01, 0.04))
        place(out, RNG.uniform(0.02, 0.35), ping, RNG.uniform(0.08, 0.22))
    # Debris falling and settling.
    for _ in range(18):
        when = 0.15 + RNG.exponential(0.35)
        if when > length - 0.3:
            continue
        place(out, when, thud(RNG.uniform(90, 260), 0.2), RNG.uniform(0.08, 0.3) * np.exp(-when / 0.8))
    rumble = band(noise(len(out)), 40, 300) * decay(timeline(length), 0.5)
    out += 0.5 * rumble / np.max(np.abs(rumble))
    return finish(room(out, 0.8, 0.4), 0.9, fade=0.3)


def wood_creak(length):
    """Timber settling: stick-slip pulses at an uneven, slowing rate through a woody band."""
    t = timeline(length)
    rate = 90 - 50 * t / length + 15 * np.sin(2 * np.pi * 9 * t)
    pulses = (np.sin(2 * np.pi * np.cumsum(rate) / SR) > 0.97).astype(float)
    creak = band(pulses + 0.05 * noise(len(t)), 300, 1600)
    return norm(creak) * np.sin(np.pi * t / length)


def mortar_impact():
    """The shell hitting the ground: a heavy blast, crackling, and dirt and debris raining down."""
    length = 1.9
    out = np.zeros(int(length * SR))
    t = timeline(1.4)
    boom = np.sin(sweep(t, 95, 30, 0.12)) * decay(t, 0.38)
    blast = band(noise(len(t)), 60, 5000) * decay(t, 0.07)
    crack = band(noise(len(t)), 1500, 9000) * decay(t, 0.02)
    place(out, 0.0, norm(boom) + 0.9 * norm(blast) + 0.35 * norm(crack))
    for _ in range(40):  # crackling right after the blast
        place(out, RNG.uniform(0.02, 0.5), band(noise(int(0.004 * SR)), 2000, 9000), RNG.uniform(0.04, 0.16))
    for _ in range(30):  # clods and grit falling back
        when = 0.25 + RNG.exponential(0.3)
        if when > length - 0.2:
            continue
        place(out, when, band(noise(int(0.02 * SR)), 300, 3000) * decay(timeline(0.02), 0.006), RNG.uniform(0.03, 0.12))
    rumble = band(noise(len(out)), 30, 250) * decay(timeline(length), 0.45)
    out += 0.45 * norm(rumble)
    return finish(room(out, 0.9, 0.45), 0.92, fade=0.3)


# ---------- attacks ----------

def machine_gun():
    t = timeline(0.16)
    crack = band(noise(len(t)), 900, 9000) * decay(t, 0.012)
    body = np.sin(sweep(t, 220, 90, 0.01)) * decay(t, 0.03)
    mech = band(noise(len(t)), 3000, 8000) * decay(np.clip(t - 0.045, 0, None), 0.004) * (t > 0.045)
    out = norm(1.0 * crack + 0.8 * body) + 0.15 * norm(mech)
    return finish(room(out * attack(t, 0.0005), 0.25, 0.2), 0.75, fade=0.01)


def flame_thrower():
    length = 1.0
    t = timeline(length)
    env = attack(t, 0.08) * decay(np.clip(t - 0.35, 0, None), 0.25)
    roar = band(noise(len(t)), 150, 1800) * env
    hiss = band(noise(len(t)), 2500, 9000) * env * 0.35
    flutter = 1.0 + 0.35 * np.sin(2 * np.pi * 13 * t)  # flames licking
    out = norm(roar * flutter + hiss)
    for _ in range(14):  # crackles
        place(out, RNG.uniform(0.05, 0.7), band(noise(int(0.008 * SR)), 2000, 8000), RNG.uniform(0.05, 0.18))
    return finish(room(out, 0.4, 0.2), 0.7, fade=0.1)


def mortar():
    """Launch: an ignition pop, then a rocket's roaring hiss that climbs and fades as it flies off."""
    length = 1.0
    t = timeline(length)
    pop = np.sin(sweep(t, 180, 70, 0.015)) * decay(t, 0.04) + 0.6 * band(noise(len(t)), 400, 5000) * decay(t, 0.01)
    env = attack(t, 0.03) * decay(np.clip(t - 0.12, 0, None), 0.3)
    roar = band(noise(len(t)), 120, 1400) * env
    # The exhaust hiss rises in pitch and thins out as the rocket climbs away.
    hiss = np.zeros(len(t))
    edges = np.linspace(0, len(t), 9).astype(int)
    for i in range(8):
        a, b = edges[i], edges[i + 1]
        lo = 1200 + 260 * i
        hiss[a:b] = band(noise(len(t)), lo, lo * 3.5)[a:b]
    hiss *= env
    out = norm(pop) + 0.8 * norm(roar) + 0.55 * norm(hiss)
    return finish(room(out, 0.45, 0.25), 0.8, fade=0.15)


def net_launcher():
    t = timeline(0.5)
    puff = band(noise(len(t)), 300, 3000) * attack(t, 0.002) * decay(t, 0.05)
    pop = np.sin(sweep(t, 260, 120, 0.02)) * decay(t, 0.04)
    swish_env = attack(np.clip(t - 0.06, 0, None), 0.12) * decay(np.clip(t - 0.12, 0, None), 0.12) * (t > 0.06)
    swish = band(noise(len(t)), 1200, 5000) * swish_env * (0.6 + 0.4 * np.sin(2 * np.pi * 22 * t))
    out = norm(puff) + 0.6 * norm(pop) + 0.45 * norm(swish)
    return finish(room(out, 0.3, 0.2), 0.7, fade=0.05)


def cryo_aura():
    """Arctic cold: a gust of howling polar wind, ice creaking and cracking, and frost crystallising."""
    length = 1.3
    t = timeline(length)
    n = len(t)
    env = attack(t, 0.18) * decay(np.clip(t - 0.55, 0, None), 0.3)
    # Howling wind: noise through a narrow band whose centre drifts, plus broad rushing air.
    howl = np.zeros(n)
    edges = np.linspace(0, n, 14).astype(int)
    centre = 520 + 260 * np.sin(np.linspace(0, np.pi, 13))
    for i in range(13):
        a, b = edges[i], edges[i + 1]
        howl[a:b] = band(noise(n), centre[i] * 0.85, centre[i] * 1.18)[a:b]
    howl = np.convolve(howl, np.ones(64) / 64, mode="same")
    rush = band(noise(n), 300, 3500)
    wind = (norm(howl) * 0.8 + 0.4 * norm(rush)) * env
    # Ice: a low creak, then sharp cracks.
    creak = np.zeros(n)
    place(creak, 0.15, wood_creak(0.4), 1.0)
    creak = band(creak, 150, 900)
    cracks = np.zeros(n)
    for when in (0.32, 0.47, 0.51, 0.78):
        tt = timeline(0.08)
        crack = band(noise(len(tt)), 800, 7000) * decay(tt, 0.012) + 0.6 * np.sin(sweep(tt, 900, 250, 0.01)) * decay(tt, 0.02)
        place(cracks, when, crack, RNG.uniform(0.6, 1.0))
    frost = np.zeros(n)
    count = int(300 * length)
    idx = RNG.integers(int(0.2 * SR), n, count)
    frost[idx] = RNG.uniform(-1, 1, count)
    frost = band(frost, 5000, 14000) * env
    out = wind + 0.45 * norm(creak) + 0.6 * norm(cracks) + 0.25 * norm(frost)
    return finish(room(out, 0.7, 0.3), 0.65, fade=0.2)


def solvent_sprayer():
    length = 0.8
    t = timeline(length)
    env = attack(t, 0.03) * decay(np.clip(t - 0.3, 0, None), 0.15)
    spray = band(noise(len(t)), 1500, 8000) * env
    out = norm(spray)
    for _ in range(10):  # liquid bubbles: short upward blips
        tt = timeline(0.05)
        blip = np.sin(sweep(tt, RNG.uniform(300, 500), RNG.uniform(900, 1400), 0.02)) * decay(tt, 0.015)
        place(out, RNG.uniform(0.05, 0.6), blip, RNG.uniform(0.15, 0.35))
    return finish(room(out, 0.35, 0.2), 0.6, fade=0.1)


def heat_decoy():
    length = 1.3
    t = timeline(length)
    env = attack(t, 0.25) * decay(np.clip(t - 0.5, 0, None), 0.3)
    hum = sum(g * np.sin(2 * np.pi * f * t) for f, g in ((98.0, 1.0), (147.0, 0.6), (196.0, 0.4), (294.0, 0.2)))
    hum *= 1.0 + 0.2 * np.sin(2 * np.pi * 3.5 * t)
    out = norm(hum) * env
    warmth = band(noise(len(t)), 200, 1200) * env
    out += 0.25 * norm(warmth)
    for _ in range(16):  # embers
        place(out, RNG.uniform(0.1, 1.0), band(noise(int(0.006 * SR)), 1500, 6000), RNG.uniform(0.04, 0.12))
    return finish(room(out, 0.5, 0.25), 0.6, fade=0.2)


def piercing_cannon():
    """A sniper shot: a supersonic crack and muzzle thump, a rolling echo, then the bolt worked back and forward."""
    length = 1.1
    out = np.zeros(int(length * SR))
    t = timeline(0.3)
    crack = band(noise(len(t)), 1500, 14000) * decay(t, 0.0035)
    nwave = np.zeros(len(t))
    w = int(0.0012 * SR)
    nwave[:w] = np.linspace(1.0, -1.0, w)  # the bullet's shock wave
    thump = np.sin(sweep(t, 160, 55, 0.01)) * decay(t, 0.05)
    blast = band(noise(len(t)), 150, 3000) * decay(t, 0.025)
    place(out, 0.0, norm(crack) + 0.8 * nwave + 0.9 * norm(thump) + 0.6 * norm(blast))
    # Rolling echo off the ground and far walls.
    tail_t = timeline(0.9)
    tail = band(noise(len(tail_t)), 120, 1800) * decay(tail_t, 0.22) * attack(tail_t, 0.02)
    place(out, 0.03, norm(tail), 0.35)
    for delay, gain in ((0.12, 0.22), (0.26, 0.12)):
        place(out, delay, band(noise(int(0.08 * SR)), 300, 2500) * decay(timeline(0.08), 0.02), gain)
    # Bolt action: two dry metal clacks.
    for when, gain in ((0.62, 0.28), (0.74, 0.34)):
        tt = timeline(0.05)
        clack = band(noise(len(tt)), 2500, 8000) * decay(tt, 0.004) + 0.5 * band(noise(len(tt)), 600, 2000) * decay(tt, 0.008)
        place(out, when, clack, gain)
    return finish(room(out, 0.5, 0.2), 0.9, fade=0.08)


SOUNDS = {
    "destroyed": destroyed,
    "machine_gun": machine_gun,
    "flame_thrower": flame_thrower,
    "mortar": mortar,
    "mortar_impact": mortar_impact,
    "net_launcher": net_launcher,
    "cryo_aura": cryo_aura,
    "solvent_sprayer": solvent_sprayer,
    "heat_decoy": heat_decoy,
    "piercing_cannon": piercing_cannon,
}


def write(path, stereo):
    pcm = np.clip(stereo.T * 32767.0, -32768, 32767).astype(np.int16)
    with wave.open(path, "wb") as f:
        f.setnchannels(2)
        f.setsampwidth(2)
        f.setframerate(SR)
        f.writeframes(pcm.tobytes())
    print(f"wrote {os.path.basename(path)}: {stereo.shape[1] / SR:.2f} s")


def main():
    out_dir = os.path.abspath(sys.argv[1] if len(sys.argv) > 1 else DEFAULT_OUT)
    os.makedirs(out_dir, exist_ok=True)
    global RNG
    for name, make in SOUNDS.items():
        RNG = np.random.default_rng(zlib.crc32(name.encode()))
        write(os.path.join(out_dir, name + ".wav"), make())


if __name__ == "__main__":
    main()
