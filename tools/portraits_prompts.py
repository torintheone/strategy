"""Описания портретов для генератора картинок (D-470): собирает их из признаков, чтобы люди не повторялись.

Запуск: python tools/portraits_prompts.py prompts.json
Пишет {id: текст}: id — p_<регион>_<роль>_<пол>_<возраст>_<n>, как в data/portraits.json. Одинаковый запуск даёт
одинаковые описания. Рисует картинки tools/portraits_draw.py.
"""
import json
import random
import sys

STYLE = ("Serious editorial ink portrait for a political graphic novel, confident black ink outlines with bold shadow shapes, "
         "rich gouache color, realistic adult proportions, dignified and striking, plain flat {bg} background. "
         "Head and shoulders, large in the frame, ")

# Сколько портретов нужно на регион: (роль, пол, возраст) → число.
COUNTS = {
    ("pol", "m", "young"): 10, ("pol", "m", "mid"): 16, ("pol", "m", "old"): 13,
    ("pol", "f", "young"): 6, ("pol", "f", "mid"): 9, ("pol", "f", "old"): 6,
    ("mil", "m", "mid"): 3, ("mil", "m", "old"): 3, ("mil", "f", "mid"): 1,
    ("tv", "m", "mid"): 1, ("tv", "f", "young"): 1, ("tv", "f", "mid"): 1,
    ("sci", "m", "mid"): 1, ("sci", "f", "mid"): 1,
}
AGES = {"young": (32, 42), "mid": (46, 57), "old": (62, 74)}

BACKGROUNDS = ["mustard yellow", "coral red", "teal", "orange", "violet", "sky blue", "crimson", "olive green", "turquoise",
               "rose pink", "emerald green", "cobalt blue", "terracotta", "warm sand", "plum purple", "steel blue"]

# Регион: народы (чередуются) с внешностью, наряды мужчин и женщин, характерные для региона.
REGIONS = {
    "nw_europe": (["German, fair skin", "French, light olive skin", "Dutch, fair ruddy skin", "Swedish, pale skin", "Irish, freckled skin",
                   "British, fair skin", "Black British, dark brown skin", "French of North African descent, tan skin", "Finnish, pale skin", "British of South Asian descent, brown skin"],
                  ["grey hair", "blond hair", "brown hair", "ginger hair", "dark hair"], [], []),
    "south_europe": (["Italian, olive skin", "Spanish, olive skin", "Greek, tan skin", "Portuguese, olive skin", "Cypriot, tan skin", "Italian, fair skin"],
                     ["black hair", "dark brown hair", "chestnut hair"], [], []),
    "east_europe": (["Russian, fair skin", "Polish, fair skin", "Ukrainian, fair skin", "Serbian, light olive skin", "Romanian, light olive skin",
                     "Bulgarian, olive skin", "Lithuanian, pale skin", "Hungarian, fair skin", "Albanian, light olive skin", "Czech, fair skin"],
                    ["blond hair", "brown hair", "dark hair", "light brown hair", "ash hair"], [], []),
    "caucasus_turkey": (["Turkish, light olive skin", "Georgian, fair olive skin", "Armenian, olive skin", "Azerbaijani, olive skin", "Turkish, tan skin"],
                        ["black hair", "dark brown hair", "chestnut hair"], [], ["elegant silk headscarf and long coat"]),
    "middle_east": (["Egyptian, tan skin", "Saudi, tan skin", "Iraqi, olive skin", "Moroccan, brown skin", "Lebanese, light olive skin", "Iranian, olive skin",
                     "Sudanese, dark brown skin", "Tunisian, tan skin", "Yemeni, brown skin", "Israeli, light olive skin", "Afghan, tan skin"],
                    ["black hair", "dark brown hair"],
                    ["white thobe and red-checkered keffiyeh with black agal", "white thobe and plain white ghutra with black agal", "dark embroidered bisht over a white thobe",
                     "collarless shirt and black jacket", "pakol hat and dark coat"],
                    ["emerald hijab and dark blazer", "deep blue hijab and pearl brooch", "burgundy hijab and black coat", "patterned golden hijab"]),
    "central_asia": (["Kazakh, light tan skin", "Uzbek, tan skin", "Kyrgyz, tan skin", "Tajik, olive skin", "Mongolian, tan weathered skin", "Turkmen, tan skin"],
                     ["black hair", "dark brown hair"],
                     ["embroidered skullcap and dark suit", "blue silk deel robe", "fur-collared coat", "white felt kalpak hat and dark suit"],
                     ["patterned ikat silk jacket", "turquoise silk deel robe", "colorful headscarf and dark blazer"]),
    "south_asia": (["Indian, brown skin", "Pakistani, light brown skin", "Bangladeshi, brown skin", "Sri Lankan, dark brown skin", "Nepali, tan skin",
                    "Tamil, very dark brown skin", "Punjabi, light brown skin", "Bhutanese, tan skin"],
                   ["black hair"],
                   ["Nehru jacket over a white kurta", "black sherwani", "saffron turban and dark bandhgala suit", "deep red turban and grey suit", "Dhaka topi cap and dark jacket", "cream kurta and wool shawl"],
                   ["crimson sari with gold border", "emerald silk sari", "dark blue sari and pearl necklace", "mustard shalwar kameez and dupatta over the hair", "white cotton sari"]),
    "east_asia": (["Chinese, light skin", "Japanese, light skin", "Korean, light skin", "Taiwanese, light skin", "Chinese, tan skin", "Japanese, tan skin", "Singaporean Chinese, light tan skin"],
                  ["black hair"], ["high-collared dark tunic suit"], ["dark silk jacket with a high collar", "minimalist white high-collar coat"]),
    "southeast_asia": (["Indonesian, brown skin", "Vietnamese, light tan skin", "Filipino, brown skin", "Thai, tan skin", "Malaysian Malay, brown skin",
                        "Burmese, tan skin", "Cambodian, brown skin", "Lao, tan skin", "Timorese, dark brown skin"],
                       ["black hair"],
                       ["batik shirt in deep brown and gold", "black songkok cap and dark suit", "embroidered barong shirt", "collarless silk jacket"],
                       ["batik blouse and gold brooch", "rose hijab and dark blazer", "silk ao dai in deep red", "kebaya of green lace"]),
    "africa_west": (["Nigerian, deep dark skin", "Senegalese, very dark skin", "Ghanaian, dark brown skin", "Congolese, dark brown skin", "Malian, very dark skin",
                     "Cameroonian, dark skin", "Angolan, brown skin", "Ivorian, dark brown skin"],
                    ["black hair"],
                    ["royal blue agbada robe and embroidered cap", "white boubou robe", "kente cloth draped over the shoulder", "patterned fila cap and dark suit", "safari suit"],
                    ["tall golden patterned headwrap and bead necklace", "bright ankara print dress", "indigo headwrap and silver earrings", "kente shawl and blazer"]),
    "africa_east": (["Kenyan, dark brown skin", "Ethiopian, brown skin", "Tanzanian, dark skin", "South African Zulu, dark brown skin", "Rwandan, dark skin",
                     "Somali, brown skin", "White South African, tanned fair skin", "Malagasy, brown skin", "South African Coloured, light brown skin", "Zimbabwean, dark brown skin"],
                    ["black hair"],
                    ["collarless dark jacket with beaded trim", "embroidered kofia cap and suit", "red-patterned shawl over a dark suit", "patterned silk shirt"],
                    ["beaded collar necklace and black dress", "white cotton shawl with embroidered border", "orange headwrap and blazer", "patterned kitenge jacket"]),
    "latin_america": (["Mexican, tan skin", "Brazilian, dark brown skin", "Argentine, light olive skin", "Colombian, light brown skin", "Peruvian Andean, copper skin",
                       "Jamaican, dark skin", "Chilean, olive skin", "Bolivian Aymara, copper skin", "Cuban, brown skin", "Brazilian, olive skin", "Haitian, deep dark skin"],
                      ["black hair", "dark brown hair"],
                      ["white guayabera shirt", "cream linen suit", "andean patterned scarf and dark jacket", "bolo tie and dark western jacket"],
                      ["embroidered blouse and silver earrings", "bright red shawl and dark dress", "andean woven shawl"]),
    "north_america_oceania": (["White American, fair skin", "African American, dark brown skin", "Mexican American, tan skin", "White Canadian, fair skin", "White Australian, sun-tanned skin",
                               "Asian American, light skin", "Maori New Zealander, brown skin", "Native American, copper skin", "African American, light brown skin", "Aboriginal Australian, dark skin"],
                              ["blond hair", "brown hair", "dark hair", "auburn hair"],
                              ["bolo tie and western suit", "leather jacket over a shirt"], []),
    "pacific": (["Fijian, dark brown skin", "Samoan, brown skin", "Tongan, brown skin", "Papuan, very dark skin", "Solomon Islander, very dark skin", "Micronesian, tan skin"],
                ["black hair", "black hair", "dark curly hair"],
                ["floral bula shirt", "bula shirt and shell necklace", "white shirt and woven mat sash", "patterned shirt under a dark jacket"],
                ["floral print dress and flower behind the ear", "shell necklace and coral dress", "patterned blouse and dark blazer"]),
}
CURLY = {"africa_west", "africa_east", "pacific"}

FACES = {
    "m": ["long narrow face", "strong square jaw", "broad heavy face", "lean face with sharp cheekbones", "oval face with a cleft chin", "wide face with high cheekbones",
          "angular face", "round full face", "narrow face with a pointed chin", "rugged weathered face"],
    "f": ["long elegant face", "strong square jaw", "round soft face", "sharp high cheekbones", "oval face", "wide face with high cheekbones", "angular face", "heart-shaped face with a pointed chin"],
}
NOSES = {
    "m": ["aquiline nose", "straight narrow nose", "broad nose", "broken nose", "long nose", "short nose", "prominent nose"],
    "f": ["aquiline nose", "straight narrow nose", "long nose", "short nose", "prominent nose"],
}
MOODS = ["calm commanding gaze", "cool self-assured look", "thoughtful gaze to the side", "stern expression", "relaxed quiet confidence", "piercing eyes and relaxed brow",
         "wise kind eyes", "resolute look", "slight knowing half-smile", "one eyebrow raised", "proud lifted chin", "intense look", "faint confident smirk", "charismatic closed-mouth smile"]
# Без этого художник старит всех, особенно женщин.
SKIN = {"young": "youthful smooth face", "mid": "well-groomed, few wrinkles", "old": "dignified elderly face"}
MEN_HAIR = {
    "young": ["slicked-back {h}", "short textured {h} and stubble", "buzz cut and short beard", "side-parted {h}", "shoulder-length {h} tied back", "undercut {h} and trimmed beard",
              "wavy {h} and moustache", "shaved head and full beard", "thick swept {h}", "crew-cut {h}"],
    "mid": ["swept-back {h} with grey temples", "bald head and full beard", "neat side-parted {h}", "salt-and-pepper beard and short hair", "shaved head", "thick moustache and short {h}",
            "receding {h} and goatee", "long {h} combed back", "wavy greying hair", "steel-grey crew cut", "black hair with a single silver streak", "greying stubble and tousled hair"],
    "old": ["bald head and thick white moustache", "swept-back white hair", "full white beard and short hair", "thin grey hair combed back", "bald head with grey sides", "long silver hair",
            "silver crew cut", "wild white hair", "white goatee and grey hair", "thick grey hair and heavy eyebrows"],
}
MEN_CURLY = {
    "young": ["short afro and trimmed beard", "short dreadlocks", "high fade haircut", "shaved head and full beard", "close-cropped hair and moustache", "shaved head", "short twists and stubble"],
    "mid": ["shaved head and grey beard", "close-cropped greying hair", "bald head and thick moustache", "short afro with grey temples", "shaved head", "long dreadlocks tied back", "cropped hair and goatee"],
    "old": ["bald head and white beard", "short white afro", "cropped white hair and moustache", "grey dreadlocks tied back", "bald head with white sides", "white goatee and cropped hair"],
}
WOMEN_HAIR = {
    "young": ["sharp {h} bob", "long straight {h}", "wavy {h} to the shoulders", "sleek {h} low bun", "short pixie cut", "{h} in a long braid", "{h} with a straight fringe"],
    "mid": ["{h} with a silver streak", "voluminous wavy {h}", "sharp {h} bob", "tight {h} chignon", "cropped greying hair", "long {h} over one shoulder", "asymmetric {h} bob"],
    "old": ["short white hair", "silver bob", "voluminous curly silver hair", "white hair in a low bun", "long silver hair", "grey braided crown", "swept-back steel-grey hair"],
}
WOMEN_CURLY = {
    "young": ["big natural afro", "long thin braids", "close-cropped hair", "braids in a high bun", "short curls"],
    "mid": ["cropped natural hair", "braided crown", "long braids with silver rings", "short afro with grey temples", "sleek low bun"],
    "old": ["short white afro", "silver braids", "cropped white hair", "grey braided bun"],
}
MEN_WEAR = ["charcoal suit and crimson tie", "navy double-breasted suit and gold tie", "burgundy suit and black shirt", "black turtleneck and grey coat", "dark green suit and mustard tie",
            "brown tweed jacket and knitted tie", "black suit with an open white collar", "cream suit and dark shirt", "midnight blue suit and silver tie", "long black overcoat with raised collar",
            "grey three-piece suit and purple tie", "camel coat over a dark suit", "rust-colored jacket and black shirt", "pinstripe suit and red pocket square"]
WOMEN_WEAR = ["emerald blazer", "crimson suit and gold earrings", "black turtleneck and silver pendant", "white tailored suit", "mustard jacket and dark blouse", "royal blue dress and pearl necklace",
              "burgundy velvet blazer", "long black coat with raised collar", "purple blazer and large brooch", "charcoal suit and red scarf", "teal suit and gold necklace"]
EXTRA = ["round wire glasses", "thick black-framed glasses", "rectangular steel glasses", "tortoiseshell glasses"]
COOL_MEN = ["aviator sunglasses", "scar across the cheek", "black eyepatch", "dark round sunglasses", "wide-brimmed dark hat", "scar through the eyebrow", "black leather gloves adjusting the collar",
            "leather coat with raised collar"]
COOL_WOMEN = ["dark sunglasses", "wide-brimmed black hat", "scar through the eyebrow", "black leather gloves adjusting the collar", "striking cat-eye glasses", "leather coat with raised collar", "bold red lipstick and dramatic side light"]
UNIFORMS = ["olive army uniform with medals and peaked cap", "dark navy admiral uniform with gold braid and white cap", "sand-colored field uniform and beret", "dark green dress uniform with medals, bareheaded",
            "air force blue uniform with peaked cap", "camouflage uniform and maroon beret", "black dress uniform with silver epaulettes, bareheaded"]


class Deck:
    """Колода: значения не повторяются, пока не выйдут все."""

    def __init__(self, rng, items):
        self.rng, self.items, self.left = rng, list(items), []

    def __call__(self):
        if not self.left:
            self.left = self.rng.sample(self.items, len(self.items))
        return self.left.pop()


def build():
    result = {}
    for region, (peoples, colors, men_local, women_local) in REGIONS.items():
        rng = random.Random("portraits-2 " + region)
        deck = lambda items: Deck(rng, items)
        background, people, color, mood = map(deck, (BACKGROUNDS, peoples, colors, MOODS))
        face, nose = {g: deck(FACES[g]) for g in "mf"}, {g: deck(NOSES[g]) for g in "mf"}
        curly = region in CURLY
        hair = {(g, a): deck((MEN_CURLY if curly else MEN_HAIR)[a] if g == "m" else (WOMEN_CURLY if curly else WOMEN_HAIR)[a]) for g in "mf" for a in AGES}
        wear = {"m": deck(MEN_WEAR), "f": deck(WOMEN_WEAR)}
        local = {"m": deck(men_local or MEN_WEAR), "f": deck(women_local or WOMEN_WEAR)}
        extra, uniform = deck(EXTRA), deck(UNIFORMS)
        cool = {"m": deck(COOL_MEN), "f": deck(COOL_WOMEN)}
        for (role, g, age), count in COUNTS.items():
            for n in range(1, count + 1):
                who = {"pol": "politician", "mil": "military commander", "tv": "television news anchor", "sci": "scientist"}[role]
                parts = [f"a fictional {people().replace(',', f' {who}, ' + ('man' if g == 'm' else 'woman') + f' aged {rng.randint(*AGES[age])},', 1)}",
                         SKIN[age], face[g](), nose[g](), hair[g, age]().format(h=color())]
                # Каждый четвёртый политик — с эффектной деталью, каждый пятый — в очках, каждый третий — в местном наряде.
                is_cool = role in ("pol", "mil") and n % 4 == 2
                if is_cool:
                    parts.append(cool[g]())
                elif n % 5 == 3 or role == "sci" and g == "m":
                    parts.append(extra())
                parts.append(mood())
                if role == "mil":
                    parts.append(uniform())
                elif role == "sci":
                    parts.append("white lab coat over a dark shirt")
                elif role == "pol" and n % 3 == 0 and (men_local if g == "m" else women_local):
                    parts.append(local[g]())
                else:
                    parts.append(wear[g]())
                result[f"p_{region}_{role}_{g}_{age}_{n}"] = STYLE.format(bg=background()) + ", ".join(parts) + ". No text."
    return result


if __name__ == "__main__":
    prompts = build()
    with open(sys.argv[1], "w", encoding="utf-8") as f:
        json.dump(prompts, f, ensure_ascii=False, indent=1)
    print(f"Описаний: {len(prompts)}")
