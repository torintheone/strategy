using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;
using Politeconomy.Sim.Voice;

namespace Politeconomy.Game.UI;

/// <summary>
/// Экран «Ведомства»: слева 18 министерств и служб, справа выбранное на страницах: доклад министра с графиками за 10 лет,
/// деньги и программы, сети и стройки, законы. Из экрана можно перейти к замене министра, к закону и к бюджету.
/// </summary>
public partial class MinistryScreen : SheetScreen
{
    const int ChartYears = 10;
    static Color ChartColor => UiTheme.Info;

    GameData _data = null!;
    Dictionary<string, TraitRecord> _traits = null!;
    VBoxContainer _list = null!;
    Label _postTitle = null!;
    TabRow _pages = null!;
    readonly Dictionary<string, Control> _pageOf = new(StringComparer.Ordinal);
    Portrait _portrait = null!;
    Label _ministerName = null!;
    Label _ministerInfo = null!;
    Button _replace = null!;
    Control _minister = null!;
    VBoxContainer _report = null!;
    (PostRecord Post, CharacterSnapshot? Minister, IReadOnlyList<string> Lines)? _spoken;

    /// <summary>Голос игры: читает доклад по кнопке «Прослушать доклад».</summary>
    public Narrator? Narrator { get; set; }

    /// <summary>Строки доклада, который сейчас на экране (для дымового теста).</summary>
    public IReadOnlyList<string> ReportLines => _spoken?.Lines ?? [];
    readonly List<(Control Card, Label Name, Label Value, LineChart Chart, Label Note)> _charts = new();
    VBoxContainer _budget = null!;
    Button _openBudget = null!;
    VBoxContainer _laws = null!;
    VBoxContainer _programs = null!;
    Label _programsCaption = null!;
    VBoxContainer _energy = null!;
    VBoxContainer _infrastructure = null!;
    Label _infrastructureCaption = null!;
    VBoxContainer _projects = null!;
    Label _projectsCaption = null!;
    string? _countryId;
    string _postId = "";
    CountrySnapshot? _shown;
    bool _shownPlayer;
    (int Year, int Month) _shownMonth;
    WorldSnapshot? _snapshot;

    public event Action<string, string>? ReplaceRequested;
    public event Action<string, string>? LawRequested;
    public event Action? BudgetRequested;
    /// <summary>Включить или выключить программу ведомства (страна, программа).</summary>
    public event Action<string, string>? ProgramToggled;
    /// <summary>Игрок хочет начать стройку: страна, стройка.</summary>
    public event Action<string, string>? ProjectRequested;
    /// <summary>Завод или станция: страна и объект, с которого начать выбор на странице «Стройки».</summary>
    public event Action<string, string>? SitesRequested;

    public string? CountryId => _countryId;

    public void Setup(GameData data)
    {
        _data = data;
        _traits = data.Government.Traits.ToDictionary(t => t.Id);
        _postId = data.Government.Posts[0].Id;
        InitSheet(data, "ministries");
        var split = Split();
        split.AddChild(Kit.Scroll(360, 1, out _list));
        split.AddChild(new VSeparator());
        var detail = Kit.Column(12);
        split.AddChild(detail);
        _postTitle = Kit.Title("");
        detail.AddChild(_postTitle);
        _pages = new TabRow([("report", "Доклад"), ("money", "Деньги и программы"), ("works", "Сети и стройки"), ("laws", "Законы")], "report", small: true);
        _pages.Chosen += ShowPage;
        detail.AddChild(_pages);
        AddPage(detail, "report", BuildReport);
        AddPage(detail, "money", BuildMoney);
        AddPage(detail, "works", BuildWorks);
        AddPage(detail, "laws", column => column.AddChild(_laws = Kit.Column(2)));
        ShowPage("report");
        SelectPost(_postId);
    }

    void AddPage(VBoxContainer detail, string id, Action<VBoxContainer> build)
    {
        var scroll = Kit.Scroll(0, 14, out var content);
        build(content);
        detail.AddChild(scroll);
        _pageOf[id] = scroll;
    }

    /// <summary>Открыть страницу ведомства: report, money, works (энергия, инфраструктура, стройки), laws.</summary>
    public void ShowPage(string page)
    {
        _pages.Active = page;
        foreach (var (id, control) in _pageOf)
            control.Visible = id == page;
    }

    void BuildReport(VBoxContainer page)
    {
        var columns = Kit.Row(28);
        page.AddChild(columns);
        var left = Kit.Column(14, 2);
        columns.AddChild(left);
        var minister = Kit.Row(16);
        left.AddChild(minister);
        _minister = minister;
        _portrait = new Portrait { CustomMinimumSize = new Vector2(84, 108), SizeFlagsVertical = SizeFlags.ShrinkBegin };
        minister.AddChild(_portrait);
        var about = Kit.Column(4);
        about.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        minister.AddChild(about);
        about.AddChild(_ministerName = Kit.Wrapped("", 19, null, UiTheme.SemiBold));
        about.AddChild(_ministerInfo = Kit.Muted(""));
        _replace = Kit.Push("Сменить министра", () =>
        {
            if (_countryId != null)
                ReplaceRequested?.Invoke(_countryId, _postId);
        });
        _replace.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        about.AddChild(_replace);
        left.AddChild(_report = Kit.Column(8));
        var listen = Kit.Push("Прослушать доклад", () =>
        {
            if (_spoken is { } report)
                Narrator?.Say(this, Narration.Report(report.Post, report.Minister, report.Lines, _data.VoiceBalance), report.Minister?.Female, force: true, role: VoiceSpeakers.Minister);
        });
        listen.TooltipText = "Министр прочтёт доклад вслух.";
        listen.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        left.AddChild(listen);

        var right = Kit.Column(8, 3);
        columns.AddChild(right);
        right.AddChild(Kit.Heading($"Показатели за {ChartYears} лет"));
        var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 12);
        grid.AddThemeConstantOverride("v_separation", 12);
        right.AddChild(grid);
        var most = _data.Government.Posts.Max(p => p.Stats?.Count ?? 0);
        for (var i = 0; i < most; i++)
            grid.AddChild(BuildChartCard());
    }

    void BuildMoney(VBoxContainer page)
    {
        var header = Kit.Row(12);
        page.AddChild(header);
        var caption = Kit.Heading("Сколько тратит ведомство");
        caption.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        header.AddChild(caption);
        _openBudget = Kit.Push("Изменить в бюджете", () => BudgetRequested?.Invoke());
        header.AddChild(_openBudget);
        page.AddChild(_budget = Kit.Column(6));
        page.AddChild(_programsCaption = Kit.Heading("Программы"));
        page.AddChild(_programs = Kit.Column(12));
    }

    void BuildWorks(VBoxContainer page)
    {
        page.AddChild(_energy = Kit.Column(10));
        page.AddChild(_infrastructureCaption = Kit.Heading("Инфраструктура"));
        page.AddChild(_infrastructure = Kit.Column(8));
        page.AddChild(_projectsCaption = Kit.Heading("Стройки"));
        page.AddChild(_projects = Kit.Column(12));
    }

    Control BuildChartCard()
    {
        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Pass };
        card.AddThemeStyleboxOverride("panel", Kit.CardBox(16, 10));
        var column = Kit.Column(4);
        card.AddChild(column);
        var top = Kit.Row(8);
        column.AddChild(top);
        var name = Kit.Line("", Kit.Body, UiTheme.TextSecondary);
        top.AddChild(name);
        var value = Kit.Value("", null, 20);
        top.AddChild(value);
        var chart = new LineChart { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        column.AddChild(chart);
        var note = Kit.Muted("");
        column.AddChild(note);
        _charts.Add((card, name, value, chart, note));
        return card;
    }

    public void ShowCountry(string countryId, WorldSnapshot snapshot)
    {
        _countryId = countryId;
        _shown = null;
        Appear(() => Refresh(snapshot));
    }

    /// <summary>Открыть инфраструктуру и стройки ведомства.</summary>
    public void ScrollToInfrastructure() => ShowPage("works");

    /// <summary>Выбрать ведомство: из списка, с других экранов, для скриншотов.</summary>
    public void SelectPost(string postId)
    {
        _postId = postId;
        RenderList();
        if (_shown != null && _snapshot != null)
            Render(_shown, _snapshot, _shownPlayer);
    }

    void RenderList()
    {
        Kit.Clear(_list);
        foreach (var post in _data.Government.Posts)
            _list.AddChild(Kit.ListRow(post.Ministry, () => SelectPost(post.Id), post.Id == _postId));
    }

    /// <summary>Сменилась валюта сумм.</summary>
    public void RefreshCurrency()
    {
        if (_shown != null && _snapshot != null)
            Render(_shown, _snapshot, _shownPlayer);
    }

    /// <summary>Перерисовка — при смене месяца (показатели считаются помесячно), состава правительства или законов.</summary>
    public void Refresh(WorldSnapshot snapshot)
    {
        if (_countryId == null || !snapshot.Countries.TryGetValue(_countryId, out var country))
            return;
        var player = snapshot.PlayerCountry == _countryId;
        var month = (snapshot.Date.Year, snapshot.Date.Month);
        if (_shown != null && month == _shownMonth && player == _shownPlayer && ReferenceEquals(country.Government, _shown.Government)
            && ReferenceEquals(country.Laws, _shown.Laws) && ReferenceEquals(country.History, _shown.History)
            && (country.Programs ?? []).SequenceEqual(_shown.Programs ?? [])
            && country.Energy?.Shortage == _shown.Energy?.Shortage && country.Energy?.Available == _shown.Energy?.Available
            && country.Infrastructure?.Projects.Count == _shown.Infrastructure?.Projects.Count)
            return;
        (_shown, _shownPlayer, _shownMonth, _snapshot) = (country, player, month, snapshot);
        Info = player ? $"Доклады на {Fmt.Date(snapshot.Date)}"
            : _data.Countries.Countries.First(c => c.Id == _countryId).ShortName + ". Это не ваша страна, можно только смотреть";
        Render(country, snapshot, player);
    }

    void Render(CountrySnapshot country, WorldSnapshot snapshot, bool player)
    {
        var post = _data.Government.Posts.First(p => p.Id == _postId);
        Kit.SetLine(_postTitle, post.Ministry);
        var minister = country.Government?.Minister(_postId);
        _minister.Visible = minister != null;
        if (minister != null)
        {
            _portrait.Show(country.Id, country.System, post.Id, minister);
            _ministerName.Text = minister.Name;
            var (verdict, _) = MinisterCard.Verdict(minister);
            _ministerInfo.Text = $"{post.Name}, {verdict}";
            _minister.TooltipText = string.Join('\n', GovernmentScreen.Qualities(minister).Select(q => $"{q.Label}: {Fmt.Number(q.Value, 0)}")
                .Concat(minister.Traits.Where(_traits.ContainsKey).Select(t => $"{_traits[t].Name}: {_traits[t].Description}")));
        }
        _replace.Visible = player && minister != null;

        Kit.Clear(_report);
        var lines = MinistryReport.Lines(_data, post, country, snapshot, minister);
        _spoken = (post, minister, lines);
        foreach (var line in lines)
            _report.AddChild(Kit.Wrapped(line, 17));

        RenderCharts(post, country, snapshot.Date);
        RenderEnergy(post, country);
        RenderInfrastructure(post, country);
        RenderProjects(post, country, snapshot.Date, player);
        RenderBudget(post, country, player);
        RenderPrograms(post, country, player);
        RenderLaws(post, country);
        _pages.SetVisible("works", _energy.Visible || _infrastructure.Visible || _projects.Visible);
        if (!_pages.Has(_pages.Active))
            ShowPage("report");
    }

    void RenderCharts(PostRecord post, CountrySnapshot country, DateOnly date)
    {
        var stats = post.Stats ?? [];
        for (var i = 0; i < _charts.Count; i++)
        {
            var (card, name, value, chart, note) = _charts[i];
            card.Visible = i < stats.Count;
            if (i >= stats.Count)
                continue;
            var def = _data.Indicator(stats[i]);
            name.Text = def.Name;
            name.TooltipText = def.Description;
            var now = country.Stat(def.Id)?.Value ?? double.NaN;
            value.Text = Fmt.Value(def.Format, now, def.Unit);
            var series = (country.History?.Series(def.Id) ?? []).Where(p => p.Year > date.Year - 1 - ChartYears).ToList();
            var points = series.Select(p => (p.Year.ToString(System.Globalization.CultureInfo.InvariantCulture), p.Value)).ToList();
            if (double.IsFinite(now))
                points.Add(("сейчас", now));
            // Одна точка — не график: пока нет прошлых лет, вместо него строка.
            chart.Visible = series.Count > 0;
            note.Visible = series.Count == 0;
            note.Text = "График появится через год игры.";
            if (chart.Visible)
                chart.Show(points, def.Format, def.Unit, ChartColor, lastIsNow: double.IsFinite(now));
        }
    }

    /// <summary>Энергосистема (министерство энергетики): спрос и выработка, нехватка, станции по типам — мощность, стройка, выработка.</summary>
    void RenderEnergy(PostRecord post, CountrySnapshot country)
    {
        Kit.Clear(_energy);
        var energy = post.Id == "energy" ? country.Energy : null;
        _energy.Visible = energy != null;
        if (energy == null)
            return;
        var reserve = energy.Need > 0 ? (energy.Available / energy.Need - 1) * 100 : 0;
        if (energy.Shortage > 0.001)
            _energy.AddChild(Kit.Wrapped($"Не хватает {Fmt.Value("percent", energy.Shortage * 100)} электричества: веерные отключения режут выпуск заводов и злят людей.",
                17, UiTheme.Critical, UiTheme.SemiBold));
        var facts = Kit.Row(24);
        _energy.AddChild(facts);
        facts.AddChild(Kit.Fact("Нужно в год", Fmt.Number(energy.Demand, 1) + " ТВт·ч"));
        facts.AddChild(Kit.Fact("Могут выработать", Fmt.Number(energy.Available, 1) + " ТВт·ч", "запас " + Fmt.Value("percent_signed", reserve)));
        facts.AddChild(energy.Imports < -0.05
            ? Kit.Fact("Продаём соседям", Fmt.Number(-energy.Imports, 1) + " ТВт·ч")
            : Kit.Fact("Покупаем у соседей", energy.Imports > 0.05 ? Fmt.Number(energy.Imports, 1) + " ТВт·ч" : "нет"));
        facts.AddChild(Kit.Fact("Денег на стройку", Fmt.Value("percent", energy.Funding * 100), "от обычного"));
        var grid = Table("Станции", "Мощность", "Строится", "Доля выработки");
        foreach (var p in energy.Plants)
        {
            Cell(grid, p.Name);
            Cell(grid, $"{Fmt.Number(p.Capacity, p.Capacity < 10 ? 1 : 0)} ГВт", true);
            Cell(grid, p.Building >= 0.05 ? $"{Fmt.Number(p.Building, p.Building < 10 ? 1 : 0)} ГВт" : "—", true);
            Cell(grid, Fmt.Value("percent", p.Share), true);
        }
        _energy.AddChild(grid);
    }

    static GridContainer Table(params string[] headers)
    {
        var grid = new GridContainer { Columns = headers.Length, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 32);
        grid.AddThemeConstantOverride("v_separation", 6);
        for (var i = 0; i < headers.Length; i++)
            grid.AddChild(i == 0 ? Kit.Line(headers[i], Kit.Note, UiTheme.TextMuted) : Kit.Value(headers[i], UiTheme.TextMuted, Kit.Note));
        return grid;
    }

    static void Cell(GridContainer grid, string text, bool number = false, Color? color = null) =>
        grid.AddChild(number ? Kit.Value(text, color, 17) : Kit.Line(text, 17));

    /// <summary>Инфраструктура ведомства: загрузка (нагрузка к тому, что выдерживает), состояние, что строится.</summary>
    void RenderInfrastructure(PostRecord post, CountrySnapshot country)
    {
        Kit.Clear(_infrastructure);
        var types = country.Infrastructure?.Types.Where(t => t.Post == post.Id).ToList() ?? [];
        _infrastructureCaption.Visible = _infrastructure.Visible = types.Count > 0;
        if (types.Count == 0)
            return;
        var grid = Table("Вид", "Загрузка", "Состояние", "Строится");
        foreach (var t in types)
        {
            Cell(grid, t.Name);
            if (!t.Applies)
            {
                Cell(grid, "нет выхода к морю", true, UiTheme.TextMuted);
                Cell(grid, "", true);
                Cell(grid, "", true);
                continue;
            }
            Cell(grid, Fmt.Value("percent", t.Load), true, t.Load > 100 ? UiTheme.Critical : null);
            Cell(grid, Fmt.Value("percent", t.Condition), true, t.Condition < 50 ? UiTheme.Critical : null);
            Cell(grid, t.Building >= 0.5 ? "+" + Fmt.Value("percent", t.Building) : "—", true);
        }
        _infrastructure.AddChild(grid);
        _infrastructure.AddChild(Kit.Muted("Загрузка больше 100% — перегрузка: отрасли теряют выпуск. Без денег на обслуживание состояние падает."));
    }

    /// <summary>Стройки ведомства: идущие (сколько готово, до какого срока, как платят) и те, что можно начать (у своей страны).</summary>
    void RenderProjects(PostRecord post, CountrySnapshot country, DateOnly date, bool player)
    {
        Kit.Clear(_projects);
        var running = country.Infrastructure?.Projects.Where(p => p.Post == post.Id && (!p.Done || p.Concession > date)).ToList() ?? [];
        var offers = player ? country.Infrastructure?.Offers?.Where(o => o.Post == post.Id).ToList() ?? [] : [];
        _projectsCaption.Visible = _projects.Visible = running.Count > 0 || offers.Count > 0;
        foreach (var p in running)
        {
            var how = p.Financing switch
            {
                "loan" => "в кредит: " + (_data.Countries.Countries.FirstOrDefault(c => c.Id == p.Lender)?.Name ?? p.Lender),
                "ppp" => p.Industry != null ? "частный инвестор" : "концессия",
                _ => "из бюджета",
            };
            var state = p.Done
                ? $"Построено; люди платят за пользование до {Fmt.Date(p.Concession!.Value)}"
                : $"Срок — {Fmt.Date(p.Ends)}";
            var name = p.Region is { } region ? $"{p.Name}, {_data.Regions.Regions.First(r => r.Id == region).Name}" : p.Name;
            _projects.AddChild(Kit.ActionRow(name, $"{state}; {how}, {Fmt.Number(p.Cost, 2)}% ВВП.",
                Kit.Value(p.Done ? "построено" : "готово " + Fmt.Value("percent", p.Progress(date) * 100), UiTheme.Good)));
        }
        if (offers.FirstOrDefault(o => o.Placed) is { } site)
            _projects.AddChild(Kit.ActionRow(post.Id == "energy" ? "Новая электростанция" : "Новый завод или шахта",
                "Выберите область, размер и как платить. Готовый объект появится на карте.", Kit.Push("Выбрать", () =>
                {
                    if (_countryId != null)
                        SitesRequested?.Invoke(_countryId, site.Id);
                }, 120)));
        foreach (var o in offers.Where(o => !o.Placed).OrderBy(o => o.Unavailable != null))
            _projects.AddChild(o.Unavailable is { } why
                ? Kit.ActionRow(o.Name, why, null, UiTheme.TextMuted)
                : Kit.ActionRow(o.Name, $"{o.Effect}. {Fmt.Number(o.Cost, 2)}% ВВП, {Fmt.Plural(o.Months, "месяц", "месяца", "месяцев")}.", Kit.Push("Начать", () =>
                {
                    if (_countryId != null)
                        ProjectRequested?.Invoke(_countryId, o.Id);
                }, 120)));
    }

    void RenderBudget(PostRecord post, CountrySnapshot country, bool player)
    {
        Kit.Clear(_budget);
        _openBudget.Visible = player;
        var items = _data.Budget.Spending;
        if (post.Spending.Count == 0)
        {
            _budget.AddChild(Kit.Wrapped(post.Finance ? "У ведомства нет своей статьи расходов: оно готовит весь бюджет страны."
                : post.Id == "central_bank" ? "Центробанк живёт на свои доходы и денег из бюджета не получает."
                : "У ведомства нет своей статьи расходов: его содержание входит в общие расходы на управление.", Kit.Body, UiTheme.TextSecondary));
            return;
        }
        var total = country.Spending?.Sum() ?? 0;
        var money = Money.OfUsd(_data, _snapshot!.ExchangeRates, _snapshot.Currencies[country.Id].Code, GameSettings.Currency);
        foreach (var id in post.Spending)
        {
            var k = Enumerable.Range(0, items.Count).First(i => items[i].Id == id);
            var share = country.Spending is { } s && k < s.Count ? s[k] : double.NaN;
            var ofTotal = total > 0 && double.IsFinite(share) ? $"{Fmt.Value("percent", share / total * 100)} всех расходов, " : "";
            var sum = double.IsFinite(share) && country.Stat("gdp_usd") is { } gdp ? money.Big(gdp.Value * share) + " в год" : "";
            _budget.AddChild(Kit.ActionRow(items[k].Name, ofTotal + Fmt.Value("percent_gdp", share * 100), Kit.Value(sum, null, 20)));
        }
    }

    /// <summary>Программы ведомства: включаются сразу, без парламента; цена — из бюджета ведомства.</summary>
    void RenderPrograms(PostRecord post, CountrySnapshot country, bool player)
    {
        Kit.Clear(_programs);
        var programs = _data.Programs.Programs.Where(p => p.Post == post.Id).ToList();
        _programsCaption.Visible = _programs.Visible = programs.Count > 0;
        var active = country.Programs ?? [];
        foreach (var p in programs)
        {
            var on = active.Contains(p.Id);
            var right = Kit.Row(14);
            right.AddChild(Kit.Value(on ? "работает" : "не работает", on ? UiTheme.Good : UiTheme.TextMuted));
            if (player)
                right.AddChild(Kit.Push(on ? "Закрыть" : "Запустить", () =>
                {
                    if (_countryId != null)
                        ProgramToggled?.Invoke(_countryId, p.Id);
                }, 120));
            right.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            _programs.AddChild(Kit.ActionRow(p.Name, $"{p.Description} {Fmt.Number(p.Cost, 2)}% ВВП в год.", right));
        }
    }

    void RenderLaws(PostRecord post, CountrySnapshot country)
    {
        Kit.Clear(_laws);
        var laws = _data.Laws.Laws.Where(l => l.Post == post.Id).ToList();
        if (laws.Count == 0 || country.Laws is not { } state)
        {
            _laws.AddChild(Kit.Wrapped("Ведомство не готовит законов: их вносят другие министерства.", Kit.Body, UiTheme.TextSecondary));
            return;
        }
        foreach (var law in laws)
        {
            var status = state.BillFor(law.Id) != null ? "готовится"
                : state.Transitions.TryGetValue(law.Id, out var progress) ? $"вводится {Math.Round(progress * 100)}%"
                : state.Current[law.Id] != state.Start[law.Id] ? "изменён" : "";
            var row = Kit.ListRow(() =>
            {
                if (_countryId != null)
                    LawRequested?.Invoke(_countryId, law.Id);
            }, false);
            var line = Kit.Row(16);
            row.Body.AddChild(line);
            line.AddChild(Kit.Line(law.Name, 17, null, UiTheme.Medium));
            line.AddChild(Kit.Value(status, UiTheme.Accent));
            line.AddChild(Kit.Value(law.Variant(state.Current[law.Id]).Name.ToLowerInvariant(), UiTheme.TextSecondary, 17));
            line.AddChild(new GlyphIcon("right", UiTheme.TextMuted, 20));
            row.TooltipText = "Открыть закон";
            row.PassMouse();
            _laws.AddChild(row);
        }
    }
}
