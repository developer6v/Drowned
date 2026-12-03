"""
Música de fundo de teste do Drowned (SCRUM-206).

Gera Assets/Audio/Resources/Final/music_loop.ogg por síntese, sem arquivo de terceiros: 64 s em loop, calma,
em Lá menor. Três camadas:

1. Pad: um acorde a cada 8 s (Am9, Fmaj7, Cmaj7, G6), com ataque e soltura lentos, um por cima do outro.
2. Baixo: a fundamental de cada acorde, uma oitava abaixo.
3. Melodia: notas de "sino" espaçadas, com eco alternando os lados.

Tudo é escrito num buffer circular (o que passa do fim volta para o começo), então o loop não tem emenda.

Uso (precisa de numpy e de ffmpeg no PATH):

    python -I tools/audio/make_music.py
"""
import argparse
import os
import subprocess

import numpy as np

RATE = 44100
BEAT = 1.0            # segundos por tempo (60 bpm)
CHORD_BEATS = 8       # cada acorde dura 8 tempos
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Audio", "Resources", "Final", "music_loop.ogg")

# (baixo, notas do pad) em números MIDI
CHORDS = [
    (45, [57, 60, 64, 67, 71]),   # Am9
    (41, [53, 57, 60, 64]),       # Fmaj7
    (48, [55, 60, 64, 71]),       # Cmaj7
    (43, [55, 59, 62, 64]),       # G6
]
PASSES = 2                        # a progressão toca duas vezes; a melodia muda na segunda

# (tempo em que começa, nota MIDI). Pentatônica de Lá menor, com um Si de passagem sobre o Sol.
MELODY = [
    # primeira passagem
    (0, 76), (1.5, 79), (3, 81), (6, 79), (7, 76),
    (8, 72), (10, 76), (11.5, 81), (14, 79),
    (16, 76), (17.5, 74), (19, 79), (22, 76),
    (24, 74), (26, 71), (27.5, 74), (30, 76),
    # segunda passagem
    (32, 81), (33.5, 79), (35, 76), (38, 72), (39, 74),
    (40, 76), (42, 72), (43.5, 69), (46, 72),
    (48, 79), (49.5, 76), (51, 74), (54, 72), (55, 74),
    (56, 76), (58, 74), (59.5, 71), (62, 69),
]


def hz(midi):
    return 440.0 * 2.0 ** ((midi - 69) / 12.0)


def add_circular(buf, start, samples):
    """Soma samples em buf a partir de start; o que passa do fim volta para o começo."""
    n = len(buf)
    idx = (start + np.arange(len(samples))) % n
    np.add.at(buf, idx, samples)


def pad_note(freq, seconds, attack=2.5, release=4.0):
    t = np.arange(int((seconds + release) * RATE)) / RATE
    env = np.minimum(1.0, t / attack) * np.minimum(1.0, np.maximum(0.0, (seconds + release - t) / release))
    # três senoides levemente desafinadas (coro) e um pouco da oitava
    tone = (np.sin(2 * np.pi * freq * t) + np.sin(2 * np.pi * freq * 1.004 * t + 1.0) + np.sin(2 * np.pi * freq * 0.996 * t + 2.0)) / 3.0
    tone += 0.15 * np.sin(2 * np.pi * freq * 2.0 * t)
    return tone * env


def bass_note(freq, seconds, attack=1.0, release=2.0):
    t = np.arange(int((seconds + release) * RATE)) / RATE
    env = np.minimum(1.0, t / attack) * np.minimum(1.0, np.maximum(0.0, (seconds + release - t) / release))
    return (np.sin(2 * np.pi * freq * t) + 0.2 * np.sin(2 * np.pi * freq * 2.0 * t)) * env


def bell_note(freq, seconds=5.0):
    t = np.arange(int(seconds * RATE)) / RATE
    attack = np.minimum(1.0, t / 0.01)
    body = np.sin(2 * np.pi * freq * t) * np.exp(-t * 1.1)
    shimmer = 0.35 * np.sin(2 * np.pi * freq * 2.0 * t) * np.exp(-t * 2.2) + 0.12 * np.sin(2 * np.pi * freq * 3.01 * t) * np.exp(-t * 3.5)
    return (body + shimmer) * attack


def compose():
    total_beats = CHORD_BEATS * len(CHORDS) * PASSES
    n = int(total_beats * BEAT * RATE)
    left = np.zeros(n)
    right = np.zeros(n)

    # pad e baixo
    for i in range(len(CHORDS) * PASSES):
        bass, notes = CHORDS[i % len(CHORDS)]
        start = int(i * CHORD_BEATS * BEAT * RATE)
        seconds = CHORD_BEATS * BEAT
        for k, midi in enumerate(notes):
            note = pad_note(hz(midi), seconds) * 0.11
            pan = 0.35 + 0.3 * (k / max(1, len(notes) - 1))   # espalha as notas do acorde entre os lados
            add_circular(left, start, note * (1.0 - pan))
            add_circular(right, start, note * pan)
        b = bass_note(hz(bass), seconds) * 0.16
        add_circular(left, start, b * 0.5)
        add_circular(right, start, b * 0.5)

    # melodia (seca) num buffer à parte, para o eco valer só para ela
    dry = np.zeros(n)
    for beat, midi in MELODY:
        add_circular(dry, int(beat * BEAT * RATE), bell_note(hz(midi)) * 0.16)

    # eco alternando os lados; np.roll é circular, então o eco do fim cai no começo do loop
    delay = int(0.75 * BEAT * RATE)
    left += dry * 0.6
    right += dry * 0.6
    gain = 0.45
    for tap in range(1, 6):
        echoed = np.roll(dry, delay * tap) * gain
        if tap % 2 == 1:
            right += echoed
            left += echoed * 0.25
        else:
            left += echoed
            right += echoed * 0.25
        gain *= 0.55

    stereo = np.stack([left, right], axis=1)
    stereo /= np.abs(stereo).max() + 1e-9
    return (stereo * 0.7).astype(np.float32)   # pico em -3 dB


def encode_ogg(stereo, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    proc = subprocess.run(
        ["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(RATE), "-ac", "2", "-i", "-", "-c:a", "libvorbis", "-q:a", "5", path],
        input=stereo.tobytes(), capture_output=True)
    if proc.returncode != 0:
        raise RuntimeError(proc.stderr.decode(errors="replace"))


def main():
    ap = argparse.ArgumentParser(description="Gera a música de fundo de teste (music_loop.ogg).")
    ap.add_argument("--out", default=OUT)
    args = ap.parse_args()
    stereo = compose()
    encode_ogg(stereo, args.out)
    seam = float(np.abs(stereo[0] - stereo[-1]).max())
    print(f"{args.out}: {len(stereo) / RATE:.1f} s, pico {np.abs(stereo).max():.2f}, salto na emenda {seam:.4f}")


if __name__ == "__main__":
    main()
