"""Assemble the sound effects of the campaign's ending (CampaignEnding) from recorded and designed CC0 samples
(see Tools/Audio/samples/README.md), cut to the timing of its animation:

    ending_item_1..5.wav   an item appears: a glass ting and a shine, a step higher each time
    ending_drop_1..5.wav   its light flies (0.55 s, as long as the Mote) and lands in the vial: a splash and bubbles
    ending_charge.wav      1.55 s: the vial shakes and brightens, up to the flash
    ending_flash.wav       the flash of the finished serum: a deep hit, a chord of light and sparks
    ending_flow.wav        6 s loop: the serum bubbling and glittering while its picture is up
    ending_name.wav        the serum's name springs out
    ending_sweep.wav       the second flash (0.5 s to its peak), into the dawn

The tuned samples are moved to D, the key of ending_lab.ogg and ending_dawn.ogg.

    python Tools/Audio/assemble_ending_sounds.py [output_dir]      (needs numpy and ffmpeg)
"""

import os
import subprocess
import sys
import wave

import numpy as np

SR = 44100
HERE = os.path.dirname(os.path.abspath(__file__))
SAMPLES = os.path.join(HERE, "samples", "ending")
DEFAULT_OUT = os.path.join(HERE, "..", "..", "Assets", "_Game", "Audio", "Ending", "Resources", "EndingAudio")
# Seconds, as in CampaignEnding: a light's flight, and the shaking plus the rise of the flash.
FLIGHT, CHARGE = 0.55, 1.55


def load(number, start=0.0, end=None, semitones=0.0):
    """A sample as stereo, its peak at 1, cut to start..end seconds and played `semitones` higher."""
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", os.path.join(SAMPLES, f"{number}.mp3"), "-f", "f32le", "-ac", "2",
                          "-ar", str(SR), "-"], capture_output=True, check=True).stdout
    x = np.frombuffer(raw, np.float32).reshape(-1, 2).T.astype(float)
    x = x[:, int(start * SR):None if end is None else int(end * SR)]
    if semitones:
        at = np.arange(0, x.shape[1] - 1, 2 ** (semitones / 12))
        x = np.vstack([np.interp(at, np.arange(x.shape[1]), c) for c in x])
    x = x - x.mean(axis=1, keepdims=True)
    return edges(x / np.max(np.abs(x)), 0.003, 0.02)


def edges(x, fade_in, fade_out):
    x = x.copy()
    a, b = min(x.shape[1], max(1, int(fade_in * SR))), min(x.shape[1], max(1, int(fade_out * SR)))
    x[:, :a] *= np.linspace(0, 1, a)
    x[:, -b:] *= np.linspace(1, 0, b)
    return x


def highpass(x, cutoff):
    freqs = np.maximum(np.fft.rfftfreq(x.shape[1], 1 / SR), 1.0)
    return np.fft.irfft(np.fft.rfft(x, axis=1) / np.sqrt(1 + (cutoff / freqs) ** 4), x.shape[1], axis=1)


def lowpass(x, cutoff):
    freqs = np.fft.rfftfreq(x.shape[1], 1 / SR)
    return np.fft.irfft(np.fft.rfft(x, axis=1) / np.sqrt(1 + (freqs / cutoff) ** 4), x.shape[1], axis=1)


def limit(x, top, seconds=0.012):
    """Turns a loop down smoothly round anything louder than `top` (no clipping, so no crackle)."""
    n = int(seconds * SR)
    level = np.max(np.abs(x), axis=0)
    around = np.lib.stride_tricks.sliding_window_view(np.concatenate([level[-n:], level, level[:n]]), 2 * n + 1).max(axis=1)
    gain = np.minimum(1.0, top / np.maximum(around, 1e-9))
    window = np.hanning(2 * n + 1)
    return x * np.convolve(np.concatenate([gain[-n:], gain, gain[:n]]), window / window.sum(), "valid")


def onset(x, share=0.5):
    """Seconds until the sample first reaches this share of its peak."""
    return int(np.argmax(np.max(np.abs(x), axis=0) >= share)) / SR


def place(out, at, x, gain):
    i = int(round(at * SR))
    skip = max(0, -i)
    n = min(out.shape[1] - max(i, 0), x.shape[1] - skip)
    if n > 0:
        out[:, max(i, 0):max(i, 0) + n] += gain * x[:, skip:skip + n]


def blank(seconds):
    return np.zeros((2, int(seconds * SR)))


def rise(x, power):
    return x * np.linspace(0, 1, x.shape[1]) ** power


def item(i):
    step = (0, 3, 5, 7, 12)[i]  # D minor pentatonic, over the lab's music
    out = blank(1.5)
    place(out, 0.0, load(170237, 0, 1.2, step - 1), 0.8)
    place(out, 0.02, load(879797, 0, 1.4, step - 14), 0.45)
    return edges(out, 0.002, 0.5)


def drop(i):
    out = blank(1.7)
    whoosh = highpass(load(876167, 0, None, i), 120)
    place(out, FLIGHT - 0.12 - onset(whoosh, 0.95), whoosh, 0.45)
    splash = load(792925, 0, None, -3 + i)
    place(out, FLIGHT - onset(splash), splash, 0.9)
    place(out, FLIGHT + 0.02, load(524222, 0, 0.3, -5 + i), 0.5)
    place(out, FLIGHT + 0.03, edges(load(235779, 0, 0.7), 0.01, 0.4), 0.4)
    # The fuller the vial, the higher it gurgles.
    place(out, FLIGHT + 0.08, edges(load((862159, 862161)[i % 2], 0, None, 1.5 * i - 2), 0.02, 0.5), 0.4)
    return edges(out, 0.002, 0.35)


def charge():
    out = blank(CHARGE)
    place(out, 0, rise(load(886827, 2.7, 2.7 + CHARGE), 1.3), 0.7)
    place(out, 0, rise(highpass(load(104363, 3.2, 3.2 + CHARGE), 300), 1.5), 0.5)
    place(out, 0, rise(load(862161, 0, None, 3), 0.7), 0.35)
    place(out, 0.75, rise(load(862159, 0, None, 7), 0.7), 0.4)
    # The sparks of the flash, backwards: they rush in to where it starts.
    back = load(880771, 0, CHARGE, 3)[:, ::-1]
    place(out, CHARGE - back.shape[1] / SR, back, 0.6)
    return edges(out, 0.05, 0.03)


def flash():
    out = blank(4.6)
    hit = load(749465)
    start = onset(hit, 0.8)
    place(out, 0.0, edges(hit[:, int(max(0, start - 0.01) * SR):], 0.004, 0.1), 0.85)
    light = load(880764, 0, None, 5)
    place(out, 0.0, edges(light[:, int(onset(light, 0.4) * SR):], 0.01, 0.3), 0.6)
    place(out, 0.02, load(880771, 0, None, 3), 0.5)
    return edges(out, 0.002, 1.2)


def flow():
    seconds, cross = 6.0, 1.0
    def loop(x):
        """Fades the second after the loop's end into its start, so it repeats without a seam."""
        n, c = int(seconds * SR), int(cross * SR)
        x = np.tile(x, 1 + (n + c) // x.shape[1])
        body = x[:, :n].copy()
        k = np.linspace(0, np.pi / 2, c)
        body[:, :c] = body[:, :c] * np.sin(k) + x[:, n:n + c] * np.cos(k)
        return body
    def steady(number, start, end=None):
        x = load(number, start, end)[:, int(0.03 * SR):-int(0.03 * SR)]
        return x / np.sqrt(np.mean(x ** 2))
    mix = loop(steady(361540, 2.5, 10.0)) + 0.5 * loop(highpass(steady(145797, 0.1, 4.0), 200)) \
        + 0.3 * loop(lowpass(highpass(steady(875330, 2.0, 10.0), 900), 5000))
    # Holds down the single loud pops, so the whole can be heard under the music.
    return limit(mix, 3.0)


def name():
    return edges(load(878614, 0, None, 1), 0.002, 0.5)


def sweep():
    x = load(877981)
    out = blank(3.4)
    place(out, 0.5 - onset(x, 0.9), x, 1.0)
    return edges(out, 0.01, 0.8)


def write(folder, file, x, peak):
    x = x / np.max(np.abs(x)) * peak
    with wave.open(os.path.join(folder, file + ".wav"), "wb") as f:
        f.setnchannels(2)
        f.setsampwidth(2)
        f.setframerate(SR)
        f.writeframes((x.T * 32767).astype("<i2").tobytes())
    print(f"{file}: {x.shape[1] / SR:.2f} s, peak {peak}")


if __name__ == "__main__":
    out_dir = sys.argv[1] if len(sys.argv) > 1 else DEFAULT_OUT
    os.makedirs(out_dir, exist_ok=True)
    # The peaks are the mix: CampaignEnding plays them all at one volume.
    for n in range(5):
        write(out_dir, f"ending_item_{n + 1}", item(n), 0.55)
        write(out_dir, f"ending_drop_{n + 1}", drop(n), 0.9)
    write(out_dir, "ending_charge", charge(), 0.75)
    write(out_dir, "ending_flash", flash(), 0.92)
    write(out_dir, "ending_flow", flow(), 0.5)
    write(out_dir, "ending_name", name(), 0.4)
    write(out_dir, "ending_sweep", sweep(), 0.6)
