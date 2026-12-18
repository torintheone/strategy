"""Встроенные голоса Piper для озвучки (этап 10.3): скачать и разложить в папку voices рядом с data.

Запуск: python tools/fetch_voices.py [папка с уже скачанными архивами] — для каждого голоса из data/voice.json
(раздел builtin) берёт архив sherpa-onnx (url), кладёт модель, tokens.txt и MODEL_CARD в voices/<id>/, а словари
произношения espeak-ng-data — один раз в voices/espeak-ng-data. Уже разложенный голос пропускается. Папка voices
в репозиторий не входит (.gitignore): её кладёт CI в архив игры. Без неё игра читает голосом системы.
"""
import json
import os
import shutil
import sys
import tarfile
import tempfile
import urllib.request

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
OUT = os.path.join(ROOT, "voices")


def archive(voice, folder):
    name = voice["url"].rsplit("/", 1)[1]
    if folder and os.path.exists(os.path.join(folder, name)):
        return os.path.join(folder, name), False
    path = os.path.join(tempfile.gettempdir(), name)
    print(f"скачиваю {voice['url']}")
    urllib.request.urlretrieve(voice["url"], path)
    return path, True


def unpack(voice, path):
    target = os.path.join(OUT, voice["id"])
    os.makedirs(target, exist_ok=True)
    wanted = {voice["model"] + ".onnx", "tokens.txt", "MODEL_CARD"}
    with tarfile.open(path, "r:bz2") as tar:
        for member in tar.getmembers():
            parts = member.name.split("/")
            if not member.isfile() or ".." in parts:
                continue
            if parts[-1] in wanted and len(parts) == 2:
                with tar.extractfile(member) as src, open(os.path.join(target, parts[-1]), "wb") as dst:
                    shutil.copyfileobj(src, dst)
            elif len(parts) > 2 and parts[1] == "espeak-ng-data":
                dest = os.path.join(OUT, *parts[1:])
                if not os.path.exists(dest):
                    os.makedirs(os.path.dirname(dest), exist_ok=True)
                    with tar.extractfile(member) as src, open(dest, "wb") as dst:
                        shutil.copyfileobj(src, dst)
    missing = [f for f in wanted if not os.path.exists(os.path.join(target, f))]
    if missing:
        sys.exit(f"в архиве {path} нет {', '.join(missing)}")


def main():
    folder = sys.argv[1] if len(sys.argv) > 1 else None
    with open(os.path.join(ROOT, "data", "voice.json"), encoding="utf-8") as f:
        voices = json.load(f).get("builtin", [])
    for voice in voices:
        model = os.path.join(OUT, voice["id"], voice["model"] + ".onnx")
        if os.path.exists(model) and os.path.isdir(os.path.join(OUT, "espeak-ng-data")):
            print(f"{voice['id']}: уже есть")
            continue
        path, temporary = archive(voice, folder)
        unpack(voice, path)
        if temporary:
            os.remove(path)
        print(f"{voice['id']}: готово ({voice['license']})")


if __name__ == "__main__":
    main()
