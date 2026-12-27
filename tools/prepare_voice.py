"""Записи реплик для игры: одинаковая громкость и сжатие.

Запуск: python tools/prepare_voice.py <папка с записями> — для каждой реплики из data/voice.json берёт в папке файл
<id>.mp3, .wav или .ogg и пишет game/audio/voice/<id>.ogg (Vorbis, моно, 48 кГц). Громкость всех реплик — LOUDNESS,
тишина в начале и в конце не длиннее SILENCE секунд. Нужен ffmpeg с libvorbis.
"""
import json
import os
import re
import subprocess
import sys

ROOT = os.path.join(os.path.dirname(__file__), "..")
OUT = os.path.join(ROOT, "game", "audio", "voice")
LOUDNESS = -17
SILENCE = 0.15
TRIM = f"silenceremove=start_periods=1:start_threshold=-50dB:start_silence={SILENCE}"


def loudness(path):
    log = subprocess.run(["ffmpeg", "-hide_banner", "-nostdin", "-i", path, "-af", "ebur128", "-f", "null", "-"],
                         capture_output=True, text=True, check=True).stderr
    return float(re.findall(r"I:\s+(-?[\d.]+) LUFS", log)[-1])


def find(folder, line_id):
    for extension in (".wav", ".mp3", ".ogg"):
        path = os.path.join(folder, line_id + extension)
        if os.path.exists(path):
            return path
    return None


def main(folder):
    with open(os.path.join(ROOT, "data", "voice.json"), encoding="utf-8") as f:
        lines = json.load(f)["lines"]
    os.makedirs(OUT, exist_ok=True)
    missing = []
    for line in lines:
        source = find(folder, line["id"])
        if source is None:
            missing.append(line["id"])
            continue
        target = os.path.join(OUT, line["id"] + ".ogg")
        gain = LOUDNESS - loudness(source)
        chain = f"{TRIM},areverse,{TRIM},areverse,volume={gain:.2f}dB,alimiter=limit=0.84:level=0"
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-nostdin", "-i", source, "-map_metadata", "-1", "-af", chain,
                        "-ar", "48000", "-ac", "1", "-c:a", "libvorbis", "-q:a", "5", target], check=True)
        print(line["id"], f"{loudness(target):.1f} LUFS", os.path.getsize(target) // 1024, "КБ")
    if missing:
        sys.exit("нет записей: " + ", ".join(missing))


if __name__ == "__main__":
    main(sys.argv[1])
