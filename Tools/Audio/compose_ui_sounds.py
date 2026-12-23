"""Synthesise the menu's UI sounds for Guardian of Dawn (original, made entirely here).

    ui_click.wav      a short, soft metal tick for every menu button
    level_select.wav  choosing a map: a low drum and a D major swell, the dawn answering the
                      D minor menu theme (compose_menu_theme.py)
    victory.wav       the map held: a timpani roll and a brass fanfare rising to a bright D major
    defeat.wav        the wall has fallen: the collapse, then a slow brass line falling in D minor

    dawn.wav          a day begins: a hand-cranked siren winding up and down over a low horn
    storm_warning.wav a solar storm is coming: three harsh two-tone alarms and a crackle
    day_cleared.wav   a day held: a drum and two warm brass notes settling, much smaller than victory

    python Tools/Audio/compose_ui_sounds.py [output_dir]

Default output: Assets/_Game/Audio/UI (44.1 kHz, 16-bit stereo).
"""

import os
import sys
import wave

import numpy as np

SR = 44100
RNG = np.random.default_rng(2026)
DEFAULT_OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Game", "Audio", "UI")


def hz(midi):
    return 440.0 * 2.0 ** ((midi - 69) / 12.0)


def seconds(n):
    return np.arange(int(n * SR)) / SR


def highpass_noise(n, cutoff):
    spectrum = np.fft.rfft(RNG.standard_normal(n))
    freqs = np.fft.rfftfreq(n, 1.0 / SR)
    spectrum *= 1.0 / np.sqrt(1.0 + (cutoff / np.maximum(freqs, 1.0)) ** 4)
    return np.fft.irfft(spectrum, n)


def echo_room(x, taps=((0.031, 0.35), (0.047, 0.25), (0.071, 0.18), (0.113, 0.11)), spread=0.004):
    """A few early reflections, offset per channel, for a sense of a stone room."""
    out = np.zeros((2, len(x)))
    for ch in range(2):
        out[ch] += x
        for delay, gain in taps:
            d = int((delay + ch * spread) * SR)
            out[ch, d:] += gain * x[: len(x) - d]
    return out


def tail_reverb(x, length, decay):
    """Convolve with a short decaying noise burst (an impulse response made from noise)."""
    t = seconds(length)
    out = []
    for _ in range(2):
        ir = RNG.standard_normal(len(t)) * np.exp(-t / decay)
        ir[0] = 0.0
        ir /= np.sqrt(np.sum(ir ** 2))
        wet = np.fft.irfft(np.fft.rfft(x, len(x) + len(t)) * np.fft.rfft(ir, len(x) + len(t)))
        out.append(wet[: len(x)])
    return np.vstack(out)


def finish(stereo, peak, fade_seconds=0.01):
    stereo = stereo - stereo.mean(axis=1, keepdims=True)
    fade = min(len(stereo[0]), int(fade_seconds * SR))
    stereo[:, -fade:] *= np.linspace(1.0, 0.0, fade) ** 2
    return stereo / np.max(np.abs(stereo)) * peak


def click():
    t = seconds(0.16)
    body = np.sin(2 * np.pi * 220.0 * t) * np.exp(-t / 0.018)
    freq = 1250.0 + 650.0 * np.exp(-t / 0.006)
    ping = np.sin(2 * np.pi * np.cumsum(freq) / SR) * np.exp(-t / 0.028)
    ping += 0.35 * np.sin(2 * np.pi * 2.71 * 1250.0 * t) * np.exp(-t / 0.012)
    tick = highpass_noise(len(t), 2500.0) * np.exp(-t / 0.004)
    dry = 0.55 * body + 0.6 * ping + 0.25 * tick / np.max(np.abs(tick))
    dry *= np.clip(t / 0.0015, 0.0, 1.0)
    return finish(echo_room(dry, taps=((0.019, 0.18), (0.029, 0.1)), spread=0.003), 0.7)


def level_select():
    t = seconds(2.6)
    n = len(t)

    # The drum: a pitch drop, like the menu theme's, but closer.
    freq = 46.0 + 44.0 * np.exp(-t / 0.06)
    drum = np.sin(2 * np.pi * np.cumsum(freq) / SR) * np.exp(-t / 0.5)
    drum += 0.3 * highpass_noise(n, 1800.0) * np.exp(-t / 0.012) / 3.0

    # The dawn: D major, voiced low to high, each note entering a little later and swelling.
    swell = np.zeros(n)
    for i, midi in enumerate((50, 57, 62, 66, 69, 74)):
        start = 0.04 + 0.055 * i
        local = np.clip(t - start, 0.0, None)
        env = (1.0 - np.exp(-local / 0.12)) * np.exp(-local / 0.9) * (t >= start)
        f = hz(midi)
        tone = np.sin(2 * np.pi * f * local) + 0.3 * np.sin(2 * np.pi * 2 * f * local) + 0.12 * np.sin(2 * np.pi * 3 * f * local)
        swell += env * tone * (0.8 if midi < 60 else 0.55)

    # A rising shimmer of bright noise behind the chord.
    shimmer = highpass_noise(n, 4000.0)
    shimmer *= np.clip(t / 0.35, 0.0, 1.0) * np.exp(-t / 0.45)
    shimmer /= np.max(np.abs(shimmer))

    # A high bell on top, like the theme's melody, landing on the root.
    bell = np.zeros(n)
    start = 0.32
    local = np.clip(t - start, 0.0, None)
    for ratio, gain, decay in ((1.0, 1.0, 1.1), (2.0, 0.3, 0.7), (2.76, 0.18, 0.4)):
        bell += gain * np.sin(2 * np.pi * hz(86) * ratio * local) * np.exp(-local / decay) * (t >= start)

    dry = 0.9 * drum + 0.5 * swell + 0.08 * shimmer + 0.22 * bell
    dry *= np.clip(t / 0.002, 0.0, 1.0)
    wet = tail_reverb(dry, 2.2, 0.55)
    stereo = np.vstack([dry, dry]) + 0.6 * wet
    return finish(stereo, 0.85, fade_seconds=0.8)


def brass(midi, length, swell=0.12, release=0.5, vibrato=0.0):
    """A soft brass voice: harmonics that open up as it gets louder, a little breath, optional vibrato."""
    t = np.arange(int((length + release) * SR)) / SR
    env = np.clip(t / swell, 0.0, 1.0) ** 1.5
    env *= np.where(t > length, np.clip(1.0 - (t - length) / release, 0.0, 1.0) ** 2, 1.0)
    f = hz(midi) * (1.0 + vibrato * np.sin(2 * np.pi * 5.2 * t) * np.clip((t - 0.25) / 0.4, 0.0, 1.0))
    phase = 2 * np.pi * np.cumsum(f) / SR
    out = np.zeros(len(t))
    for k in range(1, 13):
        if hz(midi) * k > 9000:
            break
        # Upper harmonics only come in as the note swells: the brassy "opening" of the tone.
        out += (1.0 / k) * np.sin(k * phase) * env ** (1.0 + 0.35 * k)
    breath = highpass_noise(len(t), 1500) * env * 0.02
    return out + breath


def timpani(t, start, pitch=73.4, gain=1.0):
    local = np.clip(t - start, 0.0, None)
    hit = np.sin(2 * np.pi * np.cumsum(pitch + 25 * np.exp(-local / 0.03)) / SR) * np.exp(-local / 0.6)
    hit += 0.3 * highpass_noise(len(t), 300) * np.exp(-local / 0.02) / 3
    return gain * hit * (t >= start)


def victory():
    length = 4.6
    t = np.arange(int(length * SR)) / SR
    out = np.zeros(len(t))
    # Timpani roll building into the first hit.
    for i in range(14):
        out += timpani(t, 0.03 * i, gain=0.15 + 0.03 * i)
    out += timpani(t, 0.45, gain=1.0)
    # Fanfare: D4 - A4 - D5, then the held chord.
    for start, midi, length_s, gain in ((0.45, 62, 0.28, 0.7), (0.78, 69, 0.28, 0.75), (1.1, 74, 2.2, 0.9)):
        note = brass(midi, length_s, swell=0.05, release=0.6, vibrato=0.004)
        i = int(start * SR)
        out[i:i + len(note)] += gain * note[: len(out) - i]
    for midi, gain in ((50, 0.55), (57, 0.5), (62, 0.45), (66, 0.45), (69, 0.4)):  # D major under it
        note = brass(midi, 2.0, swell=0.25, release=1.0)
        i = int(1.1 * SR)
        out[i:i + len(note)] += gain * note[: len(out) - i]
    out += timpani(t, 1.1, gain=0.8) + timpani(t, 1.1, pitch=55.0, gain=0.5)
    # Bright air over the final chord.
    air = highpass_noise(len(t), 5000) * np.clip((t - 1.1) / 0.5, 0.0, 1.0) * np.exp(-np.clip(t - 1.6, 0.0, None) / 1.0)
    out += 0.03 * air / np.max(np.abs(air))
    wet = tail_reverb(out, 2.5, 0.7)
    return finish(np.vstack([out, out]) + 0.5 * wet, 0.85, fade_seconds=0.8)


def defeat():
    length = 5.2
    t = np.arange(int(length * SR)) / SR
    out = np.zeros(len(t))
    # The wall comes down: a heavy crash, then stone tumbling and a long rumble.
    crash = np.sin(2 * np.pi * np.cumsum(70 + 60 * np.exp(-t / 0.1)) / SR) * np.exp(-t / 0.7)
    crash += 0.6 * highpass_noise(len(t), 200) * np.exp(-t / 0.15) / 3
    rumble = highpass_noise(len(t), 30)
    rumble = np.fft.irfft(np.fft.rfft(rumble) / np.sqrt(1 + (np.fft.rfftfreq(len(t), 1 / SR) / 250) ** 4), len(t))
    rumble *= np.exp(-t / 1.4)
    out += 0.9 * crash / np.max(np.abs(crash)) + 0.5 * rumble / np.max(np.abs(rumble))
    for _ in range(16):
        when = 0.1 + RNG.exponential(0.5)
        if when < length - 1.0:
            out += timpani(t, when, pitch=RNG.uniform(60, 140), gain=RNG.uniform(0.05, 0.2) * np.exp(-when))
    # Lament: D4 C4 Bb3 A3 over a low D drone, ending on D minor.
    drone = brass(38, 3.6, swell=0.8, release=1.0)
    i = int(0.9 * SR)
    out[i:i + len(drone)] += 0.35 * drone[: len(out) - i]
    for start, midi, length_s in ((0.9, 62, 0.65), (1.6, 60, 0.65), (2.3, 58, 0.65), (3.0, 57, 1.2)):
        note = brass(midi, length_s, swell=0.18, release=0.6, vibrato=0.003)
        i = int(start * SR)
        out[i:i + len(note)] += 0.6 * note[: len(out) - i]
    for midi in (50, 53, 57):
        note = brass(midi, 1.4, swell=0.5, release=1.0)
        i = int(3.3 * SR)
        out[i:i + len(note)] += 0.3 * note[: len(out) - i]
    out += timpani(t, 3.3, pitch=55.0, gain=0.6)
    wet = tail_reverb(out, 2.8, 0.8)
    return finish(np.vstack([out, out]) + 0.55 * wet, 0.85, fade_seconds=1.0)


def dawn():
    t = seconds(4.2)
    # The siren: speed winds up, holds, runs down; louder and brighter the faster it turns.
    speed = np.clip(t / 1.3, 0.0, 1.0) ** 0.7 * np.where(t > 2.1, np.exp(-np.clip(t - 2.1, 0.0, None) / 1.1), 1.0)
    phase = 2 * np.pi * np.cumsum(150.0 + 370.0 * speed) / SR
    siren = np.zeros(len(t))
    for k, gain in ((1, 1.0), (2, 0.45), (3, 0.35), (4, 0.12), (5, 0.1)):
        siren += gain * speed ** (1.0 + 0.3 * k) * np.sin(k * phase)
        siren += 0.6 * gain * speed ** (1.0 + 0.3 * k) * np.sin(k * phase * 1.189)  # the second rotor, a minor third up
    out = 0.32 * siren
    for midi, gain in ((38, 0.6), (45, 0.4)):
        note = brass(midi, 2.2, swell=0.5, release=1.2)
        out[:len(note)] += gain * note
    out += timpani(t, 0.0, gain=0.8) + timpani(t, 1.3, gain=0.6)
    wet = tail_reverb(out, 2.4, 0.7)  # heard across the city, so mostly echo
    return finish(0.7 * np.vstack([out, out]) + 0.7 * wet, 0.7, fade_seconds=0.8)


def storm_warning():
    t = seconds(2.6)
    out = np.zeros(len(t))
    for i in range(3):
        for start, freq in ((0.55 * i, 880.0), (0.55 * i + 0.2, 659.3)):
            local = np.clip(t - start, 0.0, None)
            gate = np.clip(local / 0.008, 0.0, 1.0) * np.clip((0.19 - local) / 0.03, 0.0, 1.0)
            out += gate * sum(np.sin(2 * np.pi * freq * k * local) / k for k in (1, 3, 5))
    out *= 0.6
    # The light gathering: crackle that thickens under a rising hum.
    crackle = highpass_noise(len(t), 3000.0) * (RNG.random(len(t)) < 0.004 + 0.01 * t / t[-1])
    crackle = np.convolve(crackle, np.exp(-seconds(0.004) / 0.0008))[:len(t)]
    hum = np.sin(2 * np.pi * np.cumsum(90.0 + 50.0 * t) / SR) + 0.4 * np.sin(4 * np.pi * np.cumsum(90.0 + 50.0 * t) / SR)
    swell = np.clip(t / 1.4, 0.0, 1.0) * np.exp(-np.clip(t - 1.6, 0.0, None) / 0.4)
    out += swell * (0.35 * crackle / np.max(np.abs(crackle)) + 0.4 * hum)
    wet = tail_reverb(out, 1.2, 0.3)
    return finish(np.vstack([out, out]) + 0.3 * wet, 0.8, fade_seconds=0.4)


def day_cleared():
    t = seconds(3.0)
    out = timpani(t, 0.0, gain=0.7)
    for start, midi, length_s, gain in ((0.05, 57, 0.4, 0.5), (0.5, 62, 1.1, 0.6), (0.5, 50, 1.1, 0.45), (0.5, 57, 1.1, 0.35),
                                        (0.6, 66, 1.0, 0.3)):  # A3, then D major opening under D4
        note = brass(midi, length_s, swell=0.14, release=0.9, vibrato=0.003)
        i = int(start * SR)
        out[i:i + len(note)] += gain * note[: len(out) - i]
    out += timpani(t, 0.5, gain=0.5)
    wet = tail_reverb(out, 2.0, 0.6)
    return finish(np.vstack([out, out]) + 0.5 * wet, 0.7, fade_seconds=0.7)


def write(path, stereo):
    pcm = np.clip(stereo.T * 32767.0, -32768, 32767).astype(np.int16)
    with wave.open(path, "wb") as f:
        f.setnchannels(2)
        f.setsampwidth(2)
        f.setframerate(SR)
        f.writeframes(pcm.tobytes())
    print(f"wrote {path}: {stereo.shape[1] / SR:.2f} s")


def main():
    out_dir = os.path.abspath(sys.argv[1] if len(sys.argv) > 1 else DEFAULT_OUT)
    os.makedirs(out_dir, exist_ok=True)
    write(os.path.join(out_dir, "ui_click.wav"), click())
    write(os.path.join(out_dir, "level_select.wav"), level_select())
    write(os.path.join(out_dir, "victory.wav"), victory())
    write(os.path.join(out_dir, "defeat.wav"), defeat())
    write(os.path.join(out_dir, "dawn.wav"), dawn())
    write(os.path.join(out_dir, "storm_warning.wav"), storm_warning())
    write(os.path.join(out_dir, "day_cleared.wav"), day_cleared())


if __name__ == "__main__":
    main()
