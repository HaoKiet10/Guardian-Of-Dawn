#!/usr/bin/env python3
"""Synthesizes every sound of Guardian of Dawn (music, stingers, SFX) as 44.1 kHz 16-bit WAV.

No samples, no downloads: everything is built from sines, noise and envelopes with numpy, with a
fixed seed so every run writes the same bytes. Output goes straight to
Assets/_Game/Audio/Resources/Audio/, where AudioDirector loads it with Resources.Load.

Music loops are rendered into a circular buffer exactly one loop long: notes and reverb tails that
run past the end wrap around into the start, and every filter/reverb is a circular FFT operation,
so the loop seam is seamless by construction (the tail is folded into the head).

    python3 Tools/AudioGen/gen_audio.py            # everything
    python3 Tools/AudioGen/gen_audio.py sfx_gun    # only clips whose name contains "sfx_gun"
"""
import functools
import os
import sys
import wave

import numpy as np

SR = 44100
SEED = 1995
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "Assets", "_Game", "Audio", "Resources", "Audio")

TAU = 2.0 * np.pi


# ---------------------------------------------------------------- basics

def secs(s):
    return int(round(s * SR))


def tt(n):
    return np.arange(n) / SR


def rng_for(*key):
    # One generator per named thing, so changing one sound never reshuffles another.
    h = SEED
    for k in key:
        for ch in str(k):
            h = (h * 131 + ord(ch)) % (2 ** 31)
    return np.random.default_rng(h)


def noise(n, *key):
    return rng_for("noise", n, *key).standard_normal(n)


def mtof(m):
    return 440.0 * 2.0 ** ((m - 69) / 12.0)


def fft_filter(x, lo=None, hi=None, order=2, circular=False):
    """Zero-phase Butterworth-shaped band filter. circular=True keeps a loop seamless."""
    n = x.shape[-1]
    N = n if circular else n + secs(0.08)
    X = np.fft.rfft(x, N)
    f = np.fft.rfftfreq(N, 1.0 / SR)
    H = np.ones_like(f)
    if hi:
        H *= 1.0 / np.sqrt(1.0 + (f / hi) ** (2 * order))
    if lo:
        H *= 1.0 / np.sqrt(1.0 + (lo / np.maximum(f, 1e-3)) ** (2 * order))
    return np.fft.irfft(X * H, N)[..., :n]


def swept_lp(x, f0, f1, tau):
    """Lowpass whose cutoff glides from f0 to f1 (time constant tau): crossfades filtered copies."""
    cuts = np.geomspace(f0, f1, 8)
    versions = [fft_filter(x, hi=c) for c in cuts]
    p = (1.0 - np.exp(-tt(len(x)) / tau)) * (len(cuts) - 1)
    out = np.zeros_like(x)
    for i, v in enumerate(versions):
        w = np.clip(1.0 - np.abs(p - i), 0.0, 1.0)
        out += w * v
    return out


def norm(x, peak=1.0):
    m = np.max(np.abs(x))
    return x * (peak / m) if m > 0 else x


def fade(x, ms=5.0, out_ms=None):
    x = x.copy()
    n_in = min(secs(ms / 1000.0), x.shape[-1] // 2)
    n_out = min(secs((out_ms if out_ms else ms) / 1000.0), x.shape[-1] // 2)
    x[..., :n_in] *= np.sin(np.linspace(0, np.pi / 2, n_in)) ** 2
    x[..., -n_out:] *= np.cos(np.linspace(0, np.pi / 2, n_out)) ** 2
    return x


def adsr(n, a, d, s, off, r):
    t = tt(n)
    a = max(a, 1e-4)
    e = np.interp(t, [0, a, a + d], [0, 1, s])
    v = float(np.interp(off, [0, a, a + d], [0, 1, s]))
    rel = t >= off
    e[rel] = v * np.clip(1.0 - (t[rel] - off) / max(r, 1e-4), 0.0, 1.0)
    return e


def sine_sweep(f_of_t):
    return np.sin(TAU * np.cumsum(f_of_t) / SR)


def cached(fn):
    # Notes repeat a lot (ostinatos); render each distinct one once. Arrays are read-only so a mix
    # can never change a cached note by accident.
    @functools.lru_cache(maxsize=None)
    def wrap(*args, **kwargs):
        y = fn(*args, **kwargs)
        y.flags.writeable = False
        return y
    return wrap


def harmonic_osc(f, n, amp, maxf=9000.0, kmax=60, vib=0.0, vib_rate=5.0, bend=None, key=()):
    """Band-limited additive oscillator. amp(k, t) gives each harmonic's level (scalar or array)."""
    t = tt(n)
    inst = np.full(n, float(f))
    if vib:
        inst *= 1.0 + vib * np.sin(TAU * vib_rate * t)
    if bend is not None:
        inst *= bend
    phase = TAU * np.cumsum(inst) / SR
    K = int(max(1, min(kmax, min(maxf, SR * 0.45) // f)))
    phases = rng_for("ph", f, *key).uniform(0, TAU, K + 1)
    out = np.zeros(n)
    for k in range(1, K + 1):
        out += amp(k, t) * np.sin(k * phase + phases[k])
    return out


# ---------------------------------------------------------------- instruments

@cached
def pluck(f, dur, bright=1.0, decay=0.35):
    n = secs(dur + 0.04)
    y = harmonic_osc(f, n, lambda k, t: (1.0 / k) * np.exp(-t * (1.0 / decay + (k - 1) * 6.0 / bright)), maxf=8000)
    t = tt(n)
    y *= np.clip((dur + 0.03 - t) / 0.03, 0, 1) * np.clip(t / 0.002, 0, 1)
    return y


@cached
def dist_bass(f, dur):
    # The boss ostinato: a growling saw, driven into tanh and darkened.
    n = secs(dur + 0.04)
    t = tt(n)
    y = harmonic_osc(f, n, lambda k, t: 1.0 / k, maxf=5000)
    y = np.tanh(2.5 * y * np.exp(-t / 0.4))
    y = fft_filter(y, hi=1400)
    y *= np.clip((dur + 0.03 - t) / 0.03, 0, 1) * np.clip(t / 0.003, 0, 1)
    return y


@cached
def brass(f, dur, attack=0.05, bright=6.0, vib=0.004, bend=0.0, rel=0.18):
    n = secs(dur + rel)
    t = tt(n)
    env = adsr(n, attack, 0.15, 0.78, dur, rel)
    benv = np.clip(t / attack, 0, 1) * (0.65 + 0.35 * np.exp(-np.maximum(t - attack, 0) / 0.25))
    c = 0.6 + bright * benv * env
    bend_curve = 2.0 ** (-bend / 12.0 * np.exp(-t / 0.09)) if bend else None
    y = harmonic_osc(f, n, lambda k, t: np.exp(-(k - 1) / c) / k ** 0.4, maxf=7000, vib=vib, vib_rate=5.3,
                     bend=bend_curve, key=("brass", dur))
    y = np.tanh(1.4 * norm(y)) * env
    breath = fft_filter(noise(n, "breath", f), lo=800, hi=3000) * benv * env * 0.04
    return y + breath


def horn(f, dur, bend=2.0):
    # War horn: a brass voice an octave down doubled, bent up into the note, slightly detuned.
    a = brass(f, dur, attack=0.18, bright=4.5, vib=0.006, bend=bend, rel=0.4)
    b = brass(f * 0.5 * 1.003, dur, attack=0.22, bright=3.0, vib=0.005, bend=bend, rel=0.45)
    c = brass(f * 0.997, dur, attack=0.2, bright=4.0, vib=0.007, bend=bend, rel=0.4)
    n = max(len(a), len(b), len(c))
    out = np.zeros(n)
    out[:len(a)] += a
    out[:len(b)] += 0.8 * b
    out[:len(c)] += 0.6 * c
    return out


@cached
def pad(freqs, dur, cutoff=1200.0, attack=0.6, release=1.5, detune=9.0, voices=3, key="pad"):
    n = secs(dur + release)
    y = np.zeros(n)
    for f in freqs:
        for d in np.linspace(-detune, detune, voices):
            fd = f * 2.0 ** (d / 1200.0)
            y += harmonic_osc(fd, n, lambda k, t: 1.0 / k, maxf=cutoff * 2.5, key=(key, d))
    y = fft_filter(y, hi=cutoff)
    return y * adsr(n, attack, 0.6, 0.85, dur, release)


@cached
def choir(f, dur, attack=1.0, release=2.0, vowel="a"):
    formants = {"a": [(730, 90, 1.0), (1090, 110, 0.5), (2440, 160, 0.25)],
                "o": [(570, 80, 1.0), (840, 100, 0.45), (2410, 160, 0.15)],
                "u": [(300, 70, 1.0), (870, 100, 0.3), (2240, 150, 0.1)]}[vowel]
    n = secs(dur + release)
    y = np.zeros(n)
    for i, d in enumerate((-7.0, 0.0, 6.0)):
        fd = f * 2.0 ** (d / 1200.0)
        lv = {}
        for k in range(1, int(5000 // fd) + 1):
            hk = k * fd
            lv[k] = (1.0 / np.sqrt(k)) * (0.08 + sum(g * np.exp(-((hk - F) / bw) ** 2) for F, bw, g in formants))
        y += harmonic_osc(fd, n, lambda k, t: lv[k], maxf=5000, vib=0.005, vib_rate=4.6 + 0.4 * i, key=("choir", i))
    return y * adsr(n, attack, 0.5, 0.9, dur, release)


@cached
def bell(f, dur, bright=1.0):
    n = secs(dur)
    t = tt(n)
    ratios = [1.0, 2.0, 2.76, 4.07, 5.4, 6.8]
    amps = [1.0, 0.55, 0.38 * bright, 0.25 * bright, 0.15 * bright, 0.08 * bright]
    y = np.zeros(n)
    for i, (r, a) in enumerate(zip(ratios, amps)):
        if f * r > SR * 0.45:
            continue
        y += a * np.sin(TAU * f * r * t + i) * np.exp(-t / (dur / (1.0 + 1.3 * i) * 0.45))
    y += 0.15 * fft_filter(noise(n, "bellhit", f), lo=3000) * np.exp(-t / 0.004)
    return y * np.clip(t / 0.001, 0, 1)


@cached
def kick(hard=1.0):
    n = secs(0.55)
    t = tt(n)
    body = sine_sweep(42 + 120 * hard * np.exp(-t / 0.035)) * np.exp(-t / (0.22 + 0.08 * hard))
    click = fft_filter(noise(n, "kick"), lo=1500) * np.exp(-t / 0.003) * 0.3
    return np.tanh(1.5 * (body + click))


@cached
def snare(tone=185.0):
    n = secs(0.4)
    t = tt(n)
    body = (np.sin(TAU * tone * t) + 0.5 * np.sin(TAU * tone * 1.78 * t)) * np.exp(-t / 0.05)
    rattle = fft_filter(noise(n, "snare", tone), lo=1200, hi=9000) * np.exp(-t / 0.11)
    return 0.6 * body + 1.2 * rattle


@cached
def hat(open_=False):
    n = secs(0.35 if open_ else 0.08)
    t = tt(n)
    return fft_filter(noise(n, "hat", open_), lo=7000, order=3) * np.exp(-t / (0.11 if open_ else 0.018))


@cached
def tom(f):
    n = secs(0.5)
    t = tt(n)
    body = sine_sweep(f * (1.0 + 0.6 * np.exp(-t / 0.03))) * np.exp(-t / 0.22)
    skin = fft_filter(noise(n, "tom", f), hi=1800) * np.exp(-t / 0.02) * 0.4
    return body + skin


@cached
def timpani(f, tau=1.6):
    n = secs(tau * 2.2)
    t = tt(n)
    ratios = [1.0, 1.504, 1.742, 2.0, 2.245, 2.494]
    amps = [1.0, 0.55, 0.35, 0.28, 0.16, 0.1]
    drop = 1.0 + 0.025 * np.exp(-t / 0.12)
    y = np.zeros(n)
    for i, (r, a) in enumerate(zip(ratios, amps)):
        y += a * sine_sweep(f * r * drop) * np.exp(-t / (tau / (1.0 + 0.7 * i)))
    mallet = fft_filter(noise(n, "timp", f), hi=900) * np.exp(-t / 0.025) * 0.6
    return (y + mallet) * np.clip(t / 0.002, 0, 1)


@cached
def boom(depth=1.0, tau=1.6):
    # Cinematic low hit: sub drop, a timpani and a dark noise body.
    n = secs(tau * 2.5)
    t = tt(n)
    sub = sine_sweep(32 + 70 * np.exp(-t / 0.09)) * np.exp(-t / (tau * 0.6))
    body = fft_filter(noise(n, "boom", depth), hi=260) * np.exp(-t / (tau * 0.35)) * 0.9
    ti = np.zeros(n)
    tp = timpani(55.0, tau)
    ti[:min(n, len(tp))] = tp[:n]
    return np.tanh(1.3 * (depth * sub + body + 0.5 * ti))


@cached
def crash(tau=1.4):
    n = secs(tau * 2.4)
    t = tt(n)
    y = fft_filter(noise(n, "crash", tau), lo=3500, hi=14000) * np.exp(-t / tau)
    for i, f in enumerate((3340, 4720, 5980, 7110)):
        y += 0.15 * np.sin(TAU * f * t + i) * np.exp(-t / (tau * 0.6))
    return y * np.clip(t / 0.002, 0, 1)


@cached
def cymbal_swell(dur):
    n = secs(dur)
    t = tt(n)
    return fft_filter(noise(n, "swell", dur), lo=3000, hi=12000) * (t / dur) ** 3


@cached
def tick(high=True):
    n = secs(0.06)
    t = tt(n)
    f = 2500.0 if high else 1850.0
    return (np.sin(TAU * f * t) * np.exp(-t / 0.006) + 0.6 * fft_filter(noise(n, "tick", high), lo=2500) * np.exp(-t / 0.002))


@cached
def heartbeat():
    n = secs(0.6)
    t = tt(n)
    lub = sine_sweep(58 + 25 * np.exp(-t / 0.02)) * np.exp(-t / 0.07)
    t2 = np.maximum(t - 0.2, 0)
    dub = sine_sweep(50 + 20 * np.exp(-t2 / 0.02)) * np.exp(-t2 / 0.06) * (t >= 0.2) * 0.7
    return fft_filter(lub + dub, hi=180)


def qf(f, L):
    """Frequency rounded so it completes whole cycles in a loop of L seconds (no click at the seam)."""
    return max(1, round(f * L)) / L


def drone(f, L, cutoff=300.0, lfo_cycles=2, depth=0.35, key="drone"):
    n = secs(L)
    Lr = n / SR
    t = tt(n)
    f = qf(f, Lr)
    y = np.sin(TAU * f * t) + 0.5 * np.sin(TAU * qf(f * 1.0035, Lr) * t)
    saw = np.zeros(n)
    for k in range(1, int(cutoff * 3 // f) + 1):
        saw += np.sin(TAU * k * f * t + k) / k
    y += 0.6 * fft_filter(saw, hi=cutoff, circular=True)
    lfo = 1.0 - depth * 0.5 * (1.0 - np.cos(TAU * lfo_cycles * t / Lr))
    return y * lfo


def wind(L, lo=150.0, hi=900.0, cycles=3, key="wind"):
    n = secs(L)
    Lr = n / SR
    t = tt(n)
    w = fft_filter(np.cumsum(noise(n, key)) * 0.02 + noise(n, key, 2) * 0.3, lo=lo, hi=hi, circular=True)
    lfo = 0.55 + 0.45 * np.sin(TAU * cycles * t / Lr) * np.sin(TAU * (cycles + 2) * t / Lr + 1.0)
    return norm(w) * lfo


# ---------------------------------------------------------------- mixing

def make_ir(T, key, channels=2):
    n = secs(T * 1.1)
    t = tt(n)
    irs = []
    for c in range(channels):
        nz = noise(n, "ir", key, c)
        bright = fft_filter(nz, hi=7000)
        dark = fft_filter(nz, hi=1600)
        w = np.exp(-t / 0.25)
        ir = (w * bright + (1 - w) * dark) * np.exp(-6.9 * t / T)
        ir[:secs(0.018)] = 0.0  # pre-delay
        r = rng_for("er", key, c)
        for _ in range(8):  # early reflections
            ir[secs(r.uniform(0.008, 0.06))] += r.uniform(0.3, 0.8) * r.choice([-1, 1]) * np.max(np.abs(ir))
        irs.append(ir / np.sqrt(np.sum(ir ** 2)))
    return irs


class Mix:
    def __init__(self, seconds, loop):
        self.loop = loop
        self.n = secs(seconds)
        self.dry = np.zeros((2, self.n))
        self.rev = np.zeros(self.n)
        self.dly = np.zeros(self.n)

    def _write(self, buf, sig, start):
        L = sig.shape[-1]
        if not self.loop:
            end = min(self.n, start + L)
            if end > start:
                buf[..., start:end] += sig[..., :end - start]
            return
        pos = start % self.n
        i = 0
        while i < L:
            k = min(L - i, self.n - pos)
            buf[..., pos:pos + k] += sig[..., i:i + k]
            i += k
            pos = 0

    def add(self, sig, at, gain=1.0, pan=0.0, rev=0.0, dly=0.0):
        start = secs(at)
        a = (pan + 1.0) * np.pi / 4.0
        self._write(self.dry, np.vstack([sig * gain * np.cos(a), sig * gain * np.sin(a)]), start)
        if rev:
            self._write(self.rev, sig * gain * rev, start)
        if dly:
            self._write(self.dly, sig * gain * dly, start)

    def _shift(self, x, d):
        if self.loop:
            return np.roll(x, d)
        y = np.zeros_like(x)
        y[d:] = x[:-d]
        return y

    def _conv(self, x, ir):
        if self.loop:
            assert len(ir) < self.n
            return np.fft.irfft(np.fft.rfft(x) * np.fft.rfft(ir, self.n), self.n)
        N = self.n + len(ir)
        return np.fft.irfft(np.fft.rfft(x, N) * np.fft.rfft(ir, N), N)[:self.n]

    def render(self, rev_gain=0.35, rev_time=2.6, dly_time=None, dly_fb=0.38, drive=1.6, peak=0.89, key="mix"):
        out = self.dry.copy()
        rev = self.rev.copy()
        if dly_time and np.any(self.dly):
            d = secs(dly_time)
            for i in range(1, 6):
                echo = self._shift(self.dly, d * i) * dly_fb ** i
                out[(i - 1) % 2] += echo
                rev += 0.4 * echo
        if rev_gain > 0 and np.any(rev):
            irL, irR = make_ir(rev_time, key)
            out[0] += rev_gain * self._conv(rev, irL)
            out[1] += rev_gain * self._conv(rev, irR)
        out -= out.mean(axis=1, keepdims=True)
        out = norm(out)
        out = np.tanh(drive * out) / np.tanh(drive)
        return norm(out, peak)


def finish_oneshot(stereo, tail_fade=0.35):
    # Trim trailing silence, then 5 ms fade in and a gentle fade out so the tail never clicks.
    mag = np.max(np.abs(stereo), axis=0)
    idx = np.nonzero(mag > 10 ** (-66 / 20))[0]
    end = idx[-1] + 1 if len(idx) else stereo.shape[-1]
    return fade(stereo[..., :end], 5.0, max(5.0, tail_fade * 1000.0))


# ---------------------------------------------------------------- music

# chord name -> (bass root midi, intervals)
CH = {
    "Dm": (38, (0, 3, 7)), "Bb": (34, (0, 4, 7)), "Gm": (43, (0, 3, 7)), "A": (45, (0, 4, 7)),
    "C": (36, (0, 4, 7)), "Eb": (39, (0, 4, 7)), "F": (41, (0, 4, 7)),
}


def battle(bpm, prog, heavy, key):
    beat = 60.0 / bpm
    bar = 4 * beat
    s16 = beat / 4
    L = len(prog) * bar
    m = Mix(L, loop=True)
    bass_pat = [0, 0, 12, 0, 0, 0, 7, 0, 0, 0, 12, 0, 7, 0, 12, 0]
    if heavy:
        bass_pat = [0, 0, 0, 12, 0, 0, 0, 7, 0, 0, 12, 0, 0, 7, 10, 12]
    for bi, ch in enumerate(prog):
        root, ivs = CH[ch]
        t0 = bi * bar
        last_of_four = bi % 4 == 3
        # ostinato bass, 16ths
        for i, s in enumerate(bass_pat):
            acc = 1.0 if i % 4 == 0 else 0.72
            if heavy:
                m.add(dist_bass(mtof(root + s), s16 * 0.9), t0 + i * s16, 0.32 * acc, 0.0, 0.03)
                m.add(pluck(mtof(root + s - 12), s16 * 0.9, 0.8, 0.25), t0 + i * s16, 0.35 * acc, 0.0, 0.0)
            else:
                m.add(pluck(mtof(root + s), s16 * 0.92, 1.2, 0.3), t0 + i * s16, 0.55 * acc, 0.0, 0.04)
        # staccato string arpeggio, 8ths, high
        arp = [0, ivs[1], ivs[2], 12, ivs[2], ivs[1], 12, ivs[2]]
        for i, s in enumerate(arp):
            m.add(pluck(mtof(root + 24 + s), beat * 0.4, 4.0, 0.18), t0 + i * beat / 2, 0.14, 0.45 if i % 2 else -0.3, 0.25, 0.22)
        # pad underneath
        pf = tuple(mtof(root + 12 + iv) for iv in ivs) + (mtof(root + 24),)
        m.add(pad(pf, bar * 0.98, 1500.0 if heavy else 1100.0, 0.15, 0.6, key=key), t0, 0.06, 0.0, 0.5)
        if heavy:
            m.add(choir(mtof(root + 24 + ivs[2]), bar * 0.95, 0.3, 0.8, "o"), t0, 0.05, 0.2, 0.6)
            m.add(choir(mtof(root + 24), bar * 0.95, 0.3, 0.8, "a"), t0, 0.05, -0.2, 0.6)
            # high tremolo: 32nds on the fifth, rubbing a semitone above in the turnaround bar
            for i in range(32):
                n_ = root + 36 + ivs[2] + (1 if last_of_four and i % 2 else 0)
                m.add(pluck(mtof(n_), beat / 8 * 0.9, 5.0, 0.1), t0 + i * beat / 8, 0.035, 0.6, 0.3)
        # drums
        kicks = [0, 6, 8, 10] if not heavy else [0, 3, 6, 8, 10, 11, 14]
        if heavy and last_of_four:
            kicks = list(range(0, 16, 2))
        for k in kicks:
            m.add(kick(1.2 if heavy else 1.0), t0 + k * s16, 0.85 if k % 4 == 0 else 0.65, 0.0, 0.05)
        fill = last_of_four
        for k in (4, 12):
            if fill and k == 12:
                continue
            m.add(snare(), t0 + k * s16, 0.55, 0.05, 0.25)
        if bi % 2 == 1:
            m.add(snare(), t0 + 15 * s16, 0.18, 0.05, 0.15)
        for k in range(0, 16, 1 if heavy else 2):
            if k == 14 and not heavy:
                m.add(hat(True), t0 + k * s16, 0.12, 0.35, 0.1)
            else:
                m.add(hat(), t0 + k * s16, 0.16 if k % 4 == 2 else 0.1, 0.35, 0.05)
        if fill:
            for j, f in enumerate((190, 160, 130, 105, 90, 80)):
                m.add(tom(f), t0 + (12 + j * 4 / 6) * s16, 0.55, -0.4 + j * 0.16, 0.25)
        if bi % 4 == 0:
            m.add(timpani(mtof(root + 12), 1.4), t0, 0.6, 0.0, 0.35)
            m.add(crash(1.6), t0, 0.22, -0.3, 0.3)
        if bi in (0, len(prog) // 2):
            m.add(boom(1.0, 1.5), t0, 0.55, 0.0, 0.3)
        # brass stabs
        stabs = [(0, 0.38), (6, 0.2)] if bi % 2 == 0 else [(10, 0.2)]
        if bi >= len(prog) - 4 or heavy:
            stabs = [(0, 0.3), (3, 0.15), (6, 0.2), (10, 0.15), (14, 0.15)] if bi % 2 else [(0, 0.4), (6, 0.2), (10, 0.2)]
        for st, dur in stabs:
            for iv in (0, ivs[1], ivs[2], 12):
                m.add(brass(mtof(root + 24 + iv), dur, 0.02, 7.0, 0.0), t0 + st * s16, 0.11, (iv - 5) / 14.0, 0.3)
            m.add(brass(mtof(root + 12), dur, 0.02, 5.0, 0.0), t0 + st * s16, 0.12, 0.0, 0.2)
    return m.render(rev_gain=0.32, rev_time=2.2, dly_time=beat * 0.75, drive=1.8, key=key)


def music_day():
    prog = ["Dm", "Dm", "Bb", "A", "Dm", "Dm", "Gm", "A", "Bb", "Bb", "Gm", "A", "Dm", "C", "Bb", "A"]
    return battle(126.0, prog, False, "day")


def music_boss():
    prog = ["Dm", "Eb", "Dm", "A", "Dm", "Eb", "Bb", "A", "Gm", "Eb", "Dm", "A", "Dm", "Eb", "Bb", "A"]
    return battle(140.0, prog, True, "boss")


def music_night():
    bpm = 64.0
    beat = 60.0 / bpm
    L = 8 * 4 * beat  # 30 s
    m = Mix(L, loop=True)
    m.add(drone(mtof(38), L, 280.0, 2, 0.35), 0, 0.22, 0.0, 0.2)
    m.add(drone(mtof(45), L, 220.0, 3, 0.6, key="d2"), 0, 0.08, 0.2, 0.3)
    m.add(wind(L, 180.0, 900.0, 3, "nightwind"), 0, 0.06, -0.3, 0.3)
    for b in range(32):
        m.add(tick(b % 2 == 0), b * beat, 0.11, 0.35, 0.25)
        if b % 2 == 0:
            m.add(heartbeat(), b * beat + beat * 0.5, 0.42, 0.0, 0.05)
    # sparse bell motif (bar, beat, midi)
    motif = [(0, 0, 74), (0, 2.5, 77), (1, 1, 76), (2, 0, 74), (2, 3, 69), (3, 2, 70),
             (4, 0, 74), (4, 2.5, 77), (5, 1, 81), (5, 3, 80), (6, 2, 76), (7, 0, 73), (7, 2.5, 69)]
    for bar_, bt, note in motif:
        m.add(bell(mtof(note), 3.0, 0.7), (bar_ * 4 + bt) * beat, 0.11, -0.35 + 0.1 * (note % 7), 0.6, 0.3)
    # eerie high cluster in the second half
    m.add(pad((mtof(74), mtof(77), mtof(81), mtof(82)), 4 * 4 * beat * 0.9, 2200.0, 3.0, 3.0, 14.0, 2, "eerie"),
          4 * 4 * beat, 0.035, 0.1, 0.7)
    # low pulse on each bar, distant booms
    for bar_ in range(8):
        m.add(pluck(mtof(26 + 12), 1.2, 0.6, 0.6), bar_ * 4 * beat, 0.25, 0.0, 0.2)
    for bar_ in (0, 4):
        m.add(timpani(mtof(38), 2.0), bar_ * 4 * beat, 0.3, 0.0, 0.8)
    m.add(timpani(mtof(38), 1.2), 7 * 4 * beat + 3 * beat, 0.12, 0.0, 0.6)
    m.add(timpani(mtof(38), 1.2), 7 * 4 * beat + 3.5 * beat, 0.18, 0.0, 0.6)
    return m.render(rev_gain=0.45, rev_time=3.5, dly_time=beat * 0.75, dly_fb=0.45, drive=1.3, key="night")


def music_menu():
    seg = 9.0
    chords = [("Dm", (50, 57, 62, 65, 69), 69), ("Bb", (46, 53, 58, 62, 65), 70),
              ("Gm", (43, 50, 55, 58, 62), 67), ("A", (45, 52, 57, 61, 64), 69)]
    L = seg * len(chords)
    m = Mix(L, loop=True)
    m.add(drone(mtof(26 + 12), L, 200.0, 4, 0.4, key="menu"), 0, 0.2, 0.0, 0.3)
    m.add(wind(L, 120.0, 700.0, 2, "menuwind"), 0, 0.08, 0.3, 0.4)
    melody = {0: [(1.0, 74), (3.2, 77), (5.0, 76)], 1: [(1.0, 74), (3.0, 72), (5.5, 70)],
              2: [(1.0, 70), (3.0, 69), (5.0, 67)], 3: [(1.0, 69), (2.5, 73), (4.5, 76), (6.5, 73)]}
    for i, (name, voicing, top) in enumerate(chords):
        t0 = i * seg
        m.add(pad(tuple(mtof(v) for v in voicing), seg * 0.92, 1100.0, 2.2, 3.0, 10.0, 3, "menu"), t0, 0.1, 0.0, 0.55)
        m.add(choir(mtof(top), seg * 0.85, 2.0, 2.5, "a" if i % 2 == 0 else "o"), t0 + 0.4, 0.06, 0.25, 0.7)
        m.add(choir(mtof(top - 12), seg * 0.85, 2.0, 2.5, "u"), t0 + 0.4, 0.05, -0.25, 0.7)
        m.add(boom(0.6, 2.2), t0, 0.28, 0.0, 0.5)
        root, _ = CH[name]
        m.add(pluck(mtof(root), 3.0, 0.7, 1.2), t0, 0.3, 0.0, 0.3)
        for at, note in melody[i]:
            m.add(bell(mtof(note), 4.0, 0.6), t0 + at, 0.1, -0.2 + 0.08 * (note % 5), 0.65, 0.35)
    # a timpani roll swells over the last chord, pulling back into the first
    roll_start = L - 2.4
    for j in range(22):
        tj = roll_start + j * (2.2 / 22)
        m.add(timpani(mtof(38), 0.9), tj, 0.03 + 0.012 * j, 0.0, 0.5)
    m.add(cymbal_swell(2.4), roll_start, 0.08, 0.2, 0.5)
    return m.render(rev_gain=0.5, rev_time=4.0, dly_time=0.6, dly_fb=0.4, drive=1.3, key="menu")


# ---------------------------------------------------------------- stingers

def stinger_dawn():
    m = Mix(9.0, loop=False)
    # accelerating, rising timpani roll into the horn
    t = 0.0
    hits = 24
    for j in range(hits):
        gap = 0.11 - 0.07 * j / hits
        m.add(timpani(mtof(38), 0.8), t, 0.12 + 0.6 * (j / hits) ** 2, 0.15 * ((-1) ** j), 0.35)
        t += gap
    m.add(cymbal_swell(t), 0, 0.25, 0.0, 0.3)
    hit = t
    m.add(boom(1.2, 2.0), hit, 0.9, 0.0, 0.4)
    m.add(crash(2.0), hit, 0.35, 0.0, 0.4)
    m.add(horn(mtof(50), 1.5), hit, 0.55, -0.1, 0.5)
    m.add(horn(mtof(57), 0.35, 1.0), hit + 1.75, 0.5, 0.1, 0.5)
    m.add(horn(mtof(62), 1.9, 1.5), hit + 2.15, 0.6, 0.0, 0.55)
    m.add(timpani(mtof(38), 1.6), hit + 2.15, 0.6, 0.0, 0.4)
    m.add(snare(), hit + 1.75, 0.3, 0.0, 0.3)
    return finish_oneshot(m.render(rev_gain=0.45, rev_time=3.0, drive=1.5, key="dawn"))


def stinger_night():
    m = Mix(7.0, loop=False)
    m.add(pad((mtof(50), mtof(57), mtof(64), mtof(65), mtof(69)), 2.2, 900.0, 0.5, 2.5, 10.0, 3, "nightst"), 0, 0.5, 0.0, 0.6)
    for j, note in enumerate((81, 77, 74, 69)):
        m.add(bell(mtof(note), 3.5, 0.7), 0.25 + j * 0.42, 0.28, -0.3 + 0.2 * j, 0.6)
    m.add(boom(0.5, 2.5), 0, 0.35, 0.0, 0.5)
    m.add(choir(mtof(62), 2.0, 0.6, 2.2, "u"), 0.2, 0.25, 0.0, 0.7)
    return finish_oneshot(m.render(rev_gain=0.55, rev_time=3.5, drive=1.2, key="nightst"))


def stinger_victory():
    m = Mix(9.0, loop=False)
    beat = 0.16
    for j, note in enumerate((57, 57, 57)):
        m.add(brass(mtof(note + 12), beat * 0.8, 0.02, 7.0), j * beat, 0.4, 0.0, 0.35)
        m.add(snare(), j * beat, 0.3, 0.0, 0.3)
    t1 = 3 * beat
    m.add(brass(mtof(74), 0.5, 0.03, 7.0), t1, 0.45, 0.0, 0.35)
    m.add(timpani(mtof(38), 1.2), t1, 0.6, 0.0, 0.3)
    t2 = t1 + 0.55
    m.add(brass(mtof(78), 0.35, 0.03, 7.0), t2, 0.45, 0.1, 0.35)
    t3 = t2 + 0.4
    for iv, pan_ in ((0, -0.4), (4, 0.0), (7, 0.4), (12, 0.15)):
        m.add(brass(mtof(62 + iv), 2.4, 0.04, 7.0, 0.005), t3, 0.32, pan_, 0.45)
    m.add(brass(mtof(50), 2.4, 0.05, 5.0), t3, 0.35, 0.0, 0.4)
    m.add(boom(0.9, 2.0), t3, 0.6, 0.0, 0.4)
    m.add(crash(2.5), t3, 0.4, 0.0, 0.4)
    m.add(pad((mtof(62), mtof(66), mtof(69), mtof(74)), 2.6, 1800.0, 0.3, 2.5, key="vic"), t3, 0.25, 0.0, 0.5)
    for j in range(4):
        m.add(timpani(mtof(38 + (7 if j % 2 else 0)), 1.0), t3 + 0.6 + j * 0.3, 0.3, 0.0, 0.3)
    return finish_oneshot(m.render(rev_gain=0.42, rev_time=3.0, drive=1.5, key="vic"))


def stinger_defeat():
    m = Mix(10.0, loop=False)
    for j, note in enumerate((50, 49, 48)):
        m.add(horn(mtof(note), 1.0 if j < 2 else 2.4, 0.5), j * 1.05, 0.5, 0.0, 0.5)
    m.add(horn(mtof(44), 2.4, 0.5), 2.1, 0.35, 0.0, 0.5)  # the tritone under the last note
    m.add(boom(1.3, 3.0), 2.1, 0.9, 0.0, 0.4)
    m.add(pad((mtof(38), mtof(50), mtof(51), mtof(53), mtof(56)), 3.0, 700.0, 1.2, 3.0, 16.0, 3, "def"), 1.0, 0.35, 0.0, 0.6)
    n = secs(3.0)
    fall = swept_lp(noise(n, "fall"), 4000, 120, 1.0) * np.exp(-tt(n) / 1.2)
    m.add(fall, 2.1, 0.25, 0.0, 0.5)
    m.add(heartbeat(), 4.6, 0.6, 0.0, 0.2)
    m.add(heartbeat(), 5.8, 0.35, 0.0, 0.2)
    return finish_oneshot(m.render(rev_gain=0.5, rev_time=3.5, drive=1.4, key="def"), 0.8)


def stinger_boss():
    m = Mix(7.0, loop=False)
    for j, at in enumerate((0.0, 0.42, 0.84)):
        m.add(boom(1.0 + 0.2 * j, 1.6), at, 0.6 + 0.15 * j, 0.0, 0.4)
    m.add(horn(mtof(38), 2.3, 3.0), 0.84, 0.55, -0.25, 0.5)
    m.add(horn(mtof(39), 2.3, 3.0), 0.84, 0.45, 0.25, 0.5)
    n = secs(2.4)
    t = tt(n)
    scrape = fft_filter(noise(n, "scrape"), lo=1500, hi=6000) * (0.6 + 0.4 * np.sin(TAU * 13 * t)) * np.exp(-t / 0.9)
    m.add(scrape, 0.84, 0.18, 0.0, 0.5)
    m.add(crash(2.0), 0.84, 0.3, 0.0, 0.4)
    m.add(choir(mtof(50), 2.2, 0.4, 1.5, "a"), 0.84, 0.25, 0.0, 0.6)
    m.add(choir(mtof(51), 2.2, 0.4, 1.5, "o"), 0.84, 0.2, 0.0, 0.6)
    return finish_oneshot(m.render(rev_gain=0.45, rev_time=3.0, drive=1.7, key="bossst"))


# ---------------------------------------------------------------- SFX (mono)

def room(y, T=0.7, mix=0.2, key="room"):
    ir = make_ir(T, key, 1)[0]
    N = len(y) + len(ir)
    wet = np.fft.irfft(np.fft.rfft(y, N) * np.fft.rfft(ir, N), N)
    out = np.zeros(N)
    out[:len(y)] += y
    out += mix * wet
    return out


def clicks(n, count, start, spread, key, lo=1500.0, hi=6000.0, tau=0.004, decay=0.6):
    r = rng_for("clicks", key)
    y = np.zeros(n)
    m = secs(0.03)
    burst = fft_filter(noise(m, "click", key), lo=lo, hi=hi) * np.exp(-tt(m) / tau)
    for _ in range(count):
        at = start + r.exponential(spread * 0.4)
        if at > start + spread:
            continue
        i = secs(at)
        if i + m >= n:
            continue
        y[i:i + m] += burst * r.uniform(0.3, 1.0) * np.exp(-(at - start) / (spread * decay))
    return y


def sfx_gun():
    n = secs(0.4)
    y = np.zeros(n)
    m = secs(0.12)
    t = tt(m)
    for i in range(3):
        st = secs(i * 0.085)
        crack = fft_filter(noise(m, "gun", i), lo=900, hi=9000) * np.exp(-t / 0.012)
        body = sine_sweep(90 + 170 * np.exp(-t / 0.01)) * np.exp(-t / 0.03)
        y[st:st + m] += (1.4 * crack + body) * (1.0 - 0.12 * i)
    return room(np.tanh(1.5 * y), 0.5, 0.15, "gun")


def sfx_mortar():
    n = secs(0.7)
    t = tt(n)
    thump = sine_sweep(38 + 90 * np.exp(-t / 0.04)) * np.exp(-t / 0.16)
    whoomp = swept_lp(noise(n, "mortar"), 2500, 200, 0.08) * np.exp(-t / 0.12)
    tube = np.sin(TAU * 220 * t) * np.exp(-t / 0.06) * 0.2
    return room(np.tanh(1.6 * (thump + 0.9 * whoomp + tube)), 0.6, 0.2, "mortar")


def sfx_explosion():
    n = secs(1.6)
    t = tt(n)
    body = swept_lp(noise(n, "expl"), 6000, 180, 0.22) * np.exp(-t / 0.35)
    sub = sine_sweep(30 + 70 * np.exp(-t / 0.08)) * np.exp(-t / 0.4)
    crackle = clicks(n, 60, 0.05, 0.9, "expl", 1500, 7000)
    return room(np.tanh(2.0 * (0.9 * body + 1.1 * sub + 0.35 * crackle)), 1.0, 0.25, "expl")


def sfx_flame():
    n = secs(1.8)
    t = tt(n)
    roar = fft_filter(noise(n, "flame"), lo=250, hi=3500)
    rumble = fft_filter(noise(n, "flame", 2), hi=250) * 1.5
    flutter = norm(fft_filter(noise(n, "flutter"), hi=25))
    env = np.clip(t / 0.12, 0, 1) * np.clip((1.8 - t) / 0.6, 0, 1)
    pops = clicks(n, 25, 0.1, 1.5, "flame", 800, 4000, 0.003, 2.0)
    return (roar + rumble) * (1.0 + 0.45 * flutter) * env + 0.6 * pops * env


def sfx_tesla():
    n = secs(0.6)
    t = tt(n)
    buzz = harmonic_osc(110.0, n, lambda k, t: 1.0 / k, maxf=8000, vib=0.03, vib_rate=37.0)
    gate = np.clip(norm(fft_filter(noise(n, "gate"), hi=70)) * 2.0, 0, 1)
    crackle = fft_filter(noise(n, "tesla"), lo=3000) * gate
    zap = sine_sweep(600 + 2600 * np.exp(-t / 0.03)) * np.exp(-t / 0.05)
    env = np.exp(-t / 0.25)
    return np.tanh(1.5 * ((0.6 * buzz * gate + 0.9 * crackle) * env + 0.7 * zap))


def sfx_cryo():
    n = secs(1.1)
    t = tt(n)
    y = np.zeros(n)
    r = rng_for("cryo")
    for _ in range(16):
        f = r.uniform(2500, 6500)
        at = r.uniform(0.0, 0.5)
        tau = r.uniform(0.08, 0.3)
        tt_ = np.maximum(t - at, 0)
        y += (t >= at) * np.sin(TAU * f * tt_) * np.exp(-tt_ / tau) * r.uniform(0.2, 0.6)
    whoosh = fft_filter(noise(n, "cryo"), lo=4000, hi=12000) * np.clip(t / 0.1, 0, 1) * np.exp(-t / 0.4)
    crunch = fft_filter(noise(n, "cryo2"), lo=600, hi=2500) * np.exp(-t / 0.05) * 0.5
    return room(y + 0.8 * whoosh + crunch, 0.9, 0.3, "cryo")


def sfx_net():
    n = secs(0.5)
    t = tt(n)
    thump = sine_sweep(60 + 90 * np.exp(-t / 0.03)) * np.exp(-t / 0.06)
    nz = fft_filter(noise(n, "net"), lo=400)
    swish = swept_lp(nz, 600, 3500, 0.12) * np.clip(t / 0.03, 0, 1) * np.exp(-t / 0.14)
    flap = 0.6 + 0.4 * np.sign(np.sin(TAU * 32 * t))
    return np.tanh(1.3 * (thump + 0.9 * swish * flap))


def sfx_sniper():
    n = secs(0.9)
    t = tt(n)
    crack = noise(n, "snip") * np.exp(-t / 0.004)
    ring = np.sin(TAU * 1250 * t) * np.exp(-t / 0.05) * 0.4
    thump = sine_sweep(65 + 120 * np.exp(-t / 0.01)) * np.exp(-t / 0.06)
    tail = fft_filter(noise(n, "snip2"), hi=900) * np.exp(-t / 0.25) * 0.25
    return room(np.tanh(1.8 * (crack + ring + thump + tail)), 1.2, 0.3, "snip")


def sfx_shot():
    n = secs(0.18)
    t = tt(n)
    pop = fft_filter(noise(n, "shot"), lo=600, hi=5000) * np.exp(-t / 0.02)
    body = sine_sweep(110 + 120 * np.exp(-t / 0.01)) * np.exp(-t / 0.025)
    return np.tanh(1.4 * (pop + body))


def sfx_solvent():
    n = secs(0.8)
    t = tt(n)
    hiss = fft_filter(noise(n, "solv"), lo=1500, hi=7000)
    bubble = 0.6 + 0.4 * np.sin(TAU * (14 + 3 * np.sin(TAU * 2 * t)) * t)
    gurgle = sine_sweep(200 + 60 * np.sin(TAU * 9 * t)) * 0.25
    env = np.clip(t / 0.05, 0, 1) * np.clip((0.8 - t) / 0.4, 0, 1)
    return (hiss * bubble + gurgle) * env


def wax_death(scale):
    n = secs(0.8 * scale)
    t = tt(n)
    splat = fft_filter(noise(n, "wax", scale), hi=900 / scale) * np.exp(-t / (0.06 * scale))
    sq = sine_sweep((110 + 340 * np.exp(-t / (0.12 * scale))) / scale * (1 + 0.08 * np.sin(TAU * 25 * t)))
    sq *= np.exp(-t / (0.15 * scale))
    crumble = clicks(n, int(30 * scale), 0.05, 0.45 * scale, ("wax", scale), 1200, 5000)
    y = 1.2 * splat + 0.6 * sq + 0.5 * crumble
    if scale > 1.5:
        y += boom(1.0, 1.2)[:n] * 0.9
    return room(np.tanh(1.6 * y), 0.6 * scale, 0.15, "wax")


def sfx_wax_death():
    return wax_death(1.0)


def sfx_wax_death_big():
    return wax_death(2.6)


def sfx_wall_hit():
    n = secs(0.4)
    t = tt(n)
    thud = sine_sweep(48 + 40 * np.exp(-t / 0.03)) * np.exp(-t / 0.09)
    body = fft_filter(noise(n, "wall"), hi=700) * np.exp(-t / 0.05)
    knock = fft_filter(noise(n, "wall2"), lo=300, hi=1200) * np.exp(-t / 0.015)
    return np.tanh(1.5 * (thud + 0.8 * body + 0.5 * knock))


def sfx_wall_destroyed():
    n = secs(3.4)
    t = tt(n)
    rumble = fft_filter(np.cumsum(noise(n, "wd")) * 0.05, lo=25, hi=380) * np.clip(t / 0.05, 0, 1) * np.exp(-t / 1.0)
    debris = clicks(n, 220, 0.05, 2.5, "wd", 600, 5000, 0.008, 0.5)
    y = norm(rumble) + 0.5 * debris
    b = boom(1.3, 1.8)
    y[:len(b)] += b[:n] * 1.0
    for at in (0.4, 0.95, 1.6):
        th = sfx_wall_hit()
        i = secs(at)
        k = min(len(th), n - i)
        y[i:i + k] += th[:k] * 0.6
    return room(np.tanh(1.4 * y), 1.6, 0.25, "wd")


def knock(f, key):
    n = secs(0.12)
    t = tt(n)
    return (np.sin(TAU * f * t) + 0.5 * np.sin(TAU * f * 2.1 * t)) * np.exp(-t / 0.03) + \
        0.5 * fft_filter(noise(n, "knock", key), lo=1000, hi=4000) * np.exp(-t / 0.006)


def sfx_build():
    n = secs(0.8)
    y = np.zeros(n)
    for j, at in enumerate((0.0, 0.13)):
        k = knock(420 - j * 40, j)
        i = secs(at)
        y[i:i + len(k)] += k
    c = bell(1760.0, 0.5)
    i = secs(0.28)
    y[i:i + len(c)] += 0.35 * c[:n - i]
    return room(y, 0.5, 0.15, "build")


def sfx_upgrade():
    n = secs(1.0)
    t = tt(n)
    y = np.zeros(n)
    for j, note in enumerate((74, 77, 81, 86)):
        b = bell(mtof(note), 0.7)
        i = secs(j * 0.07)
        k = min(len(b), n - i)
        y[i:i + k] += b[:k] * (0.6 + 0.12 * j)
    y += fft_filter(noise(n, "upg"), lo=3000, hi=10000) * np.clip(t / 0.3, 0, 1) * np.exp(-t / 0.3) * 0.25
    return room(y, 0.8, 0.25, "upg")


def sfx_shatter():
    n = secs(1.4)
    t = tt(n)
    crunch = fft_filter(noise(n, "sh"), hi=1500) * np.exp(-t / 0.08)
    y = np.zeros(n)
    r = rng_for("shatter")
    for _ in range(40):
        f = r.uniform(2000, 9000)
        at = r.exponential(0.08)
        tau = r.uniform(0.05, 0.35)
        tt_ = np.maximum(t - at, 0)
        y += (t >= at) * np.sin(TAU * f * tt_) * np.exp(-tt_ / tau) * r.uniform(0.1, 0.4)
    hiss = fft_filter(noise(n, "sh2"), lo=4000) * np.exp(-t / 0.2) * 0.5
    thump = sine_sweep(50 + 60 * np.exp(-t / 0.03)) * np.exp(-t / 0.12)
    return room(np.tanh(1.3 * (crunch + y + hiss + thump)), 1.0, 0.25, "sh")


def sfx_overheat():
    n = secs(1.4)
    t = tt(n)
    steam = fft_filter(noise(n, "oh"), lo=2500, hi=10000) * np.clip(t / 0.08, 0, 1) * np.exp(-t / 0.5)
    sizzle = clicks(n, 70, 0.05, 1.1, "oh", 2000, 8000, 0.002, 1.5)
    warble = sine_sweep(300 - 80 * t + 15 * np.sin(TAU * 7 * t)) * np.exp(-t / 0.4) * 0.3
    return steam + 0.5 * sizzle + warble


def sfx_research():
    n = secs(2.2)
    y = np.zeros(n)
    for j, (note, g) in enumerate(((86, 1.0), (93, 0.8), (98, 0.5))):
        b = bell(mtof(note), 1.8, 0.8)
        i = secs(j * 0.12)
        k = min(len(b), n - i)
        y[i:i + k] += g * b[:k]
    p = pad((mtof(74), mtof(81)), 0.8, 3000.0, 0.2, 1.0, key="res")
    y[:len(p)] += 0.25 * norm(p)[:n]
    return room(y, 1.4, 0.3, "res")


def sfx_storm_warning():
    n = secs(3.2)
    t = tt(n)
    f = 520 + 320 * (0.5 - 0.5 * np.cos(TAU * t / 1.55))
    ph = TAU * np.cumsum(f) / SR
    siren = np.sin(ph) + 0.3 * np.sin(3 * ph) + 0.12 * np.sin(5 * ph)
    trem = 0.8 + 0.2 * np.sin(TAU * 6 * t)
    rumble = fft_filter(np.cumsum(noise(n, "sw")) * 0.05, lo=25, hi=140)
    env = np.clip(t / 0.25, 0, 1) * np.clip((3.2 - t) / 0.5, 0, 1)
    return room((0.6 * siren * trem + norm(rumble) * 0.7 * np.clip(t / 1.0, 0, 1)) * env, 1.5, 0.3, "sw")


def sfx_storm_strike():
    n = secs(3.0)
    t = tt(n)
    crack = (noise(n, "ss") * np.exp(-t / 0.01) + fft_filter(noise(n, "ss1"), lo=2000) * np.exp(-t / 0.05)) * 1.2
    rumble = swept_lp(np.cumsum(noise(n, "ss2")) * 0.05, 2000, 140, 0.4)
    amp = 0.6 + 0.4 * norm(fft_filter(noise(n, "ss3"), hi=5))
    rumble = norm(fft_filter(rumble, lo=25)) * amp * np.exp(-t / 1.0)
    sub = sine_sweep(35 + 50 * np.exp(-t / 0.1)) * np.exp(-t / 0.6)
    return room(np.tanh(1.5 * (crack + rumble + sub)), 2.0, 0.3, "ss")


def sfx_soldier_shot():
    n = secs(0.3)
    t = tt(n)
    crack = fft_filter(noise(n, "sol"), lo=1000, hi=8000) * np.exp(-t / 0.01)
    body = sine_sweep(150 + 150 * np.exp(-t / 0.008)) * np.exp(-t / 0.02)
    tail = fft_filter(noise(n, "sol2"), hi=1200) * np.exp(-t / 0.08) * 0.2
    return np.tanh(1.5 * (crack + 0.8 * body + tail))


def sfx_soldier_death():
    n = secs(0.8)
    t = tt(n)
    f0 = 180 - 70 * np.clip(t / 0.35, 0, 1)
    ph = TAU * np.cumsum(f0) / SR
    voice = sum((1.0 / k) * (0.1 + np.exp(-((k * 150 - 500) / 200) ** 2)) * np.sin(k * ph) for k in range(1, 20))
    voice = fft_filter(voice, hi=2000) * np.clip(t / 0.02, 0, 1) * np.exp(-t / 0.15) * 0.5
    tt2 = np.maximum(t - 0.18, 0)
    thud = (t >= 0.18) * sine_sweep(50 + 40 * np.exp(-tt2 / 0.03)) * np.exp(-tt2 / 0.08)
    body = np.zeros(n)
    b = fft_filter(noise(n, "sd"), hi=500) * np.exp(-tt2 / 0.05) * (t >= 0.18)
    body += b
    gear = clicks(n, 8, 0.2, 0.25, "sd", 2000, 6000)
    return np.tanh(1.4 * (voice + thud + 0.8 * body + 0.4 * gear))


def sfx_squad_skill():
    n = secs(1.1)
    t = tt(n)
    y = np.zeros(n)
    a = brass(mtof(62), 0.14, 0.02, 7.0)
    b = brass(mtof(69), 0.4, 0.02, 7.0)
    y[:len(a)] += a
    i = secs(0.16)
    y[i:i + len(b)] += b[:n - i]
    y += fft_filter(noise(n, "skill"), lo=800, hi=6000) * (t / 1.1) ** 2 * np.exp(-np.maximum(t - 0.6, 0) / 0.1) * 0.3
    return room(y, 0.9, 0.25, "skill")


def ui_click():
    n = secs(0.07)
    t = tt(n)
    return fft_filter(noise(n, "click"), lo=2000, hi=8000) * np.exp(-t / 0.004) + 0.5 * np.sin(TAU * 1600 * t) * np.exp(-t / 0.012)


def ui_hover():
    n = secs(0.05)
    t = tt(n)
    return np.sin(TAU * 2600 * t) * np.exp(-t / 0.008) + 0.2 * fft_filter(noise(n, "hover"), lo=4000) * np.exp(-t / 0.003)


def ui_denied():
    n = secs(0.3)
    t = tt(n)
    sq = sum(np.sin(TAU * 140 * k * t) / k for k in range(1, 16, 2))
    gate = ((t < 0.09) | ((t > 0.13) & (t < 0.22))).astype(float)
    gate = fft_filter(gate, hi=300)
    return fft_filter(sq, hi=2000) * gate


# name -> (builder, kind, peak). kind: "loop" stereo music, "stinger" stereo one-shot, "sfx" mono.
CLIPS = {
    "music_menu": (music_menu, "loop", 0.89),
    "music_night": (music_night, "loop", 0.89),
    "music_day": (music_day, "loop", 0.89),
    "music_boss": (music_boss, "loop", 0.89),
    "stinger_dawn": (stinger_dawn, "stinger", 0.89),
    "stinger_night": (stinger_night, "stinger", 0.89),
    "stinger_victory": (stinger_victory, "stinger", 0.89),
    "stinger_defeat": (stinger_defeat, "stinger", 0.89),
    "stinger_boss": (stinger_boss, "stinger", 0.89),
    "sfx_gun": (sfx_gun, "sfx", 0.9),
    "sfx_mortar": (sfx_mortar, "sfx", 0.9),
    "sfx_explosion": (sfx_explosion, "sfx", 0.9),
    "sfx_flame": (sfx_flame, "sfx", 0.9),
    "sfx_tesla": (sfx_tesla, "sfx", 0.9),
    "sfx_cryo": (sfx_cryo, "sfx", 0.9),
    "sfx_net": (sfx_net, "sfx", 0.9),
    "sfx_sniper": (sfx_sniper, "sfx", 0.9),
    "sfx_shot": (sfx_shot, "sfx", 0.9),
    "sfx_solvent": (sfx_solvent, "sfx", 0.9),
    "sfx_wax_death": (sfx_wax_death, "sfx", 0.9),
    "sfx_wax_death_big": (sfx_wax_death_big, "sfx", 0.9),
    "sfx_wall_hit": (sfx_wall_hit, "sfx", 0.9),
    "sfx_wall_destroyed": (sfx_wall_destroyed, "sfx", 0.9),
    "sfx_build": (sfx_build, "sfx", 0.9),
    "sfx_upgrade": (sfx_upgrade, "sfx", 0.9),
    "sfx_shatter": (sfx_shatter, "sfx", 0.9),
    "sfx_overheat": (sfx_overheat, "sfx", 0.9),
    "sfx_research": (sfx_research, "sfx", 0.9),
    "sfx_storm_warning": (sfx_storm_warning, "sfx", 0.9),
    "sfx_storm_strike": (sfx_storm_strike, "sfx", 0.9),
    "sfx_soldier_shot": (sfx_soldier_shot, "sfx", 0.9),
    "sfx_soldier_death": (sfx_soldier_death, "sfx", 0.9),
    "sfx_squad_skill": (sfx_squad_skill, "sfx", 0.9),
    "ui_click": (ui_click, "sfx", 0.6),
    "ui_hover": (ui_hover, "sfx", 0.3),
    "ui_denied": (ui_denied, "sfx", 0.5),
}


def write_wav(path, data):
    data = np.atleast_2d(data)
    pcm = np.clip(np.round(data.T * 32767.0), -32768, 32767).astype("<i2")
    with wave.open(path, "wb") as w:
        w.setnchannels(data.shape[0])
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())


def main(filters):
    os.makedirs(OUT, exist_ok=True)
    rows = []
    for name, (fn, kind, peak) in CLIPS.items():
        if filters and not any(f in name for f in filters):
            continue
        y = fn()
        if kind == "sfx":
            y = np.trim_zeros(np.asarray(y, dtype=float), "b")
            # Fade first, then set the level, so the 5 ms fade never lowers the peak a click is heard at.
            y = norm(fade(y - np.mean(y), 5.0, 8.0), peak)
        elif kind == "stinger":
            y = norm(y, peak)
        # loops: no fade, the seam is already continuous (circular render)
        path = os.path.join(OUT, name + ".wav")
        write_wav(path, y)
        y2 = np.atleast_2d(y)
        seam = float(np.max(np.abs(y2[:, 0] - y2[:, -1]))) if kind == "loop" else float("nan")
        rows.append((name, kind, y2.shape[0], y2.shape[1] / SR, os.path.getsize(path),
                     20 * np.log10(np.max(np.abs(y2)) + 1e-12), 20 * np.log10(np.sqrt(np.mean(y2 ** 2)) + 1e-12), seam))
        print(f"  wrote {name}", flush=True)
    print()
    print(f"{'clip':22} {'kind':8} {'ch':>2} {'sec':>6} {'KB':>7} {'peak dB':>8} {'rms dB':>7} {'seam':>6}")
    total = 0
    for name, kind, ch, sec, size, pk, rms, seam in rows:
        total += size
        s = f"{seam:.3f}" if seam == seam else ""
        print(f"{name:22} {kind:8} {ch:>2} {sec:6.2f} {size / 1024:7.0f} {pk:8.1f} {rms:7.1f} {s:>6}")
    print(f"total {total / 1024 / 1024:.1f} MB in {OUT}")


if __name__ == "__main__":
    main(sys.argv[1:])
