# Источники данных, шрифты и лицензии

Всё, что не написано для проекта с нуля, перечислено здесь. Этот же список показывается на экране «Титры» в главном меню (`data/menu.json` → `credits`): добавляя сюда что-то новое, добавьте и туда.

## Данные

| Что | Источник | Лицензия | Где используется |
| --- | --- | --- | --- |
| Границы стран и регионов 1:10m, населённые пункты | [Natural Earth](https://www.naturalearthdata.com/), версия 5.1.2, [репозиторий проекта](https://github.com/nvkelso/natural-earth-vector) | Общественное достояние | `data/map/world.json`, `data/regions.json` |
| Население, ВВП, рост, инфляция, безработица, налоги, торговля, структура экономики, демография, неравенство, военные расходы, доступ к электричеству, ВНД для групп дохода | Всемирный банк, [World Development Indicators](https://datacatalog.worldbank.org/search/dataset/0037712), API Всемирного банка | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | `data/countries.json` |
| Госдолг, сальдо, доходы и расходы бюджета, текущий счёт; показатели Тайваня | МВФ, [World Economic Outlook](https://www.imf.org/en/Publications/WEO), DataMapper API | [Условия МВФ](https://www.imf.org/external/terms.htm): свободное использование с указанием источника | `data/countries.json` |
| Население регионов, города от 15 тыс. жителей, русские названия | [GeoNames](https://www.geonames.org/) | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | `data/regions.json`, `data/map/cities.json` |
| Коды стран, членство в ООН, русские названия, регионы | [mledoze/countries](https://github.com/mledoze/countries) | [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/) | `data/countries.json` |
| Тип политической системы | Ручная классификация, черновик составлен Claude Code | — | `data/politics.json` |
| Упрощение границ | [mapshaper](https://github.com/mbloch/mapshaper) (инструмент сборки, в игру не входит) | MPL 2.0 | `tools/` |

Если в источниках нет значения для страны, игра подставляет медиану по похожим странам. Каждое такое место помечено в `data/countries.json` (`"source": "fill"`), а в игре — значком «≈».

## Шрифты

| Шрифт | Автор | Лицензия | Файл |
| --- | --- | --- | --- |
| IBM Plex Sans | IBM, через [Google Fonts](https://github.com/google/fonts/tree/main/ofl/ibmplexsans) | SIL Open Font License 1.1 | `game/assets/fonts/IBMPlexSans-Variable.ttf`, текст лицензии — `OFL-IBMPlexSans.txt` |
| PT Serif | ParaType, через [Google Fonts](https://github.com/google/fonts/tree/main/ofl/ptserif) | SIL Open Font License 1.1 | `game/assets/fonts/PTSerif-*.ttf`, текст лицензии — `OFL-PTSerif.txt` |

## Музыка

Записи классики с Викисклада (большинство — проект [Musopen](https://musopen.org/), который выпускает записи без авторских ограничений). Для игры записи обрезаны до 6 минут с плавным затуханием и сжаты (`tools/prepare_music.py`). Что когда звучит — `data/music.json`.

| Что | Исполнитель и источник | Лицензия | Файл |
| --- | --- | --- | --- |
| Александр Бородин — «В Средней Азии», симфоническая картина | Musopen Symphony Orchestra, [страница записи](https://commons.wikimedia.org/wiki/File:Alexander_Borodin_-_In_The_Steppes_Of_Central_Asia.ogg) | CC0 | `game/audio/music/menu_steppes.ogg` |
| Антонин Дворжак — Симфония № 9 «Из Нового Света», II. Largo | запись Musopen, [страница записи](https://commons.wikimedia.org/wiki/File:Antonin_Dvorak_-_symphony_no._9_in_e_minor_%27from_the_new_world%27,_op._95_-_ii._largo.ogg) | Общественное достояние | `game/audio/music/calm_largo.ogg` |
| Иоганнес Брамс — Симфония № 3, III. Poco allegretto | Musopen Symphony Orchestra, [страница записи](https://commons.wikimedia.org/wiki/File:Brahms,_Symphony_No._3_in_F_Major,_Op._90_-_III._Poco_allegretto.ogg) | CC0 | `game/audio/music/calm_brahms3.ogg` |
| Иоганн Себастьян Бах — Гольдберг-вариации, Ария | запись Musopen, [страница записи](https://commons.wikimedia.org/wiki/File:Bach,_Goldberg_Variations,_Aria_(Musopen_version).ogg) | CC0 | `game/audio/music/calm_goldberg.ogg` |
| Фредерик Шопен — Ноктюрн фа-диез мажор, op. 15 № 2 | запись Musopen, [страница записи](https://commons.wikimedia.org/wiki/File:Chopin_-_Nocturne_Op._15_no._2_in_F_sharp_major.ogg) | CC0 | `game/audio/music/calm_nocturne.ogg` |
| Иоганнес Брамс — Трагическая увертюра, op. 81 | запись Musopen, [страница записи](https://commons.wikimedia.org/wiki/File:Brahms,_Tragic_Overture.ogg) | CC0 | `game/audio/music/crisis_tragic.ogg` |
| Иоганнес Брамс — Симфония № 4, I. Allegro non troppo | Musopen Symphony Orchestra, [страница записи](https://commons.wikimedia.org/wiki/File:Brahms,_Symphony_No._4_in_E_Minor,_Op._98_-_I._Allegro_Non_Troppo.ogg) | CC0 | `game/audio/music/crisis_brahms4.ogg` |
| Антонин Дворжак — Симфония № 9 «Из Нового Света», IV. Allegro con fuoco | запись Musopen, [страница записи](https://commons.wikimedia.org/wiki/File:Antonin_Dvorak_-_symphony_no._9_in_e_minor_%27from_the_new_world%27,_op._95_-_iv._allegro_con_fuoco.ogg) | Общественное достояние | `game/audio/music/war_new_world.ogg` |
| Иоганнес Брамс — Симфония № 4, IV. Allegro energico e passionato | Musopen Symphony Orchestra, [страница записи](https://commons.wikimedia.org/wiki/File:Brahms,_Symphony_No._4_in_E_Minor,_Op._98_-_IV._Allegro_Energico_e_Passionato.ogg) | CC0 | `game/audio/music/war_brahms4.ogg` |
| Антонин Дворжак — Увертюра «Карнавал», op. 92 (переложение для духового оркестра) | запись Musopen, [страница записи](https://commons.wikimedia.org/wiki/File:Antonin_Dvorak_-_carnival_overture,_op._92.ogg) | Общественное достояние | `game/audio/music/election_carnival.ogg` |

## Звуки

Щелчок кнопки, шорох открытия экрана, гул толпы, аплодисменты и печатная машинка синтезированы для игры с нуля скриптом `tools/make_sounds.py` (чужих записей в них нет) — лицензия CC0. Файлы — `game/audio/sfx/`.

## Движок

[Godot Engine](https://godotengine.org/) 4.7 — лицензия MIT.

## Портреты и иллюстрации

299 портретов вымышленных людей (`game/assets/portraits/`) и 53 иллюстрации событий (`game/assets/events/`) созданы с помощью ChatGPT (OpenAI) по промптам из [PORTRAITS.md](PORTRAITS.md) и обработаны скриптом `tools/process_art.py` (обрезка, выравнивание цвета). Оригиналы — `art/incoming/`. Люди на портретах вымышлены; перед публикацией игры проверьте, что условия использования OpenAI разрешают их использование в игре.

## Голоса озвучки

Встроенные голоса (папка `voices` в архиве игры; скачивает `tools/fetch_voices.py`) — модели [Piper](https://github.com/rhasspy/piper) (MIT) в сборке [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx/releases/tag/tts-models):

| Голос | Модель | Записи, на которых обучен голос |
| --- | --- | --- |
| Дмитрий | `ru_RU-dmitri-medium` | [NabuCasa voice-datasets](https://github.com/NabuCasa/voice-datasets) — CC0 1.0 |
| Денис | `ru_RU-denis-medium` | [NabuCasa voice-datasets](https://github.com/NabuCasa/voice-datasets) — CC0 1.0 |
| Ирина | `ru_RU-irina-medium` | [RHVoice](https://github.com/RHVoice/RHVoice) — лицензия записей в карточке модели не указана («Unknown»); голос взят по решению автора игры (D-297). Если правообладатель возразит, голос убирается одной записью в `data/voice.json` — женщин тогда читает голос системы |

Словарь произношения `espeak-ng-data` — из [eSpeak NG](https://github.com/espeak-ng/espeak-ng) (GPL-3.0), поставляется отдельными файлами данных вместе с моделями. Движок речи — [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx) (Apache 2.0) и [ONNX Runtime](https://github.com/microsoft/onnxruntime) (MIT).

Запасной голос — голоса, установленные в системе игрока (синтез речи Windows, macOS или speech-dispatcher в Linux): в игру они не входят.

## Пока не используется

Заранее записанных фраз озвучки пока нет.
