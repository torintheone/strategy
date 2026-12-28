using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Regions;

namespace Politeconomy.Sim.Text;

/// <summary>
/// Строка меню: название, пояснение (у недоступной — почему нельзя), команда для <c>Main.MapMenuChosen</c>, значок и тон
/// (good, bad, neutral). У строки с вложенными строками команды нет: она открывает следующую страницу меню.
/// </summary>
public sealed record MenuItem(string Text, string Command = "", string Note = "", string Icon = "", bool Enabled = true, string Tone = "neutral",
    IReadOnlyList<MenuItem>? Items = null);

/// <summary>Меню: заголовок, строка под ним с тоном и строки.</summary>
public sealed record MenuView(string Title, string Line, string Tone, IReadOnlyList<MenuItem> Items);

/// <summary>
/// Меню по правой кнопке: что можно сделать со страной и областью под курсором. Для своей страны, для чужой, до начала игры
/// и для места без хозяина (море, нейтральная земля). Недоступное видно серым, с причиной.
/// </summary>
public static class MapMenu
{
    /// <summary>Столько товаров помещается на странице «Сырьё».</summary>
    const int MaxGoods = 8;

    public static MenuView ForCountry(GameData data, WorldSnapshot world, string country, string? region = null)
    {
        var record = data.Countries.Countries.First(c => c.Id == country);
        var area = region == null ? null : data.Regions.Regions.FirstOrDefault(r => r.Id == region);
        var title = area?.Name ?? record.Name;
        var prefix = area == null || area.Name == record.Name ? "" : record.Name + ". ";
        if (world.PlayerCountry == country)
            return new MenuView(title, prefix + "Ваша страна", "good", Own(data, world, country, area));
        if (world.PlayerCountry is not { } me || world.Diplomacy?.Partners.FirstOrDefault(p => p.Id == country) is not { } partner)
            return new MenuView(title, prefix + "Столица " + record.Capital, "neutral",
            [
                new("Карточка страны", "card", "Главное о ней", "statistics"),
                .. AreaRow(world, region),
                .. world.PlayerCountry == null ? [new MenuItem("Играть за эту страну", "play", "", "government", Tone: "good")] : Array.Empty<MenuItem>(),
                About(),
                new("Показать на карте", "fly", "Приблизить страну", "layers"),
            ]);
        var level = data.Interface.Dossier.RelationsLevel(partner.Relations);
        var line = $"{prefix}Отношения {Fmt.Signed(partner.Relations, 0)}, {level.Text}";
        return partner.War?.WarId != null
            ? new MenuView(title, prefix + "Мы воюем с этой страной", "bad", Enemy(data, world, partner, region))
            : new MenuView(title, line, level.Tone, Foreign(data, world, me, partner, region));
    }

    /// <summary>Море или нейтральная земля: движение по карте и что на ней показать.</summary>
    public static MenuView ForMap(GameData data, WorldSnapshot world, string? territory = null, string? note = null) =>
        new(territory ?? "Карта мира", note ?? "", "neutral",
        [
            .. world.PlayerCountry is { } me ? [new MenuItem("К своей стране", "home", data.Countries.Countries.First(c => c.Id == me).Name, "government")] : Array.Empty<MenuItem>(),
            new("Показать весь мир", "world", "Клавиша Home", "diplomacy"),
            new("Что показать на карте", Icon: "layers", Items: data.MapModes.Groups.Select(g => new MenuItem(g.Name,
                Items: data.MapModes.Modes.Where(m => m.Group == g.Id).Select(m => new MenuItem(m.Name, "mode:" + m.Id, m.Hotkey is { } key ? "Клавиша " + key : "")).ToList())).ToList()),
        ]);

    static List<MenuItem> Own(GameData data, WorldSnapshot world, string me, RegionRecord? area)
    {
        var items = new List<MenuItem> { new("Карточка страны", "card", "Одобрение и главные показатели", "statistics") };
        if (area != null && world.ControllerOf(area.Id, area.Country) == me)
        {
            foreach (var x in (world.Regions?.Closures ?? []).Where(x => x.Region == area.Id && x.Decision == null))
                items.Add(new($"Спасти {x.Object}", $"closure:{x.Id}", $"{TroubleText.Plant(x)}: решить до {Fmt.Date(x.Deadline)}", "factory", Tone: "bad"));
            foreach (var p in (world.Countries.GetValueOrDefault(me)?.Politics?.Protests ?? []).Where(p => p.Regions.Contains(area.Id)))
                items.Add(new("Ответить на протест", $"protest:{p.Id}", $"{data.Classes.Classes[p.Class].Name}: {p.StageName}", "protest", Enabled: !p.Answered, Tone: "bad"));
            var sites = world.Countries.GetValueOrDefault(me)?.Infrastructure?.Projects.Count(p => p.Region == area.Id) ?? 0;
            items.Add(new("Построить здесь", "build:" + area.Id, sites > 0 ? $"Уже есть: {Fmt.Plural(sites, "объект", "объекта", "объектов")}" : "Завод, шахта или электростанция", "factory", Tone: "good"));
            if (world.RegionLife.GetValueOrDefault(area.Id) is { } life)
            {
                items.Add(About(life));
                if (world.Regions?.Governors.GetValueOrDefault(area.Id) is { } governor)
                    items.Add(new($"Губернатор {governor.Person.Name}", "region:" + area.Id, GovernorText.Short(data, governor), "government", Tone: governor.Rebel ? "bad" : "neutral"));
                if (world.Regions is { } room)
                    items.Add(new("Помочь региону", Icon: "society", Note: "Поездка, рабочие места, дороги, выплаты", Items: RegionText.Help(data, room, life)));
            }
        }
        foreach (var section in data.Interface.Sections)
            items.Add(new(section.Name, Icon: section.Icon, Note: string.Join(", ", section.Screens.Select((s, i) => i == 0 ? s.Name : s.Name.ToLowerInvariant())),
                Items: section.Screens.Select(s => new MenuItem(s.Name, "open:" + s.Id, $"{Capital(s.Hint)} ({s.Key})")).ToList()));
        items.Add(new("Место в мире", "places", "Сравнить себя с другими странами", "statistics"));
        items.Add(new("Показать на карте", "fly", "Приблизить страну", "layers"));
        return items;
    }

    /// <summary>Как живёт регион под курсором: строка ведёт на его страницу.</summary>
    static MenuItem About(RegionLife r) => new("О регионе", "region:" + r.Id, $"Доход {RegionText.Income(r.Income)}, люди {PeopleText.Mood(r.Mood)}", "layers");

    static IEnumerable<MenuItem> AreaRow(WorldSnapshot world, string? region) =>
        region != null && world.RegionLife.GetValueOrDefault(region) is { } life ? [About(life)] : [];

    static List<MenuItem> Foreign(GameData data, WorldSnapshot world, string me, PartnerSnapshot partner, string? region)
    {
        var id = partner.Id;
        var items = new List<MenuItem>
        {
            new("Карточка страны", "card", "Главное о ней", "statistics"),
            new("Дипломатия", Icon: "diplomacy", Note: "Визит, помощь, высылка дипломатов", Items: Diplomacy(data, partner)),
            new("Договоры", Icon: "laws", Note: partner.Treaties.Count > 0 ? $"Действуют: {partner.Treaties.Count}" : "Пока ни одного", Items: Treaties(data, partner)),
            new("Санкции", Icon: "close", Note: partner.OurSanction is { } ours ? "Наши: " + Sim.Diplomacy.DiplomacyModel.SanctionName(ours)
                : partner.TheirSanction != null ? "Они ввели против нас" : "Не введены", Tone: partner.OurSanction != null || partner.TheirSanction != null ? "bad" : "neutral",
                Items: Sanctions(data, partner)),
        };
        items.AddRange(AreaRow(world, region));
        if (Trade(data, world, id) is { Count: > 0 } trade)
            items.Add(new("Сырьё и детали", Icon: "factory", Note: "Договоры о поставках", Items: trade));
        if (world.Intelligence?.Targets.GetValueOrDefault(id) is { } target)
            items.Add(new("Разведка", Icon: "intelligence", Note: target.Network >= 1 ? $"Сеть {Fmt.Number(target.Network, 0)} из 100" : "Агентов там нет", Items: Intelligence(world.Intelligence, target)));
        items.Add(new("Армия и война", Icon: "war", Note: "Учения, базы, объявление войны", Items: Army(data, world, partner)));
        items.Add(new("Сравнить с нами", "compare", "Графики и рейтинг стран", "statistics"));
        items.Add(About());
        items.Add(new("Показать на карте", "fly", "Приблизить страну", "layers"));
        return items;
    }

    /// <summary>Противник в войне: удар по этой области, переговоры, армия.</summary>
    static List<MenuItem> Enemy(GameData data, WorldSnapshot world, PartnerSnapshot partner, string? region)
    {
        var items = new List<MenuItem>();
        if (region != null && world.WarRoom?.Wars.FirstOrDefault(w => w.Targets.Any(t => t.Id == region)) is { } war)
            items.Add(war.Strike == region
                ? new("Снять главный удар", $"war:unstrike:{war.Id}", "Сейчас он направлен сюда", "war")
                : new("Главный удар сюда", $"war:strike:{war.Id}:{region}", "Армия наступает прежде всего здесь", "war", Tone: "bad"));
        var offered = world.Wars.Active.FirstOrDefault(w => w.Id == partner.War!.WarId)?.Offer == partner.Id;
        items.Add(new(offered ? "Принять перемирие" : "Предложить перемирие", $"do:ceasefire:{partner.War!.WarId}", offered ? "Они предлагают прекратить огонь" : "Согласятся, если устали или слабее", "diplomacy",
            Tone: offered ? "good" : "neutral"));
        items.Add(new("Условия мира", "wars", "Регионы, репарации, нейтралитет", "laws"));
        items.Add(new("Экран войны", "open:war", "Приказы на фронте и мобилизация", "war"));
        items.Add(new("Карточка страны", "card", "Главное о ней", "statistics"));
        if (world.Intelligence?.Targets.GetValueOrDefault(partner.Id) is { } target)
            items.Add(new("Разведка", Icon: "intelligence", Note: $"Сеть {Fmt.Number(target.Network, 0)} из 100", Items: Intelligence(world.Intelligence, target)));
        items.Add(About());
        return items;
    }

    static List<MenuItem> Diplomacy(GameData data, PartnerSnapshot partner)
    {
        var b = data.DiplomacyBalance;
        return
        [
            new("Визит главы", "do:visit", !partner.CanVisit ? "Вы недавно там были"
                : partner.Relations < b.VisitCriticismBelow ? $"Отношения {Fmt.Signed(b.VisitRelations, 0)}, но дома визит раскритикуют" : $"Отношения {Fmt.Signed(b.VisitRelations, 0)}", Enabled: partner.CanVisit),
            new("Помощь деньгами", "do:aid", $"Займём {Fmt.Number(b.AidShare, 2)}% своего ВВП, их долг уменьшится"),
            new("Выслать дипломатов", "do:expel", $"Отношения {Fmt.Signed(-b.ExpelRelations, 0)}", Tone: "bad"),
            new("Все отношения", "diplomacy:relations", "Из чего они сложились"),
            new("Резолюция Совета Наций", "diplomacy:council", "Осудить, помочь или ввести санкции"),
        ];
    }

    static List<MenuItem> Treaties(GameData data, PartnerSnapshot partner) =>
    [
        .. data.Diplomacy.Treaties.OrderByDescending(t => partner.Treaties.Contains(t.Id)).Select(t =>
        {
            if (partner.Treaties.Contains(t.Id))
                return new MenuItem("Расторгнуть: " + LowerFirst(t.Name), "do:cancel:" + t.Id, $"Действует. Отношения {Fmt.Signed(-data.DiplomacyBalance.CancelRelations, 0)}", Tone: "bad");
            var (accepts, reason) = partner.Offers.TryGetValue(t.Id, out var offer) ? offer : (false, "Не согласятся.");
            return new MenuItem(t.Name, "do:propose:" + t.Id, accepts ? "Согласятся" : reason, Enabled: accepts, Tone: accepts ? "good" : "neutral");
        }),
        new("Подробно о договорах", "diplomacy:treaties", "Что даёт каждый"),
    ];

    static List<MenuItem> Sanctions(GameData data, PartnerSnapshot partner)
    {
        var b = data.DiplomacyBalance;
        var items = new List<MenuItem>();
        if (partner.OurSanction != null)
            items.Add(new("Снять санкции", "do:lift", "Торговля восстановится", Tone: "good"));
        if (partner.OurSanction != "partial")
            items.Add(new("Частичные санкции", "do:sanction:partial", $"Торговля между нами {Fmt.Signed(-b.SanctionPartial * 100, 0)}%, отношения {Fmt.Signed(-b.SanctionRelations / 2, 0)}", Tone: "bad"));
        if (partner.OurSanction != "full")
            items.Add(new("Жёсткие санкции", "do:sanction:full", $"Торговля между нами {Fmt.Signed(-b.SanctionFull * 100, 0)}%, отношения {Fmt.Signed(-b.SanctionRelations, 0)}", Tone: "bad"));
        return items;
    }

    /// <summary>Что у них можно купить и что им продать: товары, о которых они готовы говорить; строка ведёт к выбору размера договора.</summary>
    static List<MenuItem> Trade(GameData data, WorldSnapshot world, string country)
    {
        if (world.Supply is not { } supply)
            return [];
        string Name(string good) => data.Chains.Goods.First(g => g.Industry == good).Name;
        var buy = supply.Goods.Where(g => g.Sellers.Any(s => s.Id == country)).OrderByDescending(g => g.Open)
            .Select(g => new MenuItem("Купить: " + LowerFirst(Name(g.Good)), "trade:buy:" + g.Good, $"Ввозим без договора {Fmt.Number(g.Open * 100, 0)}% потребности"));
        var sell = supply.Goods.Where(g => g.Buyers.Any(s => s.Id == country)).OrderByDescending(g => g.Spare)
            .Select(g => new MenuItem("Продать: " + LowerFirst(Name(g.Good)), "trade:sell:" + g.Good, $"Лишнего {Fmt.Number(g.Spare * 100, 0)}% выпуска"));
        return buy.Take(MaxGoods / 2).Concat(sell.Take(MaxGoods / 2)).ToList();
    }

    static List<MenuItem> Intelligence(IntelligenceSnapshot service, IntelTargetSnapshot target)
    {
        var full = service.Priorities >= service.Slots;
        return
        [
            target.Priority
                ? new("Убрать из приоритетов", $"intel:priority:{target.Id}:off", "Сеть начнёт таять")
                : new("Растить сеть агентов", $"intel:priority:{target.Id}:on", full ? $"Все приоритеты заняты: {service.Priorities} из {service.Slots}" : "Страна станет приоритетной", Enabled: !full),
            new("Собрать сведения", "intel:collect:" + target.Id, target.CanCollect ? $"{Fmt.Plural(target.Months, "месяц", "месяца", "месяцев")}, риск раскрытия {Fmt.Number(target.Risk * 100, 0)}%" : target.Reason, Enabled: target.CanCollect),
            new("Тайные операции и досье", "intelligence", target.Covert.Count(o => o.Can) is > 0 and var can ? $"Можно начать: {can}" : "Нужна сеть побольше"),
        ];
    }

    static List<MenuItem> Army(GameData data, WorldSnapshot world, PartnerSnapshot partner)
    {
        var items = new List<MenuItem>();
        var room = world.WarRoom;
        if (room?.Neighbors.FirstOrDefault(n => n.Id == partner.Id) is { } neighbor)
            items.Add(new("Учения у границы", "war:exercise:" + partner.Id, neighbor.Allowed ? $"Давление без войны, отношения {Fmt.Signed(-data.WarSupportBalance.ExerciseRelations, 0)}" : neighbor.Reason, Enabled: neighbor.Allowed));
        if (room?.Bases.FirstOrDefault(b => b.Host == partner.Id) is { } host)
            items.Add(host.Open
                ? new("Закрыть нашу базу", "war:unbase:" + partner.Id, "Союзник останется без её защиты")
                : new("Открыть военную базу", "war:base:" + partner.Id, host.Allowed ? $"{Fmt.Number(data.WarSupportBalance.BaseCost, 2)}% ВВП в год" : host.Reason, Enabled: host.Allowed));
        if (room?.ForeignWars.Any(w => w.Attacker == partner.Id || w.Defender == partner.Id) == true)
            items.Add(new("Помочь в их войне", "abroad", "Оружие, добровольцы, блокада"));
        if (partner.War is { } war)
        {
            items.Add(new("Силы и последствия войны", "diplomacy:war", war.Theirs > 0 ? $"Наши силы к их силам {Fmt.Number(war.Ours / war.Theirs, 1)} : 1" : "Кто за них вступится"));
            items.Add(new("Объявить войну", "do:declare", war.CanDeclare ? "Сначала спросим ещё раз" : war.Reason, Enabled: war.CanDeclare, Tone: "bad"));
        }
        return items;
    }

    static MenuItem About() => new("Что внутри страны", Icon: "politics", Note: "Правительство, партии, люди, законы", Items:
    [
        new("Правительство", "about:government", "Глава, министры, парламент"),
        new("Партии и выборы", "about:politics", "Кто у власти и кто популярен"),
        new("Население", "about:population", "Кто сколько получает и чем живёт"),
        new("Регионы", "about:regions", "Где богато, где бедно и где злятся"),
        new("Протесты и группы", "about:society", "Порядок и группы интересов"),
        new("Законы", "about:laws", "Что у них действует"),
        new("Отрасли и компании", "about:industry", "Что производят и чего не хватает"),
        new("Наука", "about:science", "Какие технологии освоили"),
    ]);

    static string LowerFirst(string s) => s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s[1..];

    static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
