"""Assemble the construction sounds from recorded CC0 samples (see Tools/Audio/samples/README.md).

    build_start.wav  1.2 s, as long as LevelRun.buildSeconds: two saw strokes, then three hammer blows
    build_done.wav   the last heavy blow, the plank settling, a soft creak and a quiet ready chime

    python Tools/Audio/assemble_build_sounds.py [output_dir]

Needs ffmpeg on PATH to decode the .ogg samples. Default output: Assets/_Game/Audio/Structures.
"""

import os
import subprocess
import sys
import wave

import numpy as np

SR = 44100
HERE = os.path.dirname(os.path.abspath(__file__))
SAMPLES = os.path.join(HERE, "samples")
DEFAULT_OUT = os.path.join(HERE, "..", "..", "Assets", "_Game", "Audio", "Structures")

# The saw recording: two consecutive strokes (seconds into saw_starninjas.ogg).
SAW_STROKES = ((0.70, 1.02), (1.08, 1.46))


def load(name):
    """Decode a sample to mono float at 44.1 kHz."""
    raw = subprocess.run(
        ["ffmpeg", "-v", "error", "-i", os.path.join(SAMPLES, name), "-f", "s16le", "-ac", "1", "-ar", str(SR), "-"],
        check=True, capture_output=True,
    ).stdout
    return np.frombuffer(raw, np.int16).astype(float) / 32768.0


def cut(x, start, end, fade=0.012):
    seg = x[int(start * SR): int(end * SR)].copy()
    n = int(fade * SR)
    seg[:n] *= np.linspace(0.0, 1.0, n)
    seg[-n:] *= np.linspace(1.0, 0.0, n)
    return seg


def rms(x):
    return np.sqrt(np.mean(x ** 2))


def place(buffer, start, signal, gain):
    i = int(start * SR)
    end = min(len(buffer), i + len(signal))
    buffer[i:end] += gain * signal[: end - i]


def stereo(mono, width=0.004):
    """A touch of width: the right channel a few milliseconds behind, a little softer."""
    d = int(width * SR)
    right = np.concatenate([np.zeros(d), mono[:-d]])
    return np.vstack([mono, 0.92 * mono + 0.08 * right])


def finish(st, peak):
    st = st - st.mean(axis=1, keepdims=True)
    n = int(0.03 * SR)
    st[:, -n:] *= np.linspace(1.0, 0.0, n) ** 2
    return st / np.max(np.abs(st)) * peak


def build_start():
    saw = load("saw_starninjas.ogg")
    strokes = [cut(saw, a, b) for a, b in SAW_STROKES]
    level = 0.12  # saw strokes sit a little under the hammer blows
    out = np.zeros(int(1.45 * SR))  # blows ring on a little past 1.2 s
    place(out, 0.00, strokes[0], level / rms(strokes[0]))
    place(out, 0.33, strokes[1], level / rms(strokes[1]))
    for when, name, gain in ((0.76, "impactWood_light_001.ogg", 0.55), (0.92, "impactWood_medium_001.ogg", 0.7), (1.06, "impactWood_medium_003.ogg", 0.8)):
        hit = load(name)
        place(out, when, hit / np.max(np.abs(hit)), gain)
    return finish(stereo(out), 0.85)


def build_done():
    out = np.zeros(int(0.9 * SR))
    heavy = load("impactWood_heavy_001.ogg")
    plank = load("impactPlank_medium_002.ogg")
    creak = load("creak3.ogg")
    place(out, 0.00, heavy / np.max(np.abs(heavy)), 1.0)
    place(out, 0.03, plank / np.max(np.abs(plank)), 0.55)
    place(out, 0.14, creak / np.max(np.abs(creak)), 0.18)
    # A quiet, soft "ready" chime on top, so the player hears the structure is done.
    t = np.arange(int(0.6 * SR)) / SR
    chime = sum(g * np.sin(2 * np.pi * f * t) * np.exp(-t / d) for f, g, d in ((1174.7, 1.0, 0.2), (1760.0, 0.4, 0.14)))
    chime *= np.clip(t / 0.006, 0.0, 1.0)
    place(out, 0.2, chime, 0.12)
    return finish(stereo(out), 0.85)


def write(path, st):
    pcm = np.clip(st.T * 32767.0, -32768, 32767).astype(np.int16)
    with wave.open(path, "wb") as f:
        f.setnchannels(2)
        f.setsampwidth(2)
        f.setframerate(SR)
        f.writeframes(pcm.tobytes())
    print(f"wrote {os.path.basename(path)}: {st.shape[1] / SR:.2f} s")


def main():
    out_dir = os.path.abspath(sys.argv[1] if len(sys.argv) > 1 else DEFAULT_OUT)
    os.makedirs(out_dir, exist_ok=True)
    write(os.path.join(out_dir, "build_start.wav"), build_start())
    write(os.path.join(out_dir, "build_done.wav"), build_done())


if __name__ == "__main__":
    main()
