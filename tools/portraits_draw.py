"""Рисует портреты по описаниям tools/portraits_prompts.py моделью FLUX.2-klein-4B (Apache 2.0) на процессоре (D-470).

Запуск: python tools/portraits_draw.py encode prompts.json папка_модели папка_работы
        python tools/portraits_draw.py draw папка_модели папка_работы
Две команды по очереди, не вместе: обе модели сразу не помещаются в 16 ГБ памяти. Готовые картинки пропускаются,
поэтому прерванный прогон можно продолжить. Картинки — <папка_работы>/png/<id>.png, около 15 с на штуку.
Чтобы перерисовать неудачную, удалите её и добавьте {id: число} в <папка_работы>/seeds.json.
Нужны torch, diffusers, transformers, accelerate.
"""
import json
import os
import pathlib
import sys
import time
import zlib

import torch
from diffusers import Flux2KleinPipeline

SIZE = (336, 448)
CHUNK = 84
TOKENS = 160


def order(pid):
    """Сначала первые номера всех групп: прерванный прогон даёт ровный набор."""
    return int(pid.rsplit("_", 1)[1]), pid


def encode(prompts_file, model, work):
    prompts = json.loads(pathlib.Path(prompts_file).read_text(encoding="utf-8"))
    ids = sorted(prompts, key=order)
    os.makedirs(work / "text", exist_ok=True)
    pipe = Flux2KleinPipeline.from_pretrained(model, transformer=None, vae=None, torch_dtype=torch.bfloat16)
    for start in range(0, len(ids), CHUNK):
        out = work / "text" / f"{start:05d}.pt"
        if out.exists():
            continue
        part = {}
        with torch.no_grad():
            for pid in ids[start:start + CHUNK]:
                part[pid] = pipe.encode_prompt(prompt=prompts[pid], max_sequence_length=TOKENS)[0].clone()
        torch.save(part, str(out) + ".tmp")
        os.replace(str(out) + ".tmp", out)
        print("text", out.name, flush=True)


def draw(model, work):
    os.makedirs(work / "png", exist_ok=True)
    seeds_file = work / "seeds.json"
    seeds = json.loads(seeds_file.read_text()) if seeds_file.exists() else {}
    pipe = Flux2KleinPipeline.from_pretrained(model, text_encoder=None, tokenizer=None, torch_dtype=torch.bfloat16)
    pipe.set_progress_bar_config(disable=True)
    for chunk in sorted((work / "text").glob("*.pt")):
        for pid, text in torch.load(chunk).items():
            out = work / "png" / f"{pid}.png"
            if out.exists():
                continue
            started = time.time()
            seed = zlib.crc32(pid.encode()) + seeds.get(pid, 0)
            image = pipe(prompt_embeds=text, width=SIZE[0], height=SIZE[1], num_inference_steps=4, guidance_scale=1.0,
                         generator=torch.Generator().manual_seed(seed)).images[0]
            image.save(str(out) + ".tmp", "PNG")
            os.replace(str(out) + ".tmp", out)
            print(pid, round(time.time() - started, 1), flush=True)


if __name__ == "__main__":
    if sys.argv[1] == "encode":
        encode(sys.argv[2], sys.argv[3], pathlib.Path(sys.argv[4]))
    else:
        draw(sys.argv[2], pathlib.Path(sys.argv[3]))
