"""Обработка иллюстраций событий из art/incoming (PORTRAITS.md). Портреты — tools/portraits_*.py.

Запуск: python tools/process_art.py [--check] [--force]
  --check  только отчёт: что найдено, чего не хватает, какие файлы лишние; ничего не пишет;
  --force  обработать заново даже то, что уже обработано.

Что делает с каждой картинкой, имя которой есть в PORTRAITS.md (регистр и расширение не важны): обрезка до 16:9, 1280×720;
выравнивание цвета: баланс белого (серый мир, частично), растяжка уровней, яркость и насыщенность к общим значениям и общий
лёгкий «тон» игры; сохранение в WebP: game/assets/events/<событие>.webp. Пишет art/manifest.json: обработанное и недостающее.
Нужны Pillow и numpy (tools/requirements.txt).
"""
import argparse
import json
import pathlib
import re
import sys

import numpy as np
from PIL import Image, ImageOps

ROOT = pathlib.Path(__file__).resolve().parent.parent
INCOMING = ROOT / "art" / "incoming"
EVENTS_OUT = ROOT / "game" / "assets" / "events"
MANIFEST = ROOT / "art" / "manifest.json"
EXTENSIONS = {".png", ".jpg", ".jpeg", ".webp"}

EVENT_SIZE = (1280, 720)
# Общие значения, к которым тянется каждая картинка (доля пути — STRENGTH, чтобы не «убить» удачные картинки).
TARGET = {"luma": 0.42, "chroma": 0.14}
WHITE_BALANCE_STRENGTH = 0.6
LEVELS_STRENGTH = 0.7
EXPOSURE_STRENGTH = 0.7
SATURATION_STRENGTH = 0.75

ROW = re.compile(r"^\|\s*\d+\s*\|\s*`([^`]+)`\s*\|(.*)\|\s*$")


def read_list():
    """Иллюстрации из PORTRAITS.md: имя файла без расширения → событие."""
    events, section = {}, None
    for line in (ROOT / "PORTRAITS.md").read_text(encoding="utf-8").splitlines():
        if line.startswith("## "):
            section = line[3:].strip()
        elif section == "Иллюстрации событий" and (m := ROW.match(line)):
            events[pathlib.Path(m.group(1)).stem.lower()] = m.group(2).split("|")[0].strip().strip("`")
    return events


def crop(img, aspect, top_bias):
    """Обрезка до соотношения aspect (ширина/высота); top_bias — какую долю лишней высоты срезать сверху."""
    w, h = img.size
    if w / h > aspect:
        nw = round(h * aspect)
        left = (w - nw) // 2
        return img.crop((left, 0, left + nw, h))
    nh = round(w / aspect)
    top = round((h - nh) * top_bias)
    return img.crop((0, top, w, top + nh))


def luma(a):
    return 0.2126 * a[..., 0] + 0.7152 * a[..., 1] + 0.0722 * a[..., 2]


def normalize(img):
    """Выравнивание цвета к общим значениям серии. Возвращает картинку и статистику до/после."""
    a = np.asarray(img.convert("RGB"), dtype=np.float32) / 255.0
    before = {"luma": float(luma(a).mean()), "chroma": float(chroma(a).mean())}
    # 1. Баланс белого: серый мир, частично и с ограничением, чтобы не выбелить тёплый портрет.
    means = a.reshape(-1, 3).mean(axis=0)
    gray = means.mean()
    gains = np.clip(gray / np.maximum(means, 1e-4), 0.85, 1.15)
    a = a * (1 + (gains - 1) * WHITE_BALANCE_STRENGTH)
    # 2. Уровни: 1-й и 99-й перцентили яркости — к 0,03 и 0,97.
    y = luma(a)
    lo, hi = np.percentile(y, 1), np.percentile(y, 99)
    if hi - lo > 0.05:
        stretched = (a - lo) / (hi - lo) * 0.94 + 0.03
        a = a + (stretched - a) * LEVELS_STRENGTH
    a = np.clip(a, 0, 1)
    # 3. Яркость: гамма к общей средней яркости.
    target = TARGET
    mean = max(float(luma(a).mean()), 1e-3)
    gamma = np.clip(np.log(target["luma"]) / np.log(mean), 0.7, 1.4)
    gamma = 1 + (gamma - 1) * EXPOSURE_STRENGTH
    a = np.power(np.clip(a, 1e-6, 1), gamma)
    # 4. Насыщенность (средняя «хрома» — разница между самым ярким и самым тёмным каналом) к общей.
    a = np.clip(a, 0, 1)
    current = max(float(chroma(a).mean()), 1e-3)
    factor = np.clip(target["chroma"] / current, 0.6, 1.4)
    factor = 1 + (factor - 1) * SATURATION_STRENGTH
    y = luma(a)[..., None]
    a = y + (a - y) * factor
    # 5. Общий тон серии: чуть теплее в светах, чуть холоднее в тенях.
    y = luma(a)[..., None]
    a = a + (y - 0.5) * np.array([0.020, 0.004, -0.018], dtype=np.float32)
    a = np.clip(a, 0, 1)
    after = {"luma": float(luma(a).mean()), "chroma": float(chroma(a).mean())}
    return Image.fromarray((a * 255 + 0.5).astype(np.uint8), "RGB"), {"before": before, "after": after}


def chroma(a):
    return a.max(axis=-1) - a.min(axis=-1)


def process(path, out):
    img = ImageOps.exif_transpose(Image.open(path)).convert("RGB")
    img = crop(img, EVENT_SIZE[0] / EVENT_SIZE[1], top_bias=0.5)
    source = img.size
    img = img.resize(EVENT_SIZE, Image.LANCZOS)
    img, stats = normalize(img)
    out.parent.mkdir(parents=True, exist_ok=True)
    img.save(out, "WEBP", quality=86, method=6)
    stats["source"] = list(source)
    return stats


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--force", action="store_true")
    args = parser.parse_args()
    events = read_list()
    files = {f.stem.lower(): f for f in sorted(INCOMING.glob("*")) if f.suffix.lower() in EXTENSIONS}
    unknown = sorted(f.name for stem, f in files.items() if stem not in events)
    before = {e["id"]: e for e in json.loads(MANIFEST.read_text(encoding="utf-8"))["events"]} if MANIFEST.exists() else {}
    done = []
    for stem, event in events.items():
        if stem not in files:
            continue
        out = EVENTS_OUT / f"{event}.webp"
        entry = {"id": stem, "event": event, "file": f"res://assets/events/{event}.webp", "source": files[stem].name}
        if not args.check and (args.force or stem not in before or not out.exists()):
            entry["color"] = process(files[stem], out)
        elif "color" in before.get(stem, {}):
            entry["color"] = before[stem]["color"]
        done.append(entry)
    missing = sorted(event for stem, event in events.items() if stem not in files)
    print(f"Иллюстраций: {len(done)} из {len(events)}.")
    if unknown:
        print("Имена не из списка (переименуйте как в PORTRAITS.md): " + ", ".join(unknown))
    if missing:
        print(f"Не хватает ({len(missing)}): " + ", ".join(missing))
    if not args.check:
        MANIFEST.write_text(json.dumps({
            "_comment": "Пишет tools/process_art.py: обработанные иллюстрации событий; missing_events — каких не хватает, unknown — файлы с именами не из списка.",
            "events": sorted(done, key=lambda e: e["event"]),
            "missing_events": missing,
            "unknown": unknown,
        }, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
        print(f"Записано: {MANIFEST.relative_to(ROOT)}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
