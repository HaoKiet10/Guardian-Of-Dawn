"""Compose the main menu theme for Guardian of Dawn and write it as a seamless loop.

The piece is original and fully synthesised here, so it can be rebuilt or reworked at any time:
slow string-like pads over a D minor progression that ends on A major (dark, but leaning toward
hope, as GDD section 2 asks), a low drone, a sparse bell melody, a distant drum and wind.
Every sound that rings past the end of the loop is folded back onto its start and the reverb is
run on two copies back to back, so the file loops without a click or a gap.

    python Tools/Audio/compose_menu_theme.py [output.wav]

Default output: Assets/_Game/Audio/Music/menu_theme.wav (44.1 kHz, 16-bit stereo, 64 s).
"""

import os
import sys
import wave

import numpy as np

SR = 44100
BPM = 60.0
BEAT = 60.0 / BPM
BEATS = 64  # 16 bars of 4/4, 8 chords of 2 bars
LOOP = int(round(BEATS * BEAT * SR))
TAIL = 14 * SR  # room for releases that ring past the loop end; folded back onto the start
RNG = np.random.default_rng(1995)

DEFAULT_OUT = os.path.join(
    os.path.dirname(__file__), "..", "..", "Assets", "_Game", "Audio", "Music", "menu_theme.wav"
)


def hz(midi):
    return 440.0 * 2.0 ** ((midi - 69) / 12.0)


def envelope(n, attack, release, hold):
    """Linear-ish swell up over attack, hold, then an exponential-feeling fade over release (seconds)."""
    t = np.arange(n) / SR
    env = np.ones(n)
    a = t < attack
    env[a] = np.sin(0.5 * np.pi * t[a] / attack) ** 2
    r = t > hold
    env[r] = np.clip(1.0 - (t[r] - hold) / release, 0.0, 1.0) ** 2
    return env


def add(buf, start_sec, signal, pan=0.0):
    """Mix a mono signal into the stereo buffer at start_sec with an equal-power pan (-1..1)."""
    start = int(round(start_sec * SR))
    end = min(start + len(signal), buf.shape[1])
    signal = signal[: end - start]
    angle = (pan + 1.0) * 0.25 * np.pi
    buf[0, start:end] += signal * np.cos(angle)
    buf[1, start:end] += signal * np.sin(angle)


# ---------- voices ----------

def pad_note(midi, seconds):
    """A soft, string-like pad: three detuned band-limited saws, dark lowpass, slow breathing."""
    attack, release = 2.6, 3.4
    n = int((seconds + release) * SR)
    t = np.arange(n) / SR
    f0 = hz(midi)
    cutoff = 900.0
    out = np.zeros(n)
    for cents in (-7.0, 0.0, 6.0):
        f = f0 * 2.0 ** (cents / 1200.0)
        phase = RNG.uniform(0, 2 * np.pi)
        for k in range(1, 9):
            fk = f * k
            if fk > 6000:
                break
            gain = (1.0 / k) / (1.0 + (fk / cutoff) ** 2)
            out += gain * np.sin(2 * np.pi * fk * t + phase * k)
    breathe = 1.0 + 0.12 * np.sin(2 * np.pi * RNG.uniform(0.08, 0.15) * t + RNG.uniform(0, 6.28))
    return out * breathe * envelope(n, attack, release, seconds) / 3.0


def bass_note(midi, seconds):
    attack, release = 1.4, 3.0
    n = int((seconds + release) * SR)
    t = np.arange(n) / SR
    f = hz(midi)
    out = np.sin(2 * np.pi * f * t) + 0.25 * np.sin(2 * np.pi * 2 * f * t) + 0.08 * np.sin(2 * np.pi * 3 * f * t)
    return out * envelope(n, attack, release, seconds)


def bell(midi, seconds):
    """A glassy bell: a few inharmonic partials, the high ones dying first."""
    n = int((seconds + 4.5) * SR)
    t = np.arange(n) / SR
    f = hz(midi)
    out = np.zeros(n)
    for ratio, gain, decay in ((1.0, 1.0, 2.2), (2.0, 0.35, 1.4), (2.76, 0.22, 0.9), (5.4, 0.08, 0.35)):
        out += gain * np.sin(2 * np.pi * f * ratio * t) * np.exp(-t / decay)
    click = np.clip(t / 0.006, 0.0, 1.0)
    return out * click


def drum(gain):
    """A distant, low drum: a short pitch drop from 70 Hz to 42 Hz."""
    n = int(1.6 * SR)
    t = np.arange(n) / SR
    freq = 42.0 + 28.0 * np.exp(-t / 0.08)
    phase = 2 * np.pi * np.cumsum(freq) / SR
    return gain * np.sin(phase) * np.exp(-t / 0.45) * np.clip(t / 0.004, 0.0, 1.0)


def wind(n):
    """Band-passed noise, filtered circularly in the frequency domain so it loops on its own."""
    spectrum = np.fft.rfft(RNG.standard_normal(n))
    freqs = np.fft.rfftfreq(n, 1.0 / SR)
    shape = np.exp(-0.5 * (np.log(np.maximum(freqs, 1.0) / 650.0) / 0.55) ** 2)
    noise = np.fft.irfft(spectrum * shape, n)
    noise /= np.max(np.abs(noise))
    t = np.arange(n) / SR
    gust = 0.55 + 0.45 * np.sin(2 * np.pi * 2.0 * t / (n / SR)) ** 2  # two gusts per loop
    return noise * gust


# ---------- reverb ----------

def comb(x, delay, gain):
    """y[n] = x[n] + gain * y[n - delay], computed one delay-sized block at a time."""
    y = np.copy(x)
    for start in range(delay, len(x), delay):
        end = min(start + delay, len(x))
        y[start:end] += gain * y[start - delay : start - delay + (end - start)]
    return y


def allpass(x, delay, gain):
    y = np.zeros_like(x)
    y[:delay] = -gain * x[:delay]
    for start in range(delay, len(x), delay):
        end = min(start + delay, len(x))
        m = end - start
        y[start:end] = -gain * x[start:end] + x[start - delay : start - delay + m] + gain * y[start - delay : start - delay + m]
    return y


def circular_lowpass(x, cutoff):
    """A gentle zero-phase lowpass done on the whole loop at once (the loop is circular, so no edges)."""
    spectrum = np.fft.rfft(x)
    freqs = np.fft.rfftfreq(len(x), 1.0 / SR)
    return np.fft.irfft(spectrum / np.sqrt(1.0 + (freqs / cutoff) ** 2), len(x))


def reverb(x, seconds, spread):
    """A Schroeder hall: four parallel combs, two allpasses, darkened. spread offsets the delays per channel."""
    wet = np.zeros_like(x)
    for ms in (29.7, 37.1, 41.1, 43.7):
        delay = int((ms + spread) * SR / 1000.0)
        gain = 10.0 ** (-3.0 * (delay / SR) / seconds)
        wet += comb(x, delay, gain)
    for ms in (5.0, 1.7):
        wet = allpass(wet, int((ms + spread * 0.1) * SR / 1000.0), 0.7)
    return wet * 0.25


# ---------- score ----------

# (bass, pad voicing) for each two-bar chord: Dm Bb F C | Dm Gm Bb A
CHORDS = [
    (38, [57, 62, 65, 69]),
    (34, [58, 62, 65, 70]),
    (41, [57, 60, 65, 69]),
    (36, [55, 60, 64, 67]),
    (38, [57, 62, 65, 69]),
    (43, [55, 58, 62, 67]),
    (34, [58, 62, 65, 70]),
    (33, [57, 61, 64, 69]),
]

# (beat, midi, beats) — a slow, questioning line that lifts on the last chord and falls home.
MELODY = [
    (2, 69, 2), (4, 65, 1), (5, 67, 1), (6, 69, 3),
    (10, 70, 2), (12, 69, 1), (13, 65, 3),
    (18, 72, 2), (20, 69, 2), (22, 67, 2),
    (26, 64, 2), (28, 67, 2), (30, 72, 3),
    (34, 74, 2), (36, 72, 1), (37, 69, 3),
    (42, 70, 2), (44, 74, 2), (46, 72, 2),
    (50, 70, 2), (52, 69, 2), (54, 65, 2),
    (58, 64, 2), (60, 73, 2), (62, 69, 2),
]


def compose():
    pads = np.zeros((2, LOOP + TAIL))
    lows = np.zeros((2, LOOP + TAIL))
    bells = np.zeros((2, LOOP + TAIL))
    drums = np.zeros((2, LOOP + TAIL))

    chord_beats = BEATS // len(CHORDS)
    for i, (bass, voicing) in enumerate(CHORDS):
        start = i * chord_beats * BEAT
        hold = chord_beats * BEAT
        for j, midi in enumerate(voicing):
            add(pads, start, pad_note(midi, hold), pan=-0.6 + 1.2 * j / (len(voicing) - 1))
        add(lows, start, bass_note(bass, hold), pan=0.0)
        add(lows, start, 0.35 * bass_note(bass + 12, hold), pan=0.0)

    for beat, midi, length in MELODY:
        pan = 0.35 if midi >= 70 else -0.25
        add(bells, beat * BEAT, bell(midi, length * BEAT), pan=pan)
        add(bells, beat * BEAT + 0.375, 0.28 * bell(midi + 12, length * BEAT), pan=-pan)  # soft echo an octave up

    for bar in range(BEATS // 4):
        gain = 0.55 if bar < 8 else 1.0  # the second half leans in a little more
        add(drums, bar * 4 * BEAT, drum(gain), pan=0.0)
        if bar % 2 == 1:
            add(drums, (bar * 4 + 2.5) * BEAT, drum(0.5 * gain), pan=0.0)

    dry = 0.55 * pads + 0.42 * lows + 0.30 * bells + 0.32 * drums

    # Fold everything that rang past the loop end back onto the start.
    loop = dry[:, :LOOP].copy()
    loop[:, :TAIL] += dry[:, LOOP:]

    air = wind(LOOP)
    loop[0] += 0.045 * air
    loop[1] += 0.045 * np.roll(air, SR // 3)

    # Reverb in steady state: run it over two loops and keep the second.
    send = 0.45 * loop
    twice = np.concatenate([send, send], axis=1)
    wet = np.vstack([reverb(twice[0], 3.8, 0.0), reverb(twice[1], 3.8, 1.3)])[:, LOOP:]
    wet = np.vstack([circular_lowpass(wet[0], 3200.0), circular_lowpass(wet[1], 3200.0)])

    mix = loop + wet
    mix -= mix.mean(axis=1, keepdims=True)
    mix = np.tanh(1.2 * mix / np.max(np.abs(mix))) / np.tanh(1.2)
    return 0.89 * mix  # about -1 dBFS peak


def main():
    out = os.path.abspath(sys.argv[1] if len(sys.argv) > 1 else DEFAULT_OUT)
    os.makedirs(os.path.dirname(out), exist_ok=True)
    mix = compose()
    pcm = np.clip(mix.T * 32767.0, -32768, 32767).astype(np.int16)
    with wave.open(out, "wb") as f:
        f.setnchannels(2)
        f.setsampwidth(2)
        f.setframerate(SR)
        f.writeframes(pcm.tobytes())
    print(f"wrote {out}: {LOOP / SR:.1f} s, {SR} Hz, stereo")


if __name__ == "__main__":
    main()
