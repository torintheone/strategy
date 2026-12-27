using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Экран «Отрасли»: слева общая картина и двадцать отраслей, справа — выбранная: чем занята, что ей нужно (сырьё, детали,
/// электричество), откуда это берётся, чего не хватает, сколько государство на неё тратит и какие в ней компании.
/// </summary>
public partial class IndustryScreen : SheetScreen
{
    public const string Overview = "overview";
    /// <summary>С каких потерь или нехватки (доля) это уже стоит показать красным.</summary>
    const double Notable = 0.005;

    GameData _data = null!;
    VBoxContainer _list = null!;
    VBoxContainer _page = null!;
    ScrollContainer _pageScroll = null!;
    string? _countryId;
    string _open = Overview;
    string _tab = Supplies;
    int? _company;
    string? _shown;
    CountrySnapshot? _country;
    WorldSnapshot? _snapshot;
    Money _money = null!;
    bool _player;
    /// <summary>Первый год партии ещё не кончился: сравнивать рост не с чем.</summary>
    bool _firstYear;

    /// <summary>Страна, отрасль, ступень поддержки (0 — снять).</summary>
    public event Action<string, string, int>? SupportChosen;

    /// <summary>Страна, компания, что поменять (price, hiring, invest) и ступень.</summary>
    public event Action<string, int, string, int>? PolicyChosen;
    /// <summary>Страна, компания, имя директора.</summary>
    public event Action<string, int, string>? DirectorChosen;
    /// <summary>Страна, компания, сделка; заголовок, пояснение и кнопка окна подтверждения.</summary>
    public event Action<string, int, string, string, string, string>? DealRequested;

    public string? CountryId => _countryId;

    public void Setup(GameData data)
    {
        _data = data;
        InitSheet(data, "industry");
        var split = Split();
        split.AddChild(Kit.Scroll(380, 1, out _list));
        split.AddChild(new VSeparator());
        _pageScroll = Kit.Scroll(0, 14, out _page);
        split.AddChild(_pageScroll);
    }

    public void ShowCountry(string countryId, WorldSnapshot snapshot)
    {
        if (_countryId != countryId)
            (_company, _siteRegion, _siteId, _tradeTab, _tradeGood) = (null, null, null, TradeBuy, null);
        _countryId = countryId;
        _shown = null;
        Appear(() => Refresh(snapshot));
    }

    /// <summary>Открыть страницу: overview или отрасль по id.</summary>
    public void Open(string page)
    {
        (_open, _company) = (page, null);
        _pageScroll.ScrollVertical = 0;
        Render();
    }

    public void Refresh(WorldSnapshot snapshot)
    {
        if (_countryId == null || !snapshot.Countries.TryGetValue(_countryId, out var country) || country.Industry is not { } industry)
            return;
        var player = snapshot.PlayerCountry == _countryId;
        // Список компаний в снимке новый и после каждого решения о них, а не только раз в месяц.
        var signature = $"{snapshot.Date:yyyy-MM}|{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(country.Companies)}|{player}|{string.Join(",", industry.Support.Select(s => s.Key + s.Value))}|{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(snapshot.Supply)}|{string.Join(",", (country.Infrastructure?.Projects ?? []).Select(p => $"{p.Id}{p.Done}{p.Ends}"))}";
        if (signature == _shown)
            return;
        // Пока открыт список областей, страницу не перерисовываем: он бы закрылся под курсором.
        if (_shown != null && IsInstanceValid(_regionChoice) && _regionChoice!.GetPopup().Visible)
            return;
        (_shown, _country, _player, _snapshot) = (signature, country, player, snapshot);
        _firstYear = snapshot.Date.Year <= _data.Scenario.StartDate.Year;
        _money = Money.OfUsd(_data, snapshot.ExchangeRates, snapshot.Currencies[country.Id].Code, GameSettings.Currency);
        Info = player ? $"Приоритетных отраслей: {industry.Support.Count} из {_data.IndustryBalance.SupportLimit}"
            : _data.Countries.Countries.First(c => c.Id == _countryId).ShortName + ". Это не ваша страна, можно только смотреть";
        Render();
    }

    void Render()
    {
        if (_country?.Industry is not { } s)
            return;
        var industries = _data.Industries.Industries;
        Kit.Clear(_list);
        _list.AddChild(Kit.ListRow("Общая картина", () => Open(Overview), _open == Overview));
        _list.AddChild(Kit.ListRow("Стройки", () => Open(Sites), _open == Sites, Placed.Count(p => !p.Done) is > 0 and var running ? $"идёт {running}" : ""));
        _list.AddChild(Kit.ListRow("Договоры о поставках", () => Open(Trade), _open == Trade, OwnDeals.Count is > 0 and var signed ? Fmt.Number(signed, 0) : ""));
        _list.AddChild(new HSeparator());
        foreach (var i in Enumerable.Range(0, industries.Count).OrderByDescending(i => s.Share[i]))
        {
            var id = industries[i].Id;
            var row = Kit.ListRow(() => Open(id), _open == id, 7);
            var line = Kit.Row(10);
            row.Body.AddChild(line);
            var text = Kit.Column(0);
            line.AddChild(text);
            text.AddChild(Kit.Line(industries[i].Name, 17, null, UiTheme.Medium));
            var (note, color) = State(s, i);
            text.AddChild(Kit.Line(note, Kit.Note, color));
            line.AddChild(Kit.Value(Percent(s.Share[i]), null, 17));
            row.TooltipText = $"{industries[i].Name}: {Percent(s.Share[i])} ВВП";
            row.PassMouse();
            _list.AddChild(row);
        }
        Kit.Clear(_page);
        var index = industries.ToList().FindIndex(x => x.Id == _open);
        if (_company is { } companyId && Companies.FirstOrDefault(c => c.Id == companyId) is { } company)
            RenderCompany(company);
        else if (_open == Sites)
            RenderSites();
        else if (_open == Trade)
            RenderTrade(s);
        else if (index >= 0)
            RenderIndustry(s, index);
        else
            RenderOverview(s);
    }

    static double Cut(IndustrySnapshot s, int i) => 1 - (1 - s.SupplyCut[i]) * (1 - s.PowerCut[i]) * (1 - s.RoadCut[i]);

    (string Text, Color Color) State(IndustrySnapshot s, int i)
    {
        var id = _data.Industries.Industries[i].Id;
        if (s.Share[i] < 0.0005)
            return ("почти нет в стране", UiTheme.TextMuted);
        if (Cut(s, i) > 0.02)
            return ($"теряет {Percent(Cut(s, i))} выпуска", UiTheme.Critical);
        return s.Support.ContainsKey(id) ? ("приоритетная", UiTheme.Accent) : (People(s.Workers[i]) + " работников", UiTheme.TextMuted);
    }

    void RenderOverview(IndustrySnapshot s)
    {
        var industries = _data.Industries.Industries;
        var goods = _data.Chains.Goods;
        _page.AddChild(Kit.Title("Общая картина"));
        var facts = Kit.Row(28);
        _page.AddChild(facts);
        var makers = Enumerable.Range(0, industries.Count).Where(i => industries[i].Kind is "commodity" or "manufactured").ToList();
        var largest = Enumerable.Range(0, industries.Count).MaxBy(i => s.Share[i]);
        var lost = Enumerable.Range(0, industries.Count).Sum(i => s.Share[i] * Cut(s, i));
        facts.AddChild(Kit.Fact("Крупнейшая отрасль", industries[largest].Name, Percent(s.Share[largest]) + " ВВП"));
        facts.AddChild(Kit.Fact("Заводы, шахты и фермы", Percent(makers.Sum(i => s.Share[i])), $"ВВП, {People(makers.Sum(i => s.Workers[i]))} работников"));
        facts.AddChild(Kit.Fact("Потери выпуска", Percent(lost), lost > Notable ? "не хватает поставок, тока или дорог" : "всего хватает", lost > Notable ? UiTheme.Critical : null));
        _page.AddChild(new HSeparator());
        switch (RenderTabs("Поставки и поддержка", "Крупнейшие компании", "Государственные"))
        {
            case CompanyTab:
                RenderLargest();
                return;
            case StateTab:
                RenderState();
                return;
        }

        _page.AddChild(Kit.Heading("Приоритетные отрасли"));
        if (s.Support.Count == 0)
            _page.AddChild(Kit.Muted(_player ? "Пока нет. Выберите отрасль слева и дайте ей денег из бюджета: за несколько лет в ней появятся новые мощности."
                : "Правительство никого не выделяет."));
        foreach (var (id, level) in s.Support)
        {
            var i = industries.ToList().FindIndex(x => x.Id == id);
            _page.AddChild(Kit.ActionRow(industries[i].Name, $"{Levels[level]} поддержка: {Cost(s, i, level)}", Kit.Push("Открыть", () => Open(id)), UiTheme.Accent));
        }

        _page.AddChild(Kit.Heading("Сырьё и детали: своё и привозное"));
        var grid = Grid();
        _page.AddChild(grid);
        for (var g = 0; g < goods.Count; g++)
            grid.AddChild(GoodRow(s, g, null));
        _page.AddChild(Kit.Muted("Чего страна не делает сама, она покупает за границей. Санкции, блокада или нехватка товара в мире останавливают заводы, которым он нужен. Договор о поставках защищает от этого."));
    }

    static GridContainer Grid()
    {
        var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 44);
        grid.AddThemeConstantOverride("v_separation", 12);
        return grid;
    }

    /// <summary>Товар: сколько своего и сколько ввозят, дорожает ли; справа — хватает ли.</summary>
    Control GoodRow(IndustrySnapshot s, int g, string? need)
    {
        var good = _data.Chains.Goods[g];
        var (own, missing, price) = (s.Own[g], s.Missing[g], s.Price[g] - 1);
        var source = own > 0.995 ? "всё своё" : own < 0.005 ? "всё ввозят" : $"своё {Percent(own, 0)}, остальное ввозят";
        var cost = Math.Abs(price) < 0.03 ? "" : price > 0 ? $", дороже на {Percent(price, 0)}" : $", дешевле на {Percent(-price, 0)}";
        var short_ = missing > Notable;
        if (OwnDeals.Where(d => d.Buyer == _countryId && d.Good == good.Industry).Sum(d => d.Share) is > 0.005 and var covered)
            source += $", по договорам {Percent(covered, 0)}";
        var right = Kit.Value(short_ ? $"не хватает {Percent(missing, 0)}" : "хватает", short_ ? UiTheme.Critical : UiTheme.Good, Kit.Note);
        var row = Kit.ActionRow(good.Name, (need == null ? "" : need + ". ") + Capital(source + cost, need != null), right);
        return Kit.Hint(row, "Цена — в сравнении с началом игры.");
    }

    static string Capital(string text, bool yes) => yes ? char.ToUpper(text[0]) + text[1..] : text;

    void RenderIndustry(IndustrySnapshot s, int i)
    {
        var industry = _data.Industries.Industries[i];
        var chain = _data.Chains.Industries.First(c => c.Industry == industry.Id);
        _page.AddChild(Kit.Title(industry.Name));
        _page.AddChild(Kit.Wrapped("Что делает: " + chain.Makes + ".", 17, UiTheme.TextSecondary));
        var facts = Kit.Row(28);
        _page.AddChild(facts);
        var gdp = _country!.Stat("gdp_usd")?.Value ?? 0;
        facts.AddChild(Kit.Fact("Вклад в экономику", _money.Big(gdp * s.Share[i]), Percent(s.Share[i]) + " ВВП"));
        facts.AddChild(Kit.Fact("Работников", People(s.Workers[i])));
        facts.AddChild(_firstYear ? Kit.Fact("Рост за прошлый год", "—", "будет видно в январе")
            : Kit.Fact("Рост за прошлый год", Fmt.Signed(s.Growth[i] * 100, 1) + "%", "", s.Growth[i] < -0.005 ? UiTheme.Critical : null));
        var cut = Cut(s, i);
        facts.AddChild(Kit.Fact("Потери выпуска", Percent(cut), Reason(s, i), cut > Notable ? UiTheme.Critical : null));
        _page.AddChild(new HSeparator());
        if (RenderTabs("Поставки и поддержка", "Компании") == CompanyTab)
        {
            RenderCompanies(industry);
            return;
        }

        _page.AddChild(Kit.Heading("Что нужно для работы"));
        var grid = Grid();
        _page.AddChild(grid);
        var total = 1 + chain.Needs.Values.Sum();
        var goods = _data.Chains.Goods;
        foreach (var (good, amount) in chain.Needs.OrderByDescending(n => n.Value))
            grid.AddChild(GoodRow(s, goods.ToList().FindIndex(g => g.Industry == good), Percent(amount / total, 0) + " затрат"));
        var intensity = _data.Energy.Intensity.GetValueOrDefault(industry.Id, 1);
        var blackout = s.PowerCut[i] > Notable;
        grid.AddChild(Kit.ActionRow("Электричество", intensity >= 2 ? "Нужно очень много" : intensity >= 1 ? "Нужно много" : "Нужно немного",
            Kit.Value(blackout ? "отключения" : "хватает", blackout ? UiTheme.Critical : UiTheme.Good, Kit.Note)));
        var users = _data.Chains.Industries.Where(c => c.Needs.GetValueOrDefault(industry.Id) >= 0.08).OrderByDescending(c => c.Needs[industry.Id])
            .Select(c => _data.Industries.Industries.First(x => x.Id == c.Industry).Name).ToList();
        if (users.Count > 0)
            _page.AddChild(Kit.Muted("Главные покупатели: " + string.Join(", ", users) + "."));
        RenderSupport(s, i);
    }

    static string Reason(IndustrySnapshot s, int i)
    {
        if (Cut(s, i) <= Notable)
            return "ничто не мешает";
        var worst = Math.Max(s.SupplyCut[i], Math.Max(s.PowerCut[i], s.RoadCut[i]));
        return worst == s.SupplyCut[i] ? "не хватает поставок" : worst == s.PowerCut[i] ? "отключения электричества" : "перегружены дороги и сети";
    }

    static readonly string[] Levels = ["Нет", "Малая", "Средняя", "Большая"];

    string Cost(IndustrySnapshot s, int i, int level) =>
        s.Offers is { } offers ? $"{Fmt.Number(offers[i].Costs[level], 2)}% ВВП в год" : "из бюджета";

    void RenderSupport(IndustrySnapshot s, int i)
    {
        if (!_player || s.Offers is not { } offers)
            return;
        var id = _data.Industries.Industries[i].Id;
        var now = s.Support.GetValueOrDefault(id);
        _page.AddChild(Kit.Heading("Поддержка из бюджета"));
        if (now == 0 && offers[i].WhyNot is { } why)
        {
            _page.AddChild(Kit.Muted("Поддержать нельзя: " + why + "."));
            return;
        }
        var row = Kit.Row(8);
        _page.AddChild(row);
        for (var level = 0; level < offers[i].Costs.Count && level < Levels.Length; level++)
        {
            var chosen = level;
            row.AddChild(Kit.Choice(level == 0 ? Levels[0] : $"{Levels[level]} · {Fmt.Number(offers[i].Costs[level], 2)}% ВВП", now == level, "",
                () => SupportChosen?.Invoke(_countryId!, id, chosen)));
        }
        _page.AddChild(Kit.Muted("Деньги идут на новые цеха и оборудование. Отдача видна через несколько лет, а часть теряется из-за коррупции."));
    }

    static string Percent(double share, int decimals = 1) => Fmt.Number(share * 100, decimals) + "%";
    static string People(double count) => Fmt.People(count, true);
}
