using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>Полное досье: сведения о стране, переходы на экраны и разделы, которые раскрываются щелчком.</summary>
public partial class CountryPanel
{
    static readonly (string Title, string[] Stats)[] Sections =
    [
        ("Экономика", ["gdp_usd", "gdp_per_capita_usd", "gdp_ppp_per_capita", "gdp_growth_pct", "inflation_pct", "unemployment_pct",
            "investment_pct_gdp", "exports_pct_gdp", "imports_pct_gdp", "current_account_pct_gdp"]),
        ("Деньги и долг", ["policy_rate_pct", "exchange_rate_change_pct", "credit_rating", "bond_yield_pct", "gov_debt_pct_gdp",
            "interest_pct_gdp", "defaults"]),
        ("Бюджет", ["budget_balance_pct_gdp", "gov_revenue_pct_gdp", "gov_spending_pct_gdp", "tax_revenue_pct_gdp", "military_pct_gdp"]),
        ("Структура экономики", ["agriculture_pct_gdp", "industry_pct_gdp", "manufacturing_pct_gdp", "services_pct_gdp",
            "resource_rents_pct_gdp", "tourism_pct_gdp", "employment_agriculture_pct", "employment_industry_pct", "employment_services_pct"]),
        ("Прогноз", ["gdp_growth_trend_pct", "inflation_anchor_pct", "unemployment_natural_pct"]),
        ("Население", ["population", "population_growth_pct", "median_age", "life_expectancy", "fertility_rate", "birth_rate",
            "death_rate", "net_migration_rate", "age_0_14_pct", "age_65_plus_pct", "urban_pct", "labor_force", "gini"]),
        ("Классы", ["standard_of_living", "satisfaction", "radicalism"]),
        ("Условия жизни", ["housing_m2_per_person", "housing_price_index", "housing_shortage_pct", "crime_index", "pollution_index"]),
        ("Дипломатия", ["relations_player", "trade_share_player", "power_index", "power_rank", "sanctions_against", "spy_network"]),
        ("Армия", ["military_strength", "soldiers", "military_pct_gdp", "war_exhaustion"]),
        ("Энергетика", ["electricity_kwh_per_capita", "electricity_access_pct", "power_shortage_pct", "electricity_price_index",
            "low_carbon_power_pct", "power_imports_pct", "energy_import_dependence_pct"]),
        ("Власть", ["approval_pct", "ruling_poll_pct", "legitimacy", "democracy_index", "rule_of_law_index", "judicial_independence_index",
            "press_freedom_index", "civil_liberties_index", "corruption_index", "government_effectiveness"]),
    ];

    const string Decisions = "Решения правительства";

    VBoxContainer _full = null!;
    Button _switch = null!;
    GridContainer _facts = null!;
    Button _diplomacy = null!;
    Button _intelligence = null!;
    readonly Dictionary<string, FoldSection> _folds = new();
    readonly Dictionary<string, (Control Row, Label Value, string Hint)> _rows = new();
    AgePyramid _pyramid = null!;
    ClassTable _classes = null!;
    VBoxContainer _decisions = null!;
    string? _decisionsShown;
    FoldSection _regionFold = null!;

    void BuildFull()
    {
        _full = Column(0);
        _scrollBody.AddChild(_full);
        _facts = new GridContainer { Columns = 2 };
        _facts.AddThemeConstantOverride("h_separation", 16);
        _facts.AddThemeConstantOverride("v_separation", 5);
        _full.AddChild(_facts);
        _full.AddChild(new Control { CustomMinimumSize = new Vector2(0, 14) });

        var links = new GridContainer { Columns = 2 };
        links.AddThemeConstantOverride("h_separation", 8);
        links.AddThemeConstantOverride("v_separation", 8);
        _full.AddChild(links);
        Link(links, "Правительство", "government");
        Link(links, "Партии и опросы", "politics");
        Link(links, "Население", "population");
        _diplomacy = Link(links, "Дипломатия", "diplomacy");
        _intelligence = Link(links, "Разведка", "intelligence");
        _full.AddChild(new Control { CustomMinimumSize = new Vector2(0, 8) });

        foreach (var (title, stats) in Sections)
        {
            var content = Fold(title).Content;
            if (title == "Население")
            {
                _pyramid = new AgePyramid();
                content.AddChild(_pyramid);
            }
            foreach (var id in stats)
                AddRow(content, id);
            if (title == "Классы")
            {
                _classes = new ClassTable();
                _classes.Setup(_data.Classes.Classes);
                content.AddChild(_classes);
            }
        }
        _folds["Экономика"].Open = true;
        // Решения правительства (ИИ): приоритеты и последние решения с причинами — для стран без игрока.
        _decisions = Fold(Decisions).Content;
        _regionFold = Fold("Регионы");
        _regionFold.Content.AddThemeConstantOverride("separation", 0);
        _full.AddChild(new HSeparator());
        _switch = new Button { Text = "Играть за эту страну", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 44) };
        _switch.AddThemeFontSizeOverride("font_size", 16);
        _switch.Pressed += () =>
        {
            if (_countryId != null)
                PlayAs?.Invoke(_countryId);
        };
        _full.AddChild(_switch);
    }

    FoldSection Fold(string title)
    {
        var fold = new FoldSection(title);
        _full.AddChild(fold);
        _folds[title] = fold;
        return fold;
    }

    Button Link(Container links, string text, string screen)
    {
        var button = new Button { Text = text, FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 40) };
        button.AddThemeFontSizeOverride("font_size", 16);
        button.Pressed += () =>
        {
            if (_countryId != null)
                ScreenRequested?.Invoke(_countryId, screen);
        };
        links.AddChild(button);
        return button;
    }

    /// <summary>Раскрыть полное досье на разделе (например, «Население» или «Классы»).</summary>
    public void ScrollToSection(string title)
    {
        if (!_folds.TryGetValue(title, out var target))
            return;
        Full = true;
        foreach (var fold in _folds.Values)
            fold.Open = fold == target;
        // Прокрутить можно только после раскладки: высота раскрытого раздела станет известна через пару кадров.
        GetTree().CreateTimer(0.1).Timeout += () =>
        {
            if (IsInstanceValid(this))
                _scroll.ScrollVertical = (int)target.Position.Y;
        };
    }

    void AddRow(VBoxContainer content, string statId)
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Stop };
        var label = UiTheme.Text(_data.Indicator(statId).Name, 16, null, UiTheme.TextSecondary);
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        label.ClipText = true;
        label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        row.AddChild(label);
        var value = UiTheme.Text("", 16, UiTheme.Numbers);
        value.HorizontalAlignment = HorizontalAlignment.Right;
        row.AddChild(value);
        content.AddChild(row);
        _rows[statId] = (row, value, StatRow(row, statId) ? StatHint : "");
    }

    void RefreshFull(CountrySnapshot country, bool isPlayer, WorldSnapshot snapshot)
    {
        _diplomacy.Visible = !isPlayer && snapshot.Diplomacy != null;
        _intelligence.Visible = !isPlayer && snapshot.Intelligence != null;
        _switch.Visible = !isPlayer && snapshot.PlayerCountry != null;
        _pyramid.Show(country.Ages);
        _classes.Show(country.Classes);
        ShowDecisions(country, isPlayer, snapshot.Events);
        foreach (var (id, (row, value, hint)) in _rows)
        {
            var def = _data.Indicator(id);
            var stat = country.Stat(id);
            value.Text = stat == null ? "—" : Fmt.Value(def.Format, stat.Value, def.Unit);
            row.TooltipText = Explain.Stat(def, stat) + hint;
        }
    }

    string SystemName(CountrySnapshot country) => _data.Politics.Systems.GetValueOrDefault(WorldFactory.SystemId(country.System), "—");

    string RegimeName(CountrySnapshot country) => _data.Politics.Regimes?.GetValueOrDefault(WorldFactory.RegimeId(country.Regime)) ?? "—";

    string IncomeName(CountrySnapshot country) => _data.MapModes.IncomeGroups.FirstOrDefault(g => g.Id == WorldFactory.IncomeId(country.Income))?.Name ?? "—";

    void FillFacts(CountryRecord record, WorldSnapshot snapshot)
    {
        foreach (var child in _facts.GetChildren())
            child.QueueFree();
        var politics = _data.Politics.Countries.FirstOrDefault(p => p.Id == record.Id);
        var country = snapshot.Countries[record.Id];
        AddFact("Название", record.OfficialName);
        AddFact("Регион мира", record.Subregion);
        AddFact("Строй", SystemName(country), politics is null ? null : PoliticsTooltip(politics));
        AddFact("Режим", RegimeName(country),
            "Насколько власть на деле сменяема: демократия — свободные выборы, гибридный режим — выборы с перекосом в пользу власти, авторитарный — выборы формальны или их нет.");
        if (country.Government is { } g)
            AddFact("Глава", $"{g.Leader.Name} ({g.LeaderTitle.ToLowerInvariant()})", "Глава исполнительной власти. Подробнее — кнопка «Правительство» ниже или клавиша G.");
        AddFact("Доход", IncomeName(country), "Уровень дохода на душу населения: низкий, ниже среднего, выше среднего или высокий.");
        if (snapshot.Currencies.GetValueOrDefault(record.Id) is { } currency)
            AddFact("Валюта", CurrencyText(currency), CurrencyTooltip(currency));
    }

    void FillRegionList(string countryId)
    {
        foreach (var child in _regionFold.Content.GetChildren())
            child.QueueFree();
        var own = _data.Regions.Regions.Where(r => r.Country == countryId).OrderByDescending(r => r.Population).ToList();
        _regionFold.Title = $"Регионы: {own.Count}";
        foreach (var r in own)
        {
            var button = new CardButton { TooltipText = RegionTooltip(r) };
            button.Setup(padH: 8, padV: 3, radius: 8, flat: true);
            var row = new HBoxContainer();
            button.Body.AddChild(row);
            var name = UiTheme.Text(r.Name, 16);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            name.ClipText = true;
            name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            row.AddChild(name);
            row.AddChild(UiTheme.Text(Fmt.People(r.Population), 16, null, UiTheme.TextMuted));
            button.PassMouse();
            var regionId = r.Id;
            button.Pressed += () => RegionChosen?.Invoke(regionId);
            _regionFold.Content.AddChild(button);
        }
    }

    string CurrencyName(string code) =>
        _data.Currencies.Currencies.FirstOrDefault(c => c.Id == code)?.Name ?? code;

    string CurrencyText(CurrencySnapshot c) => CurrencyName(c.Code) is var name && name != c.Code ? $"{name} ({c.Code})" : c.Code;

    string CurrencyTooltip(CurrencySnapshot c)
    {
        var regime = c.Floating
            ? "Плавающий курс: центробанк сам ставит ключевую ставку по инфляции и состоянию экономики, курс к доллару меняется."
            : $"Курс привязан к валюте {CurrencyName(c.Anchor!)}: ставка следует за ставкой {c.Anchor}, курс к ней не меняется.";
        var shared = c.Users > 1
            ? $"\nВалютой пользуются {c.Users} стран(ы): ставку задаёт общий центробанк ({c.Bank ?? "по стране-эмитенту"}) по средней инфляции и экономике всех."
            : "";
        return regime + shared;
    }

    static string RegionTooltip(RegionRecord r)
    {
        var lines = new List<string>
        {
            r.Name,
            $"Население: {Fmt.People(r.Population)}, площадь: {Fmt.Number(r.AreaKm2, 0)}{Fmt.Nbsp}км²",
        };
        if (!string.IsNullOrEmpty(r.Capital))
            lines.Add("Главный город: " + r.Capital);
        return string.Join('\n', lines);
    }

    static string PoliticsTooltip(PoliticsRecord p)
    {
        var text = "Тип системы задаёт, кто формирует правительство и как меняется власть.";
        if (!string.IsNullOrEmpty(p.Note))
            text += "\n\nОсобенность: " + p.Note;
        return text;
    }

    void AddFact(string caption, string value, string? tooltip = null)
    {
        _facts.AddChild(UiTheme.Text(caption, 15, null, UiTheme.TextMuted));
        var label = Wrapped(value, 16, UiTheme.TextPrimary);
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        label.CustomMinimumSize = new Vector2(250, 0);
        if (tooltip != null)
        {
            label.MouseFilter = MouseFilterEnum.Stop;
            label.TooltipText = tooltip;
        }
        _facts.AddChild(label);
    }

    static readonly string[] PriorityNames = ["рост", "стабильность", "сила", "переизбрание"];

    /// <summary>Приоритеты правительства (почему — в подсказке) и его последние решения с причинами; перерисовка — только когда решения новые.</summary>
    void ShowDecisions(CountrySnapshot country, bool isPlayer, EventsSnapshot? events)
    {
        var ai = country.Ai;
        var key = $"{country.Id}|{isPlayer}|{ai?.Decisions.Count}|{ai?.Decisions.FirstOrDefault()?.Date}|{ai?.Decisions.FirstOrDefault()?.Text}|" +
                  string.Join(",", ai?.Priorities.Select(p => Math.Round(p, 2)) ?? []) + (isPlayer ? $"|{events?.Version}" : "");
        if (key == _decisionsShown)
            return;
        _decisionsShown = key;
        foreach (var child in _decisions.GetChildren())
            child.QueueFree();
        if (isPlayer || ai == null)
        {
            _decisions.AddChild(Wrapped("Страной управляете вы.", 16, UiTheme.TextSecondary));
            if (isPlayer && events != null)
                ShowEvents(events);
            return;
        }
        var priorities = Wrapped("Приоритеты: " + string.Join(", ", ai.Priorities.Select((w, k) => (w, k)).OrderByDescending(x => x.w)
            .Select(x => $"{PriorityNames[x.k]} {Fmt.Number(x.w * 100, 0)}%")) + ".", 16, UiTheme.TextPrimary);
        priorities.TooltipText = ai.Why.Count > 0 ? "Почему: " + string.Join("; ", ai.Why) + "." : "Обычное правительство без особых пристрастий.";
        priorities.MouseFilter = MouseFilterEnum.Stop;
        _decisions.AddChild(priorities);
        if (ai.Decisions.Count == 0)
            _decisions.AddChild(Wrapped("Решений пока не было.", 15, UiTheme.TextMuted));
        foreach (var d in ai.Decisions)
        {
            var line = Wrapped($"{Fmt.MonthYear(d.Date)} · {d.Text}", 15, UiTheme.TextSecondary);
            _decisions.AddChild(line);
            if (d.Why.Length == 0)
                continue;
            line.TooltipText = "Почему: " + d.Why;
            line.MouseFilter = MouseFilterEnum.Stop;
            _decisions.AddChild(Wrapped(d.Why, 14, UiTheme.TextMuted));
        }
    }

    /// <summary>Ваши решения по событиям: последствия, которые ещё действуют, и последние события.</summary>
    void ShowEvents(EventsSnapshot events)
    {
        if (events.Active.Count > 0)
        {
            _decisions.AddChild(Wrapped("Действуют последствия ваших решений:", 15, UiTheme.TextPrimary));
            foreach (var a in events.Active)
                _decisions.AddChild(Wrapped($"{a.Title} — {a.Option.ToLowerInvariant()}, до {Fmt.MonthYear(a.Until)}. {string.Join(". ", a.Lines)}.", 14, UiTheme.TextMuted));
        }
        if (events.History.Count > 0)
            _decisions.AddChild(Wrapped("Последние события:", 15, UiTheme.TextPrimary));
        foreach (var e in events.History)
            _decisions.AddChild(Wrapped($"{Fmt.MonthYear(e.Date)} · {e.Title}: {e.Decision.ToLowerInvariant()}", 15, UiTheme.TextSecondary));
    }
}
