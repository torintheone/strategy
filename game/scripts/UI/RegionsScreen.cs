using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Regions;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Экран «Регионы»: слева — вся страна и список регионов (по жителям, доходу или настроению), справа — выбранное. У региона: чем живёт,
/// сколько получают, есть ли работа, почему такое настроение и чем ему помочь.
/// </summary>
public partial class RegionsScreen : SheetScreen
{
    public const string Overview = "overview";
    static readonly (string Id, string Name)[] Orders = [("mood", "Настроение"), ("income", "Доход"), ("people", "Жители"), ("loyalty", "Верность")];

    GameData _data = null!;
    Dictionary<string, RegionRecord> _records = null!;
    TabRow _order = null!;
    VBoxContainer _list = null!;
    VBoxContainer _page = null!;
    ScrollContainer _pageScroll = null!;
    string? _countryId;
    string _open = Overview;
    string? _shown;
    WorldSnapshot? _world;
    CountrySnapshot _country = null!;
    IReadOnlyList<RegionLife> _regions = [];
    RegionsSnapshot? _room;
    Money _money = new("USD", "$", 1);

    /// <summary>Показать регион на карте.</summary>
    public event Action<string>? MapRequested;
    public event Action<string>? BuildRequested;
    /// <summary>Поездка в регион.</summary>
    public event Action<string>? VisitChosen;
    /// <summary>Регион, программа, начать (true) или свернуть.</summary>
    public event Action<string, string, bool>? HelpChosen;
    public event Action<string>? SupportChosen;
    /// <summary>Режим карты, который открыть.</summary>
    public event Action<string>? ModeRequested;

    public string? CountryId => _countryId;
    /// <summary>Что открыто: overview или id региона.</summary>
    public string Current => _open;

    public void Setup(GameData data)
    {
        _data = data;
        _records = data.Regions.Regions.ToDictionary(r => r.Id, StringComparer.Ordinal);
        InitSheet(data, "regions");
        var split = Split();
        var left = new VBoxContainer { CustomMinimumSize = new Vector2(400, 0) };
        left.AddThemeConstantOverride("separation", 8);
        split.AddChild(left);
        _order = new TabRow(Orders, Orders[0].Id, small: true);
        _order.Chosen += id =>
        {
            _order.Active = id;
            Render();
        };
        left.AddChild(_order);
        left.AddChild(Kit.Scroll(400, 1, out _list));
        split.AddChild(new VSeparator());
        _pageScroll = Kit.Scroll(0, 16, out _page);
        split.AddChild(_pageScroll);
    }

    /// <summary>Показать страну; region — сразу открыть его страницу.</summary>
    public void ShowCountry(string countryId, string? region, WorldSnapshot snapshot)
    {
        if (countryId != _countryId || region != null)
            _open = region ?? Overview;
        _countryId = countryId;
        _shown = null;
        _pageScroll.ScrollVertical = 0;
        Appear(() => Refresh(snapshot));
    }

    public void Open(string page)
    {
        _open = page;
        _pageScroll.ScrollVertical = 0;
        Render();
    }

    /// <summary>Регионы меняются раз в месяц или от решения игрока: чаще экран не перерисовывается.</summary>
    public void Refresh(WorldSnapshot snapshot)
    {
        if (_countryId == null || !snapshot.Countries.TryGetValue(_countryId, out var country))
            return;
        var room = snapshot.Regions?.Country == _countryId ? snapshot.Regions : null;
        var regions = snapshot.RegionLife.Values.Where(r => r.Country == _countryId).ToList();
        var signature = $"{snapshot.Date:yyyy-MM}|{room?.Support}|{room?.WhyNoVisit}|{room?.WhyNoSupport}|{Governors(room)}|{string.Join(',', room?.Programs.Select(p => p.Region + p.Program) ?? [])}|{regions.Sum(r => r.Mood * r.Share):F3}|{regions.Count}|{Trouble(room, country)}";
        if (signature == _shown)
            return;
        (_shown, _world, _country, _regions, _room) = (signature, snapshot, country, regions, room);
        var name = _data.Countries.Countries.First(c => c.Id == _countryId).ShortName;
        Info = $"{name}: {Fmt.Plural(regions.Count, "регион", "региона", "регионов")}" + (room != null ? "" : ". Это не ваша страна, можно только смотреть");
        RefreshCurrency();
    }

    public void RefreshCurrency()
    {
        if (_world == null || _countryId == null)
            return;
        _money = Money.Of(_data, _world.ExchangeRates, _world.Currencies[_countryId].Code, GameSettings.Currency);
        Render();
    }

    void Render()
    {
        if (_world == null)
            return;
        if (_open != Overview && _regions.All(r => r.Id != _open))
            _open = Overview;
        RenderList();
        Kit.Clear(_page);
        if (_regions.Count == 0)
            _page.AddChild(Kit.Muted("Эта страна сейчас не управляет ни одним регионом."));
        else if (_open == Overview)
            RenderOverview();
        else
            RenderRegion(_regions.First(r => r.Id == _open));
    }

    void RenderList()
    {
        Kit.Clear(_list);
        _list.AddChild(Kit.ListRow("Вся страна", () => Open(Overview), _open == Overview));
        _list.AddChild(new HSeparator());
        var ordered = _order.Active switch
        {
            "income" => _regions.OrderByDescending(r => r.Income),
            "people" => _regions.OrderByDescending(r => r.Share),
            "loyalty" => _regions.OrderBy(r => Governor(r)?.Person.Loyalty ?? 100),
            _ => _regions.OrderBy(r => r.Mood),
        };
        foreach (var r in ordered)
        {
            var right = _order.Active switch { "income" => Monthly(r), "people" => Fmt.People(r.Population), "loyalty" => Governor(r) is { } g ? GovernorText.Loyalty(g) : "—",
                _ => TroubleMark(r) is { Length: > 0 } mark ? mark : PeopleText.Mood(r.Mood) };
            var color = _order.Active switch
            {
                "mood" => TroubleMark(r).Length > 0 ? UiTheme.Critical : ClassTable.MoodColor(r.Mood),
                "loyalty" when Governor(r) is { } g => ClassTable.MoodColor(g.Person.Loyalty),
                _ => (Color?)null,
            };
            _list.AddChild(Kit.ListRow(NameOf(r), () => Open(r.Id), _open == r.Id, right, color));
        }
    }

    GovernorSnapshot? Governor(RegionLife r) => _room?.Governors.GetValueOrDefault(r.Id);

    string NameOf(RegionLife r) => _records[r.Id].Name;

    string Monthly(RegionLife r) => _money.Exact(PeopleText.Monthly(r.IncomePpp, _country.Incomes?.Rate ?? 0, _money));

    // --- Вся страна

    void RenderOverview()
    {
        _page.AddChild(Kit.Title("Как живут регионы"));
        var rich = _regions.MaxBy(r => r.Income)!;
        var poor = _regions.MinBy(r => r.Income)!;
        var angry = _regions.Where(r => r.Mood < 35).ToList();
        var worst = _regions.MinBy(r => r.Mood)!;
        var facts = Kit.Row(28);
        _page.AddChild(facts);
        facts.AddChild(Kit.Fact("Богаче всех", Monthly(rich), NameOf(rich), null, "Доход на человека в месяц, после налогов."));
        facts.AddChild(Kit.Fact("Беднее всех", Monthly(poor), NameOf(poor), null, "Доход на человека в месяц, после налогов."));
        facts.AddChild(Kit.Fact("Разрыв", poor.Income > 0 ? $"в {Fmt.Number(rich.Income / poor.Income, 1)}{Fmt.Nbsp}раза" : "—", "между ними"));
        facts.AddChild(Kit.Fact("Где злятся", angry.Count == 0 ? "нигде" : Fmt.Plural(angry.Count, "регион", "региона", "регионов"),
            angry.Count == 0 ? $"хуже всего: {NameOf(worst)}" : $"{Fmt.People(angry.Sum(r => r.Population))} человек", angry.Count > 0 ? UiTheme.Critical : null));

        RenderTroubles();
        RenderForeignHelp(null);
        var maps = Kit.Row(10);
        maps.AddChild(UiTheme.Text("На карте", Kit.Body, null, UiTheme.TextSecondary));
        foreach (var mode in _data.MapModes.Modes.Where(m => m.Kind is "region_bins" or "region_diverging"))
        {
            var id = mode.Id;
            maps.AddChild(Kit.Push(mode.Name, () => ModeRequested?.Invoke(id)));
        }
        _page.AddChild(maps);

        if (_room != null)
        {
            RenderGovernors();
            RenderPrograms();
            RenderSupport();
        }

        var columns = Kit.Row(44);
        _page.AddChild(columns);
        // Маленькая страна помещается целиком в один столбец, большая показывает края.
        var few = _regions.Count <= 8;
        Compare(columns, few ? "Доход на человека в месяц" : "Самые богатые", _regions.OrderByDescending(r => r.Income).Take(8), rich.Income);
        if (!few)
            Compare(columns, "Самые бедные", _regions.OrderBy(r => r.Income).Take(8), rich.Income);
    }

    void Compare(HBoxContainer columns, string title, IEnumerable<RegionLife> regions, double most)
    {
        var box = Kit.Column(2);
        columns.AddChild(box);
        box.AddChild(Kit.Heading(title));
        foreach (var r in regions)
        {
            var row = Kit.Row(12);
            var label = Kit.Line(NameOf(r), Kit.Body);
            (label.CustomMinimumSize, label.SizeFlagsHorizontal) = (new Vector2(210, 0), SizeFlags.Fill);
            row.AddChild(label);
            row.AddChild(new ShareBar(r.Income / most, UiTheme.Info));
            row.AddChild(Kit.Value(Monthly(r), null, Kit.Body, 110));
            box.AddChild(Kit.Clickable(row, () => Open(r.Id)));
        }
    }

    void RenderPrograms()
    {
        _page.AddChild(Kit.Heading($"Помощь регионам: идёт {_room!.Programs.Count} из {_data.RegionsBalance.ProgramLimit}"));
        if (_room.Programs.Count == 0)
            _page.AddChild(Kit.Muted("Пока никакой. Откройте регион в списке слева и выберите, чем ему помочь."));
        foreach (var p in _room.Programs)
        {
            var record = _data.RegionEconomy.Programs.First(x => x.Id == p.Program);
            _page.AddChild(Kit.ActionRow($"{_records[p.Region].Name}: {record.Name.ToLowerInvariant()}", Running(p), Kit.Push("Открыть", () => Open(p.Region))));
        }
    }

    string Running(RegionProgram p) => $"Прошло {Fmt.Number(p.Progress(_world!.Date) * 100, 0)}% срока, до {Fmt.Date(p.Ends)}. Стоит {Yearly(p.Cost)}.";

    void RenderSupport()
    {
        _page.AddChild(Kit.Heading("Делиться ли богатым регионам с бедными"));
        var row = Kit.Row(8);
        _page.AddChild(row);
        foreach (var s in _data.RegionEconomy.Support)
        {
            var on = s.Id == _room!.Support;
            var id = s.Id;
            var choice = Kit.Choice(s.Name, on, _room.WhyNoSupport is { } why && !on ? why : SupportHint(s), () => SupportChosen?.Invoke(id));
            choice.Disabled = !on && _room.WhyNoSupport != null;
            row.AddChild(choice);
        }
        var current = _data.RegionEconomy.Support.First(s => s.Id == _room!.Support);
        _page.AddChild(Kit.Muted($"{current.Text}. {SupportHint(current)}{(_room!.WhyNoSupport is { } wait ? " " + wait : "")}"));
    }

    /// <summary>Доля ВВП деньгами: «1,2 млрд ₽ в год».</summary>
    string Yearly(double percent) => _country.Stat("gdp_usd")?.Value is { } gdp
        ? Money.OfUsd(_data, _world!.ExchangeRates, _world.Currencies[_countryId!].Code, GameSettings.Currency).Big(gdp * percent / 100) + " в год" : RegionText.Cost(percent);

    static string SupportHint(RegionSupportRecord s) => s.Cost == 0 ? "Без новых расходов."
        : $"{(s.Cost > 0 ? "Расходы бюджета вырастут" : "Бюджет сбережёт")} на {Fmt.Number(Math.Abs(s.Cost), 1)}% ВВП, рост экономики {Fmt.Signed(s.Growth, 2)}{Fmt.Nbsp}п.{Fmt.Nbsp}п. в год. "
          + (s.Cost > 0 ? "Бедные регионы станут спокойнее, богатые — недовольнее." : "Богатые регионы обрадуются, бедные — нет.");

    // --- Один регион

    void RenderRegion(RegionLife r)
    {
        var info = _records[r.Id];
        var head = Kit.Row(12);
        _page.AddChild(head);
        head.AddChild(Kit.Title(info.Name));
        head.AddChild(Kit.Push("На карте", () => MapRequested?.Invoke(r.Id)));
        if (_room != null)
            head.AddChild(Kit.Push("Построить здесь", () => BuildRequested?.Invoke(r.Id)));
        var known = RegionText.Known(_data, r);
        _page.AddChild(Kit.Muted((string.IsNullOrEmpty(info.Capital) ? "" : $"Главный город — {info.Capital}. ") + (known.Length > 0 ? $"Чем известен: {known}." : "Живёт примерно как вся страна.")));

        var facts = Kit.Row(28);
        _page.AddChild(facts);
        var national = _country.Stat("unemployment_pct")?.Value ?? r.Unemployment;
        var place = _regions.Count(x => x.Income > r.Income) + 1;
        facts.AddChild(Kit.Fact("Жителей", Fmt.People(r.Population), $"{Fmt.Value("percent", r.Share * 100)} страны"));
        facts.AddChild(Kit.Fact("Доход на человека в месяц", Monthly(r), RegionText.Income(r.Income), null, $"После налогов. {place}-е место из {_regions.Count} регионов."));
        facts.AddChild(Kit.Fact("Безработица", Fmt.Value("percent", r.Unemployment), $"по стране {Fmt.Value("percent", national)}", r.Unemployment > national * 1.4 && r.Unemployment > 5 ? UiTheme.Critical : null));
        facts.AddChild(Kit.Fact("Люди", PeopleText.Mood(r.Mood), $"настроение {Fmt.Number(r.Mood, 0)} из 100", r.Mood < 35 ? UiTheme.Critical : null, "50 — спокойствие. Ниже 35 люди злятся на власть."));

        RenderTroubles(r);
        RenderForeignHelp(r.Id);
        if (_room?.Governors.GetValueOrDefault(r.Id) is { } governor)
            RenderGovernor(r, governor);
        _page.AddChild(Kit.Heading("Чем живёт"));
        _page.AddChild(Economy(r));

        var columns = Kit.Row(44);
        _page.AddChild(columns);
        var left = Kit.Column(6);
        columns.AddChild(left);
        left.AddChild(Kit.Heading("Почему такое настроение"));
        var country = r.Factors[0];
        left.AddChild(new MoodRow("Как и по всей стране", country.Value - 50, 20, "Настроение страны без местных причин: 50 — спокойствие.", 300));
        foreach (var f in r.Factors.Skip(1).OrderByDescending(f => Math.Abs(f.Value)))
            left.AddChild(new MoodRow(f.Label, f.Value, 20, f.Label, 300));
        var sites = CountryPanel.SiteLines(_world!, r.Id, info.Country);
        if (sites.Count > 0)
        {
            left.AddChild(Kit.Heading("Стройки и заводы"));
            foreach (var line in sites)
                left.AddChild(Kit.Wrapped(line));
        }
        RenderYears(left, r);

        if (_room == null)
            return;
        var right = Kit.Column(12);
        columns.AddChild(right);
        right.AddChild(Kit.Heading("Чем помочь"));
        var visit = Kit.Push("Поехать", () => VisitChosen?.Invoke(r.Id), 120);
        visit.Disabled = _room.WhyNoVisit != null;
        right.AddChild(Kit.ActionRow("Поездка в регион", _room.WhyNoVisit ?? $"Встретиться с жителями: настроение +{Fmt.Number(_data.RegionsBalance.VisitMood, 0)}, со временем забудется. Раз в {Fmt.Plural(_data.RegionsBalance.VisitMonths, "месяц", "месяца", "месяцев")}.", visit));
        foreach (var p in _data.RegionEconomy.Programs)
        {
            var id = p.Id;
            if (_room.Programs.FirstOrDefault(x => x.Region == r.Id && x.Program == id) is { } running)
            {
                right.AddChild(Kit.ActionRow(p.Name, Running(running), Kit.Push("Свернуть", () => HelpChosen?.Invoke(r.Id, id, false), 120, critical: true)));
                continue;
            }
            var why = _room.WhyNoProgram(_data, r.Id, id);
            var start = Kit.Push("Начать", () => HelpChosen?.Invoke(r.Id, id, true), 120);
            start.Disabled = why != null;
            right.AddChild(Kit.ActionRow(p.Name, why ?? $"{p.Text}. {Fmt.Plural(p.Months, "месяц", "месяца", "месяцев")}, {Yearly(RegionActions.Cost(r, p))}: {RegionText.Gains(p, _room.Governors.GetValueOrDefault(r.Id)?.Quality ?? 1)}. {RegionText.Keeps(p)}", start));
        }
    }

    /// <summary>Полоса отраслей: четыре главные — цветом, остальные вместе; под ней те же отрасли словами.</summary>
    VBoxContainer Economy(RegionLife r)
    {
        var box = Kit.Column(6);
        var colors = UiTheme.Palette.Sources;
        var all = r.Industries.Select((share, i) => (Share: share, _data.Industries.Industries[i].Name)).Where(x => x.Share >= 0.005).OrderByDescending(x => x.Share).ToList();
        static string Percent(double share) => Fmt.Number(share * 100, 0) + "%";
        var parts = all.Take(colors.Length).Select((x, k) => new SplitBar.Part(x.Share, colors[k], $"{x.Name} {Percent(x.Share)}", $"{x.Name}: {Percent(x.Share)} всего, что производит регион", Short: Percent(x.Share))).ToList();
        var rest = all.Skip(colors.Length).ToList();
        var other = 1 - parts.Sum(p => p.Value);
        parts.Add(new SplitBar.Part(other, UiTheme.Track, $"остальное {Percent(other)}", string.Join('\n', rest.Select(x => $"{x.Name}: {Percent(x.Share)}"))));
        var bar = new SplitBar { CustomMinimumSize = new Vector2(80, 40) };
        bar.Show(parts);
        box.AddChild(bar);
        var names = Kit.Row(20);
        foreach (var part in parts.Take(colors.Length))
            names.AddChild(UiTheme.Text(part.Label, 14, null, part.Color));
        box.AddChild(names);
        box.AddChild(Kit.Muted("Ещё: " + string.Join(", ", rest.Take(5).Select(x => $"{x.Name} {Percent(x.Share)}")) + "."));
        return box;
    }

    void RenderYears(VBoxContainer box, RegionLife r)
    {
        if (_room == null)
            return;
        box.AddChild(Kit.Heading("Настроение по годам"));
        if (_room.History.GetValueOrDefault(r.Id) is not { Count: > 0 } years)
        {
            box.AddChild(Kit.Muted("График появится через год игры."));
            return;
        }
        var chart = new LineChart { CustomMinimumSize = new Vector2(0, 150), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        chart.Show(years.Select(y => (y.Year.ToString(System.Globalization.CultureInfo.InvariantCulture), y.Mood)).Append(("сейчас", r.Mood)).ToList(), "number0", null, UiTheme.Info, true);
        box.AddChild(chart);
    }
}
