"""Compose the two pieces of the campaign's ending, "Bình Minh Trở Lại" (CampaignEnding), as loops:

  ending_lab.ogg    16 s, D minor: a held low D, a ticking bell figure and a drum that quickens, under the
                    five items being poured into the vial.
  ending_dawn.ogg   about 53 s, D major: a timpani and brass hit on its first beat (it starts with the flash of
                    the finished serum), then the menu theme's melody turned to major, with strings and bells.

Original and fully synthesised, with the voices of compose_menu_theme.py and compose_ui_sounds.py.

    python Tools/Audio/compose_ending_theme.py      (needs numpy and ffmpeg)
"""

import os
import subprocess
import sys
import tempfile
import wave

import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import compose_menu_theme as m  # noqa: E402
import compose_ui_sounds as ui  # noqa: E402

SR = m.SR
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Game", "Audio", "Ending", "Resources", "EndingAudio")
TAIL = 10 * SR


def loop_mix(dry, loop, hall, darkness):
    """Folds the tail onto the start and adds the hall in steady state, so the file loops without a seam."""
    out = dry[:, :loop].copy()
    out[:, :TAIL] += dry[:, loop:loop + TAIL]
    send = 0.45 * np.concatenate([out, out], axis=1)
    wet = np.vstack([m.reverb(send[0], hall, 0.0), m.reverb(send[1], hall, 1.3)])[:, loop:]
    wet = np.vstack([m.circular_lowpass(w, darkness) for w in wet])
    mix = out + wet
    mix -= mix.mean(axis=1, keepdims=True)
    mix = np.tanh(1.3 * mix / np.max(np.abs(mix))) / np.tanh(1.3)
    return 0.87 * mix


def lab():
    beat, beats = 0.5, 32
    loop = int(beats * beat * SR)
    pads, lows, bells, drums = (np.zeros((2, loop + TAIL)) for _ in range(4))
    chords = [(38, [57, 62, 65]), (34, [58, 62, 65]), (43, [58, 62, 67]), (33, [57, 61, 64])]
    for i, (bass, voicing) in enumerate(chords):
        start = i * 8 * beat
        for j, note in enumerate(voicing):
            m.add(pads, start, m.pad_note(note, 8 * beat), pan=-0.5 + 0.5 * j)
        m.add(lows, start, m.bass_note(bass, 8 * beat))
        figure = [voicing[0], voicing[1], voicing[2], voicing[1] + 12]
        for k in range(16):  # eighth notes, leaning in towards the end of the loop
            gain = 0.35 + 0.4 * (i * 16 + k) / 64
            m.add(bells, start + k * beat / 2, gain * m.bell(figure[k % 4] + 12, 0.1), pan=0.5 * (-1) ** k)
        for k in range(0, 8, 2 if i < 2 else 1):
            m.add(drums, start + k * beat, m.drum(1.0 if k % 4 == 0 else 0.5))
    return loop_mix(0.5 * pads + 0.42 * lows + 0.2 * bells + 0.4 * drums, loop, 3.0, 3000.0)


# (bass, voicing) per four-beat bar.
D, A, BM, G, EM = (38, [57, 62, 66, 69]), (33, [57, 61, 64, 69]), (35, [59, 62, 66, 71]), (43, [55, 59, 62, 67]), (40, [55, 59, 64, 67])
DAWN = [D, A, BM, G, D, G, EM, A] + [D, A, BM, G, EM, A, D, D]
# (beat, midi, beats): the menu theme's rising line, now answered in major.
MELODY = [
    (4, 69, 2), (6, 73, 2), (8, 74, 3), (11, 73, 1), (12, 71, 2), (14, 69, 2),
    (16, 66, 2), (18, 69, 2), (20, 71, 3), (23, 69, 1), (24, 67, 2), (26, 66, 2), (28, 64, 3),
    (32, 74, 3), (35, 73, 1), (36, 76, 3), (39, 73, 1), (40, 78, 3), (43, 76, 1), (44, 74, 2), (46, 71, 2),
    (48, 71, 2), (50, 74, 2), (52, 73, 2), (54, 76, 2), (56, 74, 6),
]


def dawn():
    beat = 60.0 / 72.0
    loop = int(len(DAWN) * 4 * beat * SR)
    pads, lows, bells, drums, horns = (np.zeros((2, loop + TAIL)) for _ in range(5))
    for i, (bass, voicing) in enumerate(DAWN):
        start = i * 4 * beat
        for j, note in enumerate(voicing):
            m.add(pads, start, m.pad_note(note, 4 * beat), pan=-0.6 + 1.2 * j / (len(voicing) - 1))
            if i >= 8:
                m.add(pads, start, 0.4 * m.pad_note(note + 12, 4 * beat), pan=0.6 - 1.2 * j / (len(voicing) - 1))
        m.add(lows, start, m.bass_note(bass, 4 * beat))
        for k in range(8):  # a running bell figure, brighter in the second half
            note = voicing[(0, 1, 2, 3, 2, 1, 2, 3)[k]] + 12
            m.add(bells, start + k * beat / 2, (0.22 if i < 8 else 0.34) * m.bell(note, 0.2), pan=0.55 * (-1) ** k)
        if i >= 8:
            m.add(drums, start, m.drum(0.9))
            m.add(drums, start + 2.5 * beat, m.drum(0.45))
    for at, note, length in MELODY:
        m.add(bells, at * beat, m.bell(note, length * beat), pan=-0.15)
        if at >= 32:
            m.add(horns, at * beat, 0.8 * ui.brass(note - 12, length * beat, swell=0.12, release=0.6, vibrato=0.003), pan=0.2)
    # The flash: timpani and a full brass chord on the first beat.
    t = np.arange(5 * SR) / SR
    hit = ui.timpani(t, 0.0, gain=1.0) + ui.timpani(t, 0.0, pitch=55.0, gain=0.6)
    m.add(drums, 0.0, 1.6 * hit)
    for note, gain in ((50, 0.7), (57, 0.65), (62, 0.7), (66, 0.6), (69, 0.6), (74, 0.7)):
        m.add(horns, 0.0, gain * ui.brass(note, 2.2, swell=0.04, release=1.4))
    return loop_mix(0.55 * pads + 0.4 * lows + 0.3 * bells + 0.3 * drums + 0.22 * horns, loop, 3.4, 4200.0)


def write(name, mix):
    os.makedirs(OUT, exist_ok=True)
    pcm = np.clip(mix.T * 32767.0, -32768, 32767).astype(np.int16)
    with tempfile.TemporaryDirectory() as folder:
        path = os.path.join(folder, "loop.wav")
        with wave.open(path, "wb") as f:
            f.setnchannels(2)
            f.setsampwidth(2)
            f.setframerate(SR)
            f.writeframes(pcm.tobytes())
        # ffmpeg's own Vorbis encoder, so no extra library is needed.
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", path, "-c:a", "vorbis", "-strict", "-2", "-q:a", "7",
                        os.path.join(OUT, name)], check=True)
    print(f"wrote {name}: {mix.shape[1] / SR:.1f} s")


if __name__ == "__main__":
    write("ending_lab.ogg", lab())
    write("ending_dawn.ogg", dawn())
