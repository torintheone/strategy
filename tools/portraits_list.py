"""Собирает PORTRAITS.md: как сделаны портреты и список иллюстраций событий с промптами.

Запуск: python tools/portraits_list.py  (перезаписывает PORTRAITS.md в корне репозитория).
Портреты рисует сама игра разработчика (tools/portraits_prompts.py, portraits_draw.py, portraits_pack.py, D-470);
иллюстрации событий — картинки пользователя из art/incoming (tools/process_art.py).
"""
import json
import pathlib

ROOT = pathlib.Path(__file__).resolve().parent.parent
REGIONS = json.loads((ROOT / "art" / "portrait_regions.json").read_text(encoding="utf-8"))["regions"]

EVENT_STYLE = ("Semi-realistic digital painting, wide 16:9 editorial illustration, muted desaturated palette with one "
               "warm accent, cinematic lighting, painterly brushwork. Fictional place and people; no recognizable real "
               "people, landmarks, flags, logos or text.")

# ~50 крупных событий: id из data/events.json → сцена.
EVENTS = [
    ("earthquake", "a city street after a strong earthquake: cracked asphalt, collapsed facades, rescuers with flashlights in dust"),
    ("flood", "a flooded town with water up to the windows, people on rooftops, a rescue boat"),
    ("drought", "cracked dry farmland under a white-hot sky, a farmer looking at withered crops"),
    ("wildfires", "a forest fire at dusk, orange smoke over hills, firefighters and a water-bombing plane"),
    ("blackout", "a city skyline at night with whole districts dark, people with phone flashlights on a street"),
    ("new_infection", "a hospital corridor full of patients, doctors in protective suits and masks"),
    ("infection_second_wave", "an empty city square with masked passers-by and a closed cafe, gray rainy day"),
    ("cholera_outbreak", "a crowded poor neighborhood, medical workers handing out clean water, a field clinic tent"),
    ("miners_strike", "miners in helmets with lamps standing at a mine gate with handmade banners"),
    ("general_strike", "a huge crowd of workers marching down a wide boulevard, idle factory chimneys behind"),
    ("doctors_strike", "doctors in white coats standing on hospital steps with blank protest signs"),
    ("teachers_strike", "teachers with books and blank placards in front of a school, empty classroom windows"),
    ("farmers_blockade", "a line of tractors blocking a highway at dawn, farmers standing by a bonfire"),
    ("truckers_blockade", "heavy trucks parked across a motorway, drivers talking, a long traffic jam"),
    ("student_protests", "students with blank banners on university steps, police line in the distance"),
    ("opposition_rally", "a large evening rally on a city square, a speaker on a small stage, a sea of raised hands"),
    ("green_protests", "young people with face masks and blank green placards under a smoggy sky"),
    ("police_video", "a smartphone screen showing a blurred street scene, people watching it in shock"),
    ("oil_price_crash", "an empty oil terminal with idle tankers, a falling red chart on a trader's screen"),
    ("oil_windfall", "oil pump jacks at sunset and a busy port with tankers loading"),
    ("bank_failure", "a long queue of worried people outside a closed bank with shuttered doors"),
    ("housing_crash", "a half-finished apartment block with idle cranes and 'for sale' boards without text"),
    ("capital_flight", "a dim trading floor, screens with falling charts, a briefcase being carried out"),
    ("currency_crisis", "people crowding at a currency exchange window, a board with changing numbers, no readable text"),
    ("default_threshold", "a finance ministry meeting room at night, officials over thick folders and graphs"),
    ("food_price_spike", "a market stall with sparse produce and worried shoppers counting coins"),
    ("record_harvest", "golden wheat fields at harvest, combines working, full grain silos"),
    ("robotization", "a bright modern factory floor with robotic arms and a few workers watching"),
    ("ai_boom", "an open-plan office with glowing screens of abstract neural network visuals"),
    ("tech_breakthrough", "scientists celebrating in a laboratory around a glowing experimental device"),
    ("space_program", "a rocket on a launch pad at dawn with service towers and a distant crowd"),
    ("ev_transition", "a charging station with electric cars on a city street, a gas station closed behind"),
    ("cyberattack", "a dark server room with red warning lights and an engineer at a terminal"),
    ("data_leak", "rows of personal data cards scattering like papers in the wind in front of a server rack"),
    ("refugees", "a column of refugees with bags walking along a dusty road toward a border checkpoint"),
    ("border_incident", "a mountain border post with soldiers behind barriers, smoke in the distance"),
    ("alliance_offer", "two delegations shaking hands across a long table with neutral flags without symbols"),
    ("minister_scandal", "a crowd of reporters with microphones surrounding an official leaving a building"),
    ("offshore_leak", "stacks of leaked documents on a journalist's desk under a lamp, a laptop glowing"),
    ("coup_rumors", "armored vehicles parked near a government building at night, uneasy soldiers"),
    ("media_closure", "an empty television studio with the lights turned off and a sealed door"),
    ("term_limit_end", "an empty presidential desk in a grand office with an open constitution book"),
    ("nuclear_accident", "a nuclear power plant with a damaged reactor building and a plume of steam, evacuation buses"),
    ("dam_failure", "a broken dam with water rushing into a valley, a flooded village below"),
    ("oil_spill", "a black oil slick on a beach, volunteers in protective suits cleaning, oiled birds"),
    ("mine_disaster", "rescuers at a mine shaft entrance at night, families waiting behind a barrier"),
    ("chemical_plant_accident", "a chemical plant with a toxic yellow cloud, people being evacuated"),
    ("bridge_collapse", "a collapsed highway bridge over a river, emergency crews on the banks"),
    ("tsunami", "a giant wave approaching a coastal town, people running to higher ground"),
    ("locust_swarm", "a dark swarm of locusts over green fields, a farmer shielding his face"),
    ("heatwave", "a city under scorching sun, people sheltering in the shade, a thermometer-like heat haze"),
    ("winter_cold_snap", "a frozen city at night, frost on windows, people around a warming tent"),
    ("smog_crisis", "a city skyline barely visible through thick brown smog, pedestrians in masks"),
]


def write():
    regions_table = "\n".join(
        f"| `{r['id']}` | {r['name']} | {len(r['countries'])} | {' '.join(r['countries'])} |" for r in REGIONS)
    event_table = "\n".join(
        f"| {i} | `e_{eid}.jpg` | `{eid}` | {EVENT_STYLE} Scene: {scene}. |" for i, (eid, scene) in enumerate(EVENTS, 1))
    text = f"""# Портреты и иллюстрации событий

Файл собирает `tools/portraits_list.py` — руками его не править.

## Портреты

Стиль — газетный рисунок: чёрный контур, яркий ровный фон, серьёзные лица обычных пропорций, у части политиков эффектная деталь (шрам, тёмные очки, повязка на глазу, поднятый воротник). Все люди вымышлены.

Пользователю ничего генерировать не нужно, портреты рисует Claude прямо в облачной сессии:

1. `python tools/portraits_prompts.py prompts.json` собирает описания людей из признаков: народ, лицо, причёска, одежда, взгляд, фон. Сколько портретов нужно на регион — `COUNTS`.
2. `python tools/portraits_draw.py encode …`, затем `draw …` рисует их моделью FLUX.2-klein-4B (лицензия Apache 2.0) на процессоре, около 15 секунд на портрет. Неудачные удаляются и рисуются с другим зерном.
3. `python tools/portraits_pack.py папка_с_png` сохраняет картинки в `game/assets/portraits/` (WebP, 336×448) и пишет `data/portraits.json`.

Персонаж получает портрет по стране: у каждой страны — регион внешности (`art/portrait_regions.json`), а в регионе — портрет нужного пола, возраста и роли.

| Регион | Название | Стран | Страны |
| --- | --- | --- | --- |
{regions_table}

Роли: **политик** (`pol`) — главы государств, министры, губернаторы; **военный** (`mil`) — командующие и силовики военного режима; **ведущий** (`tv`) — ведущий телевыпуска; **учёный** (`sci`). Возраст: 30–44, 45–59, 60–75 лет.

## Иллюстрации событий

Горизонтальные картинки 16:9 к самым заметным событиям: полоса над текстом в окне события. Их сгенерировал пользователь; новые кладутся в `art/incoming` с именем из колонки «Файл», затем `python tools/process_art.py`.

| № | Файл | Событие | Промпт |
| --- | --- | --- | --- |
{event_table}
"""
    (ROOT / "PORTRAITS.md").write_text(text, encoding="utf-8")
    print(f"PORTRAITS.md: иллюстраций {len(EVENTS)}")


if __name__ == "__main__":
    write()
