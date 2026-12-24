"""Assemble the gate-transition sounds from recorded CC0 samples (see Tools/Audio/samples/README.md).

Timed to Tools/LoadingVideo/make_gate_transition.py:

    gate_close.wav         gates roll in (0.55 s), heavy steel slam with a ringing tail
    gate_lock.wav          gear ring ratchets round, two bolts clunk home
    gate_loading_loop.wav  seamless 2.4 s low hum that swells with the emblem glow (2 pulses of 1.2 s)
    gate_open.wav          unlatch, pressure hiss, gates roll apart
    gate_transition_full.wav  the whole preview timeline, also muxed into gate_transition_preview.mp4

    python Tools/Audio/assemble_gate_sounds.py

Needs ffmpeg on PATH. Output: design/assets/transition/sfx/.
"""

import os
import subprocess
import wave

import numpy as np

SR = 44100
HERE = os.path.dirname(os.path.abspath(__file__))
SAMPLES = os.path.join(HERE, "samples")
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
OUT = os.path.join(ROOT, "design", "assets", "transition", "sfx")
VIDEO = os.path.join(ROOT, "design", "assets", "transition", "gate_transition_preview.mp4")

# Timeline of the preview video (seconds), same names as make_gate_transition.py.
T_CLOSE0, T_CLOSE1 = 0.6, 1.15
T_LOCK0, T_LOCK1 = 1.35, 1.85
BOLT_TIMES = (1.47, 1.67)
T_GLOW0 = 1.85
T_UNLOCK0 = 3.55
T_OPEN0, T_OPEN1 = 4.0, 4.75
T_END = 5.6
GLOW_PERIOD = 1.2
LOOP_LEN = 2 * GLOW_PERIOD

rng = np.random.default_rng(5)


# ------------------------------------------------------------------ helpers
def load(name):
    raw = subprocess.run(
        ["ffmpeg", "-v", "error", "-i", os.path.join(SAMPLES, name), "-f", "s16le", "-ac", "1", "-ar", str(SR), "-"],
        check=True, capture_output=True,
    ).stdout
    return np.frombuffer(raw, np.int16).astype(float) / 32768.0


def pitch(x, ratio):
    """Resample: ratio < 1 lowers pitch and lengthens (bigger, heavier object)."""
    n = int(len(x) / ratio)
    return np.interp(np.arange(n) * ratio, np.arange(len(x)), x)


def lowpass(x, hz):
    a = np.exp(-2 * np.pi * hz / SR)
    y = np.empty_like(x)
    acc = 0.0
    for i, v in enumerate(x):  # one-pole, run twice for 12 dB/oct
        acc = (1 - a) * v + a * acc
        y[i] = acc
    acc = 0.0
    for i, v in enumerate(y):
        acc = (1 - a) * v + a * acc
        y[i] = acc
    return y


def highpass(x, hz):
    return x - lowpass(x, hz)


def trim(x, thresh=0.02):
    idx = np.nonzero(np.abs(x) > thresh * np.abs(x).max())[0]
    return x[idx[0]:] if len(idx) else x


def fade(x, fin=0.005, fout=0.05):
    x = x.copy()
    a, b = int(fin * SR), int(fout * SR)
    if a:
        x[:a] *= np.linspace(0, 1, a)
    if b:
        x[-b:] *= np.linspace(1, 0, b)
    return x


def norm(x, peak=1.0):
    return x / (np.abs(x).max() + 1e-9) * peak


def place(buf, t, sig, gain):
    i = int(t * SR)
    if i < 0:
        sig, i = sig[-i:], 0
    end = min(len(buf), i + len(sig))
    buf[i:end] += gain * sig[: end - i]


def env_exp(n, tau):
    return np.exp(-np.arange(n) / SR / tau)


# ------------------------------------------------------------------ synth layers
def sub_boom(dur=0.9, f0=62, f1=38):
    """Low body for the slam: a falling sine thump."""
    n = int(dur * SR)
    t = np.arange(n) / SR
    f = f1 + (f0 - f1) * np.exp(-t / 0.08)
    ph = 2 * np.pi * np.cumsum(f) / SR
    return np.sin(ph) * env_exp(n, 0.22) * np.minimum(1, t / 0.004)


def whoosh(dur, lo=180, hi=1400, rise=True):
    """Filtered noise sweep for the gates rushing through the air."""
    n = int(dur * SR)
    noise = rng.standard_normal(n)
    out = np.zeros(n)
    blocks = 24
    for k in range(blocks):
        a, b = k * n // blocks, (k + 1) * n // blocks
        x = k / (blocks - 1)
        hz = lo + (hi - lo) * (x if rise else 1 - x)
        seg = lowpass(noise[max(0, a - 2000):b], hz)[-(b - a):]
        out[a:b] = seg
    shape = (np.linspace(0, 1, n) ** 2.2) if rise else (np.linspace(1, 0, n) ** 1.5)
    return norm(out) * shape


def hiss(dur=0.7):
    n = int(dur * SR)
    x = highpass(rng.standard_normal(n), 2500)
    t = np.arange(n) / SR
    return norm(x) * np.minimum(1, t / 0.02) * env_exp(n, 0.25)


def hum(n, period=GLOW_PERIOD):
    """Warm low drone that swells in time with the emblem glow (seamless over LOOP_LEN)."""
    t = np.arange(n) / SR
    base = 55.0
    tone = (np.sin(2 * np.pi * base * t) + 0.5 * np.sin(2 * np.pi * base * 2 * t)
            + 0.22 * np.sin(2 * np.pi * base * 3 * t + 0.4) + 0.1 * np.sin(2 * np.pi * base * 5 * t))
    swell = 0.65 + 0.35 * np.sin(2 * np.pi * t / period)  # same curve as the glow pulse
    return tone * swell


# ------------------------------------------------------------------ sounds
def build():
    slam = trim(load("metal_slam_rubberduck.ogg"))
    thud = trim(load("metal_thud_bmaczero.wav"))
    bong = trim(load("metal_bong_bmaczero.wav"))
    rolling = load("rolling_rubberduck.ogg")
    mech = trim(load("mechanical_bmaczero.wav"))
    clank = trim(load("clank_bmaczero.wav"))
    lclunk = trim(load("lightclunk_bmaczero.wav"))
    latch = trim(load("metalLatch.ogg"))
    unlock = load("lock_open_rubberduck.ogg")
    iron = load("iron_door_themightyglider.ogg")
    amb = load("ambient_hum_rubberduck.ogg")

    full = np.zeros(int(T_END * SR) + SR)

    # -- close: rolling rumble + rising whoosh into the slam
    roll_len = T_CLOSE1 - T_CLOSE0 + 0.05
    roll = np.tile(pitch(rolling, 0.7), 3)[: int(roll_len * SR)]
    roll = fade(lowpass(roll, 900), 0.08, 0.03) * np.linspace(0.4, 1, len(roll))
    place(full, T_CLOSE0, norm(roll), 0.35)
    place(full, T_CLOSE0, whoosh(roll_len, 160, 1600), 0.28)

    big_slam = norm(pitch(slam, 0.72))
    place(full, T_CLOSE1, big_slam, 0.85)
    place(full, T_CLOSE1, norm(pitch(thud, 0.6)), 0.6)
    place(full, T_CLOSE1, norm(sub_boom()), 0.75)
    tail = norm(lowpass(pitch(bong, 0.55), 2200)) * env_exp(len(pitch(bong, 0.55)), 0.6)
    place(full, T_CLOSE1 + 0.02, fade(tail, 0.01, 0.4), 0.22)
    place(full, T_CLOSE1 + 0.03, norm(pitch(latch, 0.9)), 0.18)  # debris tick

    # -- lock: ring ratchet + two bolts
    ratchet = norm(pitch(mech, 0.85))
    place(full, T_LOCK0 - 0.05, fade(ratchet, 0.005, 0.08), 0.45)
    for k, bt in enumerate(BOLT_TIMES):
        c = norm(pitch(clank, 0.78 - k * 0.05))
        place(full, bt - 0.02, c, 0.62)
        place(full, bt - 0.02, norm(sub_boom(0.35, 90, 55)), 0.35)
        place(full, bt + 0.06, norm(pitch(lclunk, 0.8)), 0.25)

    # -- loading loop: hum + filtered ambience, seamless over LOOP_LEN
    n = int(LOOP_LEN * SR)
    xf = int(0.3 * SR)
    seg = lowpass(amb[int(1.0 * SR): int(1.0 * SR) + n + xf], 700)
    seg = norm(seg)
    loop_amb = seg[:n].copy()
    loop_amb[:xf] = seg[:xf] * np.linspace(0, 1, xf) + seg[n:n + xf] * np.linspace(1, 0, xf)
    loop = norm(hum(n)) * 0.6 + loop_amb * 0.4
    loop = norm(loop, 0.5)
    hold = T_UNLOCK0 + 0.25 - T_GLOW0
    hold_sig = np.tile(loop, int(hold / LOOP_LEN) + 2)[: int(hold * SR)]
    hold_sig[: int(0.3 * SR)] *= np.linspace(0, 1, int(0.3 * SR))
    hold_sig[-int(0.35 * SR):] *= np.linspace(1, 0, int(0.35 * SR))
    place(full, T_GLOW0, hold_sig, 0.55)

    # -- unlock + open
    pk = np.abs(unlock).argmax() / SR
    place(full, T_UNLOCK0 + 0.08 - pk, norm(pitch(unlock, 0.85)), 0.5)
    place(full, T_UNLOCK0 + 0.3, norm(pitch(latch, 0.75)), 0.35)
    place(full, T_OPEN0 - 0.05, hiss(0.75), 0.22)
    ipk = np.abs(iron).argmax() / SR
    place(full, T_OPEN0 + 0.05 - ipk, norm(lowpass(pitch(iron, 0.7), 3000)), 0.4)
    open_len = T_OPEN1 - T_OPEN0 + 0.35
    roll2 = np.tile(pitch(rolling, 0.65), 4)[: int(open_len * SR)]
    roll2 = fade(lowpass(roll2, 800), 0.1, 0.3)
    place(full, T_OPEN0, norm(roll2), 0.32)
    place(full, T_OPEN0 + 0.05, whoosh(open_len - 0.05, 1500, 200, rise=False), 0.22)
    place(full, T_OPEN1 - 0.05, norm(sub_boom(0.5, 70, 45)), 0.3)  # gates hit their stops off-screen

    full = full[: int(T_END * SR)]
    full = fade(full, 0.0, 0.3)

    def cut(a, b):
        return fade(full[int(a * SR): int(b * SR)].copy(), 0.0, 0.06)

    clips = {
        "gate_close": cut(T_CLOSE0 - 0.02, T_LOCK0 - 0.07),
        "gate_lock": cut(T_LOCK0 - 0.07, T_GLOW0 + 0.05),
        "gate_loading_loop": loop * 0.55,
        "gate_open": cut(T_UNLOCK0, T_END),
        "gate_transition_full": full,
    }
    return clips


def write_wav(path, mono, width=0.004):
    peak = np.abs(mono).max()
    if peak > 0.97:
        mono = mono / peak * 0.97
    d = int(width * SR)
    right = np.concatenate([np.zeros(d), mono[:-d]])
    st = np.vstack([mono, 0.92 * mono + 0.08 * right]).T
    data = (np.clip(st, -1, 1) * 32767).astype("<i2").tobytes()
    with wave.open(path, "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data)


def main():
    os.makedirs(OUT, exist_ok=True)
    clips = build()
    for name, sig in clips.items():
        write_wav(os.path.join(OUT, name + ".wav"), sig)
        print(f"{name}.wav  {len(sig) / SR:.2f}s  peak {20 * np.log10(np.abs(sig).max() + 1e-9):.1f} dBFS")
    if os.path.exists(VIDEO):  # put the soundtrack on the preview video
        tmp = VIDEO.replace(".mp4", "_tmp.mp4")
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", VIDEO, "-i", os.path.join(OUT, "gate_transition_full.wav"),
                        "-map", "0:v:0", "-map", "1:a:0", "-c:v", "copy", "-c:a", "aac", "-b:a", "192k",
                        "-shortest", tmp], check=True)
        os.replace(tmp, VIDEO)
        print("muxed ->", VIDEO)


if __name__ == "__main__":
    main()
