"""Записи музыки для игры: обрезка до 6 минут с плавным затуханием и сжатие.

Запуск: python tools/prepare_music.py <папка со скачанными .ogg> — для каждой записи из data/music.json ищет в папке
файл, имя которого совпадает с концом ссылки source (как его отдаёт Викисклад), и пишет game/audio/music/<id>.ogg
(Vorbis, ~64 кбит/с, стерео). Файл можно назвать и просто <id>.ogg. Нужен ffmpeg с libvorbis.
"""
import json
import os
import subprocess
import sys
import urllib.parse

ROOT = os.path.join(os.path.dirname(__file__), "..")
OUT = os.path.join(ROOT, "game", "audio", "music")
MAX_SECONDS = 360
FADE_SECONDS = 8


def duration(path):
    out = subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", path],
                         capture_output=True, text=True, check=True).stdout
    return float(out.strip())


def find(folder, track):
    name = urllib.parse.unquote(track["source"].rsplit("File:", 1)[1])
    wanted = {name.lower(), name.replace("_", " ").lower(), track["id"] + ".ogg"}
    for f in os.listdir(folder):
        if f.lower() in wanted or f.lower().replace("_", " ") in wanted:
            return os.path.join(folder, f)
    return None


def main(folder):
    music = json.load(open(os.path.join(ROOT, "data", "music.json"), encoding="utf-8"))
    os.makedirs(OUT, exist_ok=True)
    for track in music["tracks"]:
        source = find(folder, track)
        if source is None:
            print("нет файла:", track["id"])
            continue
        length = min(duration(source), MAX_SECONDS)
        target = os.path.join(OUT, track["id"] + ".ogg")
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", source, "-t", f"{length:.2f}", "-vn",
                        "-af", f"afade=t=in:d=1,afade=t=out:st={length - FADE_SECONDS:.2f}:d={FADE_SECONDS},loudnorm=I=-20:TP=-2",
                        "-ar", "44100", "-ac", "2", "-c:a", "libvorbis", "-q:a", "1", target], check=True)
        print(track["id"], f"{length:.0f} с", os.path.getsize(target) // 1024, "КБ")


if __name__ == "__main__":
    main(sys.argv[1])
