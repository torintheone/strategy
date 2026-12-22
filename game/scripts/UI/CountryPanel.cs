using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>Досье страны справа: выбранный регион, общие сведения, показатели с подсказками «почему» и список регионов.</summary>
public partial class CountryPanel : GlassPanel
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

    GameData _data = null!;
    Dictionary<string, RegionRecord> _regions = null!;
    Label _name = null!;
    Label _official = null!;
    Label _status = null!;
    VBoxContainer _regionBox = null!;
    Label _regionTitle = null!;
    Label _regionLine = null!;
    Label _regionControl = null!;
    GridContainer _facts = null!;
    Button _play = null!;
    Label _playing = null!;
    Button _intelligence = null!;
    Label _regionsHeader = null!;
    VBoxContainer _regionList = null!;
    readonly Dictionary<string, (Control Row, Label Value)> _rows = new();
    AgePyramid _pyramid = null!;
    ClassTable _classes = null!;
    ScrollContainer _scroll = null!;
    VBoxContainer _decisions = null!;
    string? _decisionsShown;
    readonly Dictionary<string, Control> _sectionHeaders = new();
    string? _countryId;
    string? _regionId;

    public event Action? Closed;
    public event Action<string>? PlayAs;
    public event Action<string>? RegionChosen;
    public event Action<string>? GovernmentRequested;
    public event Action<string>? PoliticsRequested;
    public event Action<string>? IntelligenceRequested;

    public string? CountryId => _countryId;

    public void Setup(GameData data)
    {
        _data = data;
        _regions = data.Regions.Regions.ToDictionary(r => r.Id, StringComparer.Ordinal);
        SetAnchorsPreset(LayoutPreset.RightWide);
        OffsetLeft = -432;
        OffsetRight = -12;
        OffsetTop = 78;
        OffsetBottom = -12;
        MouseFilter = MouseFilterEnum.Stop;
        InitGlass(radius: 16, padH: 20, padV: 18);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        Body.AddChild(column);

        var header = new HBoxContainer();
        column.AddChild(header);
        var titles = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        titles.AddThemeConstantOverride("separation", 0);
        header.AddChild(titles);
        _name = UiTheme.Text("", 28, UiTheme.SerifBold);
        _name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        titles.AddChild(_name);
        _official = UiTheme.Text("", 13, null, UiTheme.TextMuted);
        _official.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        titles.AddChild(_official);
        var close = new Button { Text = "×", Flat = true, TooltipText = "Закрыть (Esc)", FocusMode = FocusModeEnum.None };
        close.AddThemeFontSizeOverride("font_size", 22);
        close.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        close.Pressed += () => Closed?.Invoke();
        header.AddChild(close);

        _status = UiTheme.Text("", 13, null, UiTheme.AccentLight);
        _status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        column.AddChild(_status);

        // Выбранный на карте регион.
        _regionBox = new VBoxContainer();
        _regionBox.AddThemeConstantOverride("separation", 0);
        var regionPanel = new PanelContainer();
        regionPanel.AddThemeStyleboxOverride("panel", UiTheme.Box(new Color(1, 1, 1, 0.05f), UiTheme.PanelBorder, 10, 12, 9));
        regionPanel.AddChild(_regionBox);
        column.AddChild(regionPanel);
        _regionTitle = UiTheme.Text("", 16, UiTheme.SemiBold);
        _regionTitle.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _regionLine = UiTheme.Text("", 13, null, UiTheme.TextSecondary);
        _regionLine.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _regionControl = UiTheme.Text("", 13, UiTheme.Medium, UiTheme.Critical);
        _regionBox.AddChild(_regionTitle);
        _regionBox.AddChild(_regionLine);
        _regionBox.AddChild(_regionControl);

        _facts = new GridContainer { Columns = 2 };
        _facts.AddThemeConstantOverride("h_separation", 14);
        _facts.AddThemeConstantOverride("v_separation", 4);
        column.AddChild(_facts);

        _play = new Button { Text = "Играть за эту страну", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 38) };
        _play.AddThemeColorOverride("font_color", UiTheme.Ocean);
        _play.AddThemeColorOverride("font_hover_color", UiTheme.Ocean);
        _play.AddThemeColorOverride("font_pressed_color", UiTheme.Ocean);
        _play.AddThemeFontOverride("font", UiTheme.SemiBold);
        _play.AddThemeStyleboxOverride("normal", UiTheme.Box(UiTheme.Accent, null, 10, 14, 8));
        _play.AddThemeStyleboxOverride("hover", UiTheme.Box(UiTheme.AccentLight, null, 10, 14, 8));
        _play.AddThemeStyleboxOverride("pressed", UiTheme.Box(UiTheme.AccentLight, null, 10, 14, 8));
        _play.Pressed += () =>
        {
            if (_countryId != null)
                PlayAs?.Invoke(_countryId);
        };
        column.AddChild(_play);
        _playing = UiTheme.Text("Вы управляете этой страной", 14, UiTheme.Medium, UiTheme.Accent);
        column.AddChild(_playing);
        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 6);
        column.AddChild(buttons);
        var governmentButton = new Button { Text = "Правительство", FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        governmentButton.Pressed += () =>
        {
            if (_countryId != null)
                GovernmentRequested?.Invoke(_countryId);
        };
        buttons.AddChild(governmentButton);
        var politicsButton = new Button { Text = "Партии и опросы", FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        politicsButton.Pressed += () =>
        {
            if (_countryId != null)
                PoliticsRequested?.Invoke(_countryId);
        };
        buttons.AddChild(politicsButton);
        _intelligence = new Button { Text = "Разведка: сеть и досье", FocusMode = FocusModeEnum.None };
        _intelligence.Pressed += () =>
        {
            if (_countryId != null)
                IntelligenceRequested?.Invoke(_countryId);
        };
        column.AddChild(_intelligence);

        var scroll = _scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        column.AddChild(scroll);
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 2);
        scroll.AddChild(body);

        foreach (var (title, stats) in Sections)
        {
            body.AddChild(new HSeparator());
            var sectionHeader = UiTheme.Text(title.ToUpperInvariant(), 12, UiTheme.MapCountryFont, UiTheme.Accent);
            body.AddChild(sectionHeader);
            _sectionHeaders[title] = sectionHeader;
            if (title == "Население")
            {
                _pyramid = new AgePyramid();
                body.AddChild(_pyramid);
            }
            foreach (var id in stats)
                AddRow(body, id);
            if (title == "Классы")
            {
                _classes = new ClassTable();
                _classes.Setup(_data.Classes.Classes);
                body.AddChild(_classes);
            }
        }
        // Решения правительства (ИИ): приоритеты и последние решения с причинами — для стран без игрока.
        body.AddChild(new HSeparator());
        var decisionsHeader = UiTheme.Text("РЕШЕНИЯ ПРАВИТЕЛЬСТВА", 12, UiTheme.MapCountryFont, UiTheme.Accent);
        body.AddChild(decisionsHeader);
        _sectionHeaders["Решения правительства"] = decisionsHeader;
        _decisions = new VBoxContainer();
        _decisions.AddThemeConstantOverride("separation", 4);
        body.AddChild(_decisions);
        body.AddChild(new HSeparator());
        _regionsHeader = UiTheme.Text("", 12, UiTheme.SemiBold, UiTheme.TextMuted);
        body.AddChild(_regionsHeader);
        _regionList = new VBoxContainer();
        _regionList.AddThemeConstantOverride("separation", 0);
        body.AddChild(_regionList);
        body.AddChild(new HSeparator());
    }

    /// <summary>Прокрутить досье к разделу (например, «Население» или «Классы»).</summary>
    public void ScrollToSection(string title)
    {
        if (_sectionHeaders.TryGetValue(title, out var header))
            _scroll.ScrollVertical = (int)header.Position.Y - 8;
    }

    void AddRow(VBoxContainer body, string statId)
    {
        var def = _data.Indicator(statId);
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Stop };
        var label = UiTheme.Text(def.Name, 14, null, UiTheme.TextSecondary);
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(label);
        var value = UiTheme.Text("", 14, UiTheme.Numbers);
        value.HorizontalAlignment = HorizontalAlignment.Right;
        row.AddChild(value);
        body.AddChild(row);
        _rows[statId] = (row, value);
    }

    public void ShowCountry(string id, string? regionId, WorldSnapshot snapshot)
    {
        var changedCountry = id != _countryId;
        _countryId = id;
        _regionId = regionId;
        var record = _data.Countries.Countries.First(c => c.Id == id);
        _name.Text = record.Name;
        _official.Text = record.OfficialName;
        _status.Text = record.UnMember ? "" : "Не член ООН. " + record.StatusNote;
        _status.Visible = !record.UnMember;

        if (changedCountry)
        {
            foreach (var child in _facts.GetChildren())
                child.QueueFree();
            var politics = _data.Politics.Countries.FirstOrDefault(p => p.Id == id);
            var country = snapshot.Countries[id];
            AddFact("Столица", record.Capital);
            AddFact("Регион мира", record.Subregion);
            AddFact("Строй", _data.Politics.Systems.GetValueOrDefault(WorldFactory.SystemId(country.System), "—"),
                politics is null ? null : PoliticsTooltip(politics));
            AddFact("Режим", _data.Politics.Regimes?.GetValueOrDefault(WorldFactory.RegimeId(country.Regime)) ?? "—",
                "Насколько власть на деле сменяема: демократия — свободные выборы, гибридный режим — выборы с перекосом в пользу власти, авторитарный — выборы формальны или их нет.");
            if (country.Government is { } g)
                AddFact("Глава", $"{g.Leader.Name} ({g.LeaderTitle.ToLowerInvariant()})",
                    "Глава исполнительной власти. Подробнее — кнопка «Правительство и парламент» ниже или клавиша G.");
            AddFact("Доход", _data.MapModes.IncomeGroups.FirstOrDefault(g => g.Id == WorldFactory.IncomeId(country.Income))?.Name ?? "—",
                "Уровень дохода на душу населения: низкий, ниже среднего, выше среднего или высокий.");
            if (snapshot.Currencies.GetValueOrDefault(id) is { } currency)
                AddFact("Валюта", CurrencyText(currency), CurrencyTooltip(currency));
            FillRegionList(id);
        }
        var appearing = !Visible;
        Visible = true;
        Refresh(snapshot);
        if (appearing)
            AnimateIn(new Vector2(1, 0.1f));
    }

    void FillRegionList(string countryId)
    {
        foreach (var child in _regionList.GetChildren())
            child.QueueFree();
        var own = _data.Regions.Regions.Where(r => r.Country == countryId).OrderByDescending(r => r.Population).ToList();
        _regionsHeader.Text = $"РЕГИОНЫ: {own.Count}";
        foreach (var r in own)
        {
            var button = new Button
            {
                Flat = true,
                FocusMode = FocusModeEnum.None,
                Alignment = HorizontalAlignment.Left,
                Text = r.Name,
                TooltipText = RegionTooltip(r),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                ClipText = true,
            };
            button.AddThemeFontSizeOverride("font_size", 13);
            var regionId = r.Id;
            button.Pressed += () => RegionChosen?.Invoke(regionId);
            var row = new HBoxContainer();
            row.AddChild(button);
            var pop = UiTheme.Text(Fmt.People(r.Population), 13, null, UiTheme.TextMuted);
            pop.HorizontalAlignment = HorizontalAlignment.Right;
            row.AddChild(pop);
            _regionList.AddChild(row);
        }
    }

    string CurrencyName(string code) =>
        _data.Currencies.Currencies.FirstOrDefault(c => c.Id == code)?.Name ?? code;

    string CurrencyText(CurrencySnapshot c) => $"{CurrencyName(c.Code)} ({c.Code})";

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
        _facts.AddChild(UiTheme.Text(caption, 13, null, UiTheme.TextMuted));
        var label = UiTheme.Text(value, 14);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.CustomMinimumSize = new Vector2(250, 0);
        if (tooltip != null)
        {
            label.MouseFilter = MouseFilterEnum.Stop;
            label.TooltipText = tooltip;
        }
        _facts.AddChild(label);
    }

    /// <summary>Обновить значения из нового снимка мира.</summary>
    public void Refresh(WorldSnapshot snapshot)
    {
        if (_countryId == null || !snapshot.Countries.TryGetValue(_countryId, out var country))
            return;
        var isPlayer = snapshot.PlayerCountry == _countryId;
        _play.Visible = !isPlayer;
        _playing.Visible = isPlayer;
        _intelligence.Visible = !isPlayer && snapshot.Intelligence != null;

        var region = _regionId is null ? null : _regions.GetValueOrDefault(_regionId);
        _regionBox.GetParent<Control>().Visible = region != null;
        if (region != null)
        {
            _regionTitle.Text = region.Name;
            var capital = string.IsNullOrEmpty(region.Capital) ? "" : $" · {region.Capital}";
            _regionLine.Text = $"{Fmt.People(region.Population)} жителей · " +
                               $"{Fmt.Number(region.AreaKm2, 0)}{Fmt.Nbsp}км²{capital}";
            _regionLine.TooltipText = RegionTooltip(region);
            _regionLine.MouseFilter = MouseFilterEnum.Stop;
            var controller = snapshot.ControllerOf(region.Id, region.Country);
            var owner = snapshot.OwnerOf(region.Id, region.Country);
            _regionControl.Visible = controller != owner || owner != region.Country;
            if (controller != owner)
                _regionControl.Text = "Под контролем: " + _data.Countries.Countries.First(c => c.Id == controller).Name;
            else if (owner != region.Country)
                _regionControl.Text = "Передан по мирному договору: прежде — " + _data.Countries.Countries.First(c => c.Id == region.Country).Name;
        }

        _pyramid.Show(country.Ages);
        _classes.Show(country.Classes);
        ShowDecisions(country, isPlayer, snapshot.Events);
        foreach (var (id, (row, value)) in _rows)
        {
            var def = _data.Indicator(id);
            var stat = country.Stat(id);
            value.Text = stat == null ? "—" : Fmt.Value(def.Format, stat.Value, def.Unit);
            row.TooltipText = Explain.Stat(def, stat);
        }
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
            _decisions.AddChild(Wrapped("Страной управляете вы.", 13, UiTheme.TextSecondary));
            if (isPlayer && events != null)
                ShowEvents(events);
            return;
        }
        var priorities = Wrapped("Приоритеты: " + string.Join(", ", ai.Priorities.Select((w, k) => (w, k)).OrderByDescending(x => x.w)
            .Select(x => $"{PriorityNames[x.k]} {Fmt.Number(x.w * 100, 0)}%")) + ".", 13, UiTheme.TextPrimary);
        priorities.TooltipText = ai.Why.Count > 0 ? "Почему: " + string.Join("; ", ai.Why) + "." : "Обычное правительство без особых пристрастий.";
        priorities.MouseFilter = MouseFilterEnum.Stop;
        _decisions.AddChild(priorities);
        if (ai.Decisions.Count == 0)
            _decisions.AddChild(Wrapped("Решений пока не было.", 12, UiTheme.TextMuted));
        foreach (var d in ai.Decisions)
        {
            var line = Wrapped($"{Fmt.MonthYear(d.Date)} · {d.Text}", 12, UiTheme.TextSecondary);
            line.TooltipText = "Почему: " + d.Why;
            line.MouseFilter = MouseFilterEnum.Stop;
            _decisions.AddChild(line);
            _decisions.AddChild(Wrapped(d.Why, 11, UiTheme.TextMuted));
        }
    }

    /// <summary>Ваши решения по событиям: последствия, которые ещё действуют, и последние события.</summary>
    void ShowEvents(EventsSnapshot events)
    {
        if (events.Active.Count > 0)
        {
            _decisions.AddChild(Wrapped("Действуют последствия ваших решений:", 12, UiTheme.TextPrimary));
            foreach (var a in events.Active)
                _decisions.AddChild(Wrapped($"{a.Title} — {a.Option.ToLowerInvariant()}, до {Fmt.MonthYear(a.Until)}. {string.Join(". ", a.Lines)}.", 11, UiTheme.TextMuted));
        }
        if (events.History.Count > 0)
            _decisions.AddChild(Wrapped("Последние события:", 12, UiTheme.TextPrimary));
        foreach (var e in events.History)
            _decisions.AddChild(Wrapped($"{Fmt.MonthYear(e.Date)} · {e.Title}: {e.Decision.ToLowerInvariant()}", 12, UiTheme.TextSecondary));
    }

    static Label Wrapped(string text, int size, Color color)
    {
        var label = UiTheme.Text(text, size, null, color);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }
}
