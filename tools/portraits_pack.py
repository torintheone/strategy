"""Кладёт нарисованные портреты в игру (D-470).

Запуск: python tools/portraits_pack.py папка_с_png
Имена файлов — p_<регион>_<роль>_<пол>_<возраст>_<n>.png (tools/portraits_prompts.py). Прежние портреты заменяются целиком:
game/assets/portraits/<id>.webp и data/portraits.json (регионы внешности — art/portrait_regions.json). Нужен Pillow.
"""
import json
import pathlib
import re
import sys

from PIL import Image

ROOT = pathlib.Path(__file__).resolve().parent.parent
OUT = ROOT / "game" / "assets" / "portraits"
NAME = re.compile(r"^p_(.+)_(pol|mil|tv|sci)_([mf])_(young|mid|old)_(\d+)$")


def main():
    files = sorted(pathlib.Path(sys.argv[1]).glob("p_*.png"))
    regions = json.loads((ROOT / "art" / "portrait_regions.json").read_text(encoding="utf-8"))["regions"]
    known = {r["id"] for r in regions}
    rows = []
    for f in files:
        m = NAME.match(f.stem)
        if not m or m.group(1) not in known:
            sys.exit(f"Непонятное имя: {f.name}")
        rows.append((f.stem, *m.groups()[:4]))
    keep = {r[0] for r in rows}
    OUT.mkdir(parents=True, exist_ok=True)
    for old in OUT.glob("*.webp*"):
        if old.name.split(".")[0] not in keep:
            old.unlink()
    for f in files:
        Image.open(f).convert("RGB").save(OUT / f"{f.stem}.webp", "WEBP", quality=84, method=6)
    lines = ["{",
             ' "_comment": "Пишет tools/portraits_pack.py — руками не править. Портреты персонажей (MODEL.md, «Портреты»): regions — регион '
             "внешности и его страны (art/portrait_regions.json), portraits — готовые портреты (game/assets/portraits/<id>.webp): регион, "
             'роль (pol — политик, mil — военный, tv — ведущий, sci — учёный), пол (m, f), возраст (young 30–44, mid 45–59, old 60–75).",',
             ' "regions": [']
    lines.append(",\n".join(f'  {{"id": "{r["id"]}", "countries": {json.dumps(r["countries"])}}}' for r in regions))
    lines += [" ],", ' "portraits": [']
    lines.append(",\n".join(f'  {{"id": "{i}", "region": "{r}", "role": "{o}", "gender": "{g}", "age": "{a}"}}' for i, r, o, g, a in rows))
    lines += [" ]", "}"]
    (ROOT / "data" / "portraits.json").write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(f"Портретов: {len(rows)}")


if __name__ == "__main__":
    main()
