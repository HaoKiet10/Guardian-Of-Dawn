"""Assemble the Chain Tesla attack sound from recorded CC0 samples (see Tools/Audio/samples/README.md).

    chain_tesla.wav  0.75 s: a real Tesla-coil crack, two smaller cracks as the arc jumps to the next
                     targets, a low thump under the first one for weight, then a fading crackle

    python Tools/Audio/assemble_tesla_sound.py [output_dir]

Needs ffmpeg on PATH. Default output: Assets/_Game/Audio/Structures. Its volume in the game is set in
GameAudioSetup.cs; re-measure and re-level it there if you change the mix.
"""

import os
import sys

import numpy as np

from assemble_build_sounds import DEFAULT_OUT, SR, cut, finish, load, place, rms, stereo, write

# The crack in tesla_spark_bmaczero.wav starts about 0.12 s in; the rest before it is room noise.
SPARK = (0.115, 0.336)
# A steady stretch of electric_snaploop_faxcorp.wav for the fading crackle.
SNAP_TAIL = (0.6, 1.05)
# The heavy start of electric_shieldhit_faxcorp.wav, filtered down to a low thump.
THUMP = (0.04, 0.40)


def lowpass(x, cutoff):
    spectrum = np.fft.rfft(x)
    freqs = np.fft.rfftfreq(len(x), 1.0 / SR)
    return np.fft.irfft(spectrum / np.sqrt(1.0 + (freqs / cutoff) ** 4), len(x))


def repitch(x, ratio):
    """Play the sample faster (higher and shorter) by ratio."""
    positions = np.arange(0, len(x) - 1, ratio)
    return np.interp(positions, np.arange(len(x)), x)


def peak_norm(x):
    return x / np.max(np.abs(x))


def chain_tesla():
    spark = peak_norm(cut(load("tesla_spark_bmaczero.wav"), *SPARK, fade=0.002))
    sustain = peak_norm(load("tesla_continuousspark_bmaczero.wav"))
    snap = peak_norm(load("electric_groundhit_faxcorp.wav"))
    tail = cut(load("electric_snaploop_faxcorp.wav"), *SNAP_TAIL, fade=0.02)
    tail *= np.linspace(1.0, 0.0, len(tail)) ** 1.5
    thump = cut(load("electric_shieldhit_faxcorp.wav"), *THUMP, fade=0.004)
    thump = peak_norm(lowpass(thump, 220.0)) * np.exp(-np.arange(len(thump)) / (0.09 * SR))

    out = np.zeros(int(0.75 * SR))
    # The main strike: the coil's crack with a sharper snap on top and a thump underneath.
    place(out, 0.000, spark, 1.0)
    place(out, 0.000, snap, 0.45)
    place(out, 0.000, thump, 0.5)
    place(out, 0.015, sustain, 0.4)
    # The arc jumps on to two more targets, each crack a little higher and softer.
    place(out, 0.150, repitch(spark, 1.08), 0.6)
    place(out, 0.165, sustain, 0.25)
    place(out, 0.280, repitch(spark, 1.16), 0.38)
    # The crackle dies away.
    place(out, 0.300, tail, 0.018 / rms(tail))
    return finish(stereo(out), 0.85)


def main():
    out_dir = os.path.abspath(sys.argv[1] if len(sys.argv) > 1 else DEFAULT_OUT)
    os.makedirs(out_dir, exist_ok=True)
    write(os.path.join(out_dir, "chain_tesla.wav"), chain_tesla())


if __name__ == "__main__":
    main()
