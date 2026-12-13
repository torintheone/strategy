"""Звуки игры: синтезируются с нуля (никаких чужих записей), поэтому лицензия — CC0.

Запуск: python tools/make_sounds.py — пишет game/audio/sfx/<id>.ogg (нужны numpy и ffmpeg с libvorbis).
Генератор с постоянным зерном: повторный запуск даёт те же звуки. Что где звучит — data/music.json → sounds.
"""
import math
import os
import subprocess
import sys
import tempfile
import wave

import numpy as np

RATE = 44100
OUT = os.path.join(os.path.dirname(__file__), "..", "game", "audio", "sfx")
rng = np.random.default_rng(2026)


def biquad(x, kind, freq, q=0.7):
    """Двухполюсный фильтр (формулы RBJ): lowpass, highpass, bandpass."""
    w = 2 * math.pi * freq / RATE
    alpha = math.sin(w) / (2 * q)
    cos = math.cos(w)
    if kind == "lowpass":
        b = [(1 - cos) / 2, 1 - cos, (1 - cos) / 2]
    elif kind == "highpass":
        b = [(1 + cos) / 2, -(1 + cos), (1 + cos) / 2]
    else:
        b = [alpha, 0, -alpha]
    a = [1 + alpha, -2 * cos, 1 - alpha]
    b = [v / a[0] for v in b]
    a1, a2 = a[1] / a[0], a[2] / a[0]
    y = np.zeros_like(x)
    x1 = x2 = y1 = y2 = 0.0
    for i, v in enumerate(x):
        out = b[0] * v + b[1] * x1 + b[2] * x2 - a1 * y1 - a2 * y2
        x2, x1, y2, y1 = x1, v, y1, out
        y[i] = out
    return y


def t(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def normalize(x, peak):
    return x / (np.max(np.abs(x)) + 1e-9) * peak


def fade(x, start=0.005, end=0.02):
    n = len(x)
    s, e = int(start * RATE), int(end * RATE)
    if s:
        x[:s] *= np.linspace(0, 1, s)
    if e:
        x[n - e:] *= np.linspace(1, 0, e)
    return x


def click():
    """Мягкий щелчок кнопки: короткий тон 1,9 кГц и щепотка шума, 45 мс."""
    tt = t(0.045)
    tone = np.sin(2 * math.pi * 1900 * tt) * np.exp(-tt * 140)
    noise = biquad(rng.standard_normal(len(tt)), "highpass", 2500) * np.exp(-tt * 300) * 0.3
    return fade(normalize(tone + noise, 0.35), 0.001, 0.01)


def open_screen():
    """Открытие экрана: шорох листа бумаги и низкий мягкий тон, 0,3 с."""
    tt = t(0.3)
    env = np.sin(np.pi * np.clip(tt / 0.3, 0, 1)) ** 2
    rustle = biquad(rng.standard_normal(len(tt)), "bandpass", 1800, 0.8) * env
    tone = np.sin(2 * math.pi * 220 * tt) * np.exp(-tt * 12) * 0.25
    return fade(normalize(rustle + tone, 0.3))


def crowd():
    """Гул толпы, 6 с: много «голосов» — полосы шума речи с медленно плывущей громкостью."""
    dur = 6.0
    n = int(dur * RATE)
    total = np.zeros(n)
    for _ in range(14):
        voice = biquad(rng.standard_normal(n), "bandpass", rng.uniform(280, 900), 2.5)
        # Слоги: громкость меняется 3–6 раз в секунду, поверх — медленные волны.
        knots = rng.uniform(0, 1, int(dur * rng.uniform(3, 6)) + 2) ** 2
        syll = np.interp(np.linspace(0, len(knots) - 1, n), np.arange(len(knots)), knots)
        slow = 0.6 + 0.4 * np.sin(2 * math.pi * rng.uniform(0.1, 0.3) * t(dur) + rng.uniform(0, 6))
        total += voice * syll * slow
    total = biquad(total, "lowpass", 2500)
    return fade(normalize(total, 0.5), 0.6, 1.0)


def clap():
    tt = t(0.03)
    burst = rng.standard_normal(len(tt)) * np.exp(-tt * rng.uniform(150, 260))
    return biquad(burst, "bandpass", rng.uniform(900, 2200), 1.2)


def applause():
    """Аплодисменты, 4,5 с: сотни хлопков, нарастают и стихают."""
    dur = 4.5
    n = int(dur * RATE)
    out = np.zeros(n)
    claps = [clap() for _ in range(40)]
    density = lambda s: 60 + 220 * math.sin(math.pi * min(s / dur, 1)) ** 0.6  # хлопков в секунду
    s = 0.0
    while s < dur - 0.05:
        c = claps[rng.integers(len(claps))] * rng.uniform(0.3, 1.0)
        i = int(s * RATE)
        out[i:i + len(c)] += c[: n - i]
        s += rng.exponential(1 / density(s))
    return fade(normalize(out, 0.5), 0.3, 1.2)


def typewriter():
    """Печатная машинка, 1,6 с: удары клавиш с металлическим призвуком и звонок каретки в конце."""
    dur = 1.6
    n = int(dur * RATE)
    out = np.zeros(n)
    s = 0.02
    while s < 1.15:
        tt = t(0.05)
        strike = rng.standard_normal(len(tt)) * np.exp(-tt * 250)
        body = np.sin(2 * math.pi * rng.uniform(140, 190) * tt) * np.exp(-tt * 60) * 0.6
        metal = np.sin(2 * math.pi * rng.uniform(3200, 4200) * tt) * np.exp(-tt * 120) * 0.25
        key = (biquad(strike, "highpass", 1200) + body + metal) * rng.uniform(0.6, 1.0)
        i = int(s * RATE)
        out[i:i + len(key)] += key[: n - i]
        s += rng.uniform(0.07, 0.16)
    tt = t(0.45)
    bell = (np.sin(2 * math.pi * 2350 * tt) + 0.4 * np.sin(2 * math.pi * 4700 * tt)) * np.exp(-tt * 7) * 0.5
    i = int(1.15 * RATE)
    out[i:i + len(bell)] += bell[: n - i]
    return fade(normalize(out, 0.45), 0.001, 0.05)


SOUNDS = {"click": click, "open": open_screen, "crowd": crowd, "applause": applause, "typewriter": typewriter}


def write(name, samples):
    os.makedirs(OUT, exist_ok=True)
    pcm = (np.clip(samples, -1, 1) * 32767).astype(np.int16)
    with tempfile.TemporaryDirectory() as tmp:
        path = os.path.join(tmp, name + ".wav")
        with wave.open(path, "wb") as w:
            w.setnchannels(1)
            w.setsampwidth(2)
            w.setframerate(RATE)
            w.writeframes(pcm.tobytes())
        target = os.path.join(OUT, name + ".ogg")
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", path, "-c:a", "libvorbis", "-q:a", "4", target], check=True)
    print(name, f"{len(samples) / RATE:.2f} с", os.path.getsize(target), "байт")


if __name__ == "__main__":
    for name in sys.argv[1:] or SOUNDS:
        write(name, SOUNDS[name]())
