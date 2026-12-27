using Godot;
using Politeconomy.Sim.Companies;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>Компании на экране «Отрасли»: крупнейшие в стране, список по отрасли и страница одной компании — на чём она зарабатывает и на что тратит.</summary>
public partial class IndustryScreen
{
    public const string Supplies = "supplies";
    public const string CompanyTab = "companies";
    public const string StateTab = "state";
    const int LargestCount = 15;

    IReadOnlyList<CompanySnapshot> Companies => _country?.Companies ?? [];

    /// <summary>Вкладка страницы: поставки или компании.</summary>
    public void ShowTab(string tab)
    {
        (_tab, _company) = (tab, null);
        _pageScroll.ScrollVertical = 0;
        Render();
    }

    /// <summary>Открыть страницу компании; список слева показывает её отрасль.</summary>
    public void OpenCompany(int id)
    {
        if (Companies.FirstOrDefault(c => c.Id == id) is not { } company)
            return;
        (_open, _tab, _company) = (company.Industry, CompanyTab, id);
        _pageScroll.ScrollVertical = 0;
        Render();
    }

    /// <summary>Ряд вкладок страницы; возвращает открытую. Вкладка государственных компаний — только в общей картине.</summary>
    string RenderTabs(string supplies, string companies, string? state = null)
    {
        var open = _tab == StateTab && state == null ? CompanyTab : _tab;
        var list = new List<(string, string)> { (Supplies, supplies), (CompanyTab, companies) };
        if (state != null)
            list.Add((StateTab, state));
        var tabs = new TabRow(list, open, small: true);
        tabs.Chosen += ShowTab;
        _page.AddChild(tabs);
        return open;
    }

    void RenderLargest()
    {
        var losing = Companies.Count(c => c.Accounts.Profit < 0);
        _page.AddChild(Kit.Muted($"Всего крупных компаний: {Companies.Count}, в убытке: {losing}. Здесь самые большие по продажам, остальные — на страницах отраслей."));
        foreach (var company in Companies.Take(LargestCount))
            _page.AddChild(CompanyRow(company));
    }

    void RenderCompanies(IndustryRecord industry)
    {
        var list = Companies.Where(c => c.Industry == industry.Id).ToList();
        if (list.Count == 0)
        {
            _page.AddChild(Kit.Muted(industry.Kind == "public" ? "Здесь работают государственные учреждения, а не компании: деньги им даёт бюджет."
                : "Крупных компаний в этой отрасли нет, только мелкие предприятия."));
            return;
        }
        foreach (var company in list)
            _page.AddChild(CompanyRow(company));
        var rest = 1 - list.Sum(c => c.Share);
        _page.AddChild(Kit.Muted($"Остальные {Percent(rest, 0)} выпуска отрасли дают мелкие предприятия."));
    }

    CardButton CompanyRow(CompanySnapshot company)
    {
        var row = Kit.ListRow(() => OpenCompany(company.Id), false, 7);
        var line = Kit.Row(16);
        row.Body.AddChild(line);
        var text = Kit.Column(0);
        line.AddChild(text);
        text.AddChild(Kit.Line(company.Name, 17, null, UiTheme.Medium));
        text.AddChild(Kit.Line($"{Upper(BranchName(company))}. {OwnerText(company)}", Kit.Note, UiTheme.TextMuted));
        var money = Kit.Column(0);
        money.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        line.AddChild(money);
        var profit = company.Accounts.Profit;
        money.AddChild(Kit.Value("продажи " + _money.Big(company.Accounts.Sales), null, Kit.Body));
        money.AddChild(Kit.Value((profit < 0 ? "убыток " : "прибыль ") + _money.Big(Math.Abs(profit)), profit < 0 ? UiTheme.Critical : UiTheme.TextMuted, Kit.Note));
        row.TooltipText = "Открыть компанию " + Fmt.Quote(company.Name);
        row.PassMouse();
        return row;
    }

    void RenderCompany(CompanySnapshot company)
    {
        var industry = _data.Industries.Industries.First(i => i.Id == company.Industry);
        var a = company.Accounts;
        var back = Kit.Push("← " + industry.Name, () => ShowTab(CompanyTab));
        back.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _page.AddChild(back);
        _page.AddChild(Kit.Title(Fmt.Quote(company.Name)));
        _page.AddChild(Kit.Wrapped($"{Upper(BranchName(company))}. {OwnerText(company)}.", 17, UiTheme.TextSecondary));
        var facts = Kit.Row(28);
        _page.AddChild(facts);
        facts.AddChild(Kit.Fact("Продажи за год", _money.Big(a.Sales), Change(a.Sales, company.LastSales)));
        facts.AddChild(Kit.Fact(a.Profit < 0 ? "Убыток за год" : "Прибыль за год", _money.Big(Math.Abs(a.Profit)), $"{Percent(Math.Abs(a.Margin))} от продаж", a.Profit < 0 ? UiTheme.Critical : null));
        facts.AddChild(Kit.Fact("Работников", People(a.Workers)));
        facts.AddChild(Kit.Fact("Доля в отрасли", Percent(company.Share)));
        if (company.LossYears > 0)
            _page.AddChild(Kit.Wrapped($"В убытке {Fmt.Plural(company.LossYears, "год", "года", "лет")} подряд."
                + (company.Ownership == Company.State ? "" : " Если так пойдёт и дальше, компания разорится."), Kit.Body, UiTheme.Critical));
        _page.AddChild(new HSeparator());
        if (company.Control is { } control)
        {
            var tabs = new TabRow([(CompanyMoney, "Деньги"), (CompanyControlPage, company.Ownership == Company.State ? "Управление" : "Национализация")], _companyPage, small: true);
            tabs.Chosen += ShowCompanyPage;
            _page.AddChild(tabs);
            if (_companyPage == CompanyControlPage)
            {
                RenderControl(company, control);
                return;
            }
        }

        _page.AddChild(Kit.Heading("Куда уходят деньги от продаж"));
        var grid = Grid();
        _page.AddChild(grid);
        foreach (var (name, note, cost) in new[]
                 {
                     ("Сырьё и детали", Needs(company), a.Materials), ("Зарплаты", "Когда выпуск падает, сокращаются не сразу", a.Wages),
                     ("Электричество", "Дорожает, когда не хватает станций", a.Power), ("Оборудование", "Ремонт и замена", a.Equipment),
                     ("Проценты по кредитам", "Зависят от ключевой ставки", a.Loans), ("Налог на прибыль", "Ставку меняет бюджет", a.Tax),
                 })
            grid.AddChild(Kit.ActionRow(name, note, Kit.Value($"{_money.Big(cost)} · {Percent(a.Sales > 0 ? cost / a.Sales : 0, 0)}")));

        _page.AddChild(Kit.Heading("Что изменилось с начала игры"));
        var changes = Grid();
        _page.AddChild(changes);
        changes.AddChild(PriceRow("Цена товара компании", a.Price, 1));
        changes.AddChild(PriceRow("Цена сырья и деталей", a.InputPrice, -1));
        var (word, color) = company.Efficiency switch
        {
            >= 0.03 => ("хорошее", UiTheme.Good), <= -0.03 => ("слабое", UiTheme.Critical), _ => ("обычное", UiTheme.TextPrimary),
        };
        _page.AddChild(Kit.ActionRow("Управление", "У слабых управленцев те же товары обходятся дороже, и компания уступает место соперникам.", Kit.Value(word, color)));
    }

    /// <summary>Строка о цене; good: 1 — рост цены выгоден компании, −1 — невыгоден.</summary>
    static Control PriceRow(string name, double price, int good)
    {
        var change = Math.Round((price - 1) * 100);
        var text = change == 0 ? "как была" : (change > 0 ? "выше на " : "ниже на ") + Fmt.Number(Math.Abs(change), 0) + "%";
        return Kit.ActionRow(name, "", Kit.Value(text, Math.Abs(change) < 3 ? null : change * good > 0 ? UiTheme.Good : UiTheme.Critical));
    }

    string Needs(CompanySnapshot company)
    {
        var needs = _data.Companies.Branch(company.Industry, company.Branch).Needs ?? _data.Chains.Industries.First(c => c.Industry == company.Industry).Needs;
        return Upper(string.Join(", ", needs.OrderByDescending(n => n.Value).Take(3).Select(n => _data.Chains.Goods.First(g => g.Industry == n.Key).Name.ToLower())));
    }

    string BranchName(CompanySnapshot company) => _data.Companies.Branch(company.Industry, company.Branch).Name;

    string OwnerText(CompanySnapshot company) => company.Ownership switch
    {
        Company.State => "Государственная",
        Company.Family => "Частная, владелец — " + company.Holder,
        Company.Foreign => $"Иностранная ({ShortName(company.Holder)})",
        _ => "Частная, принадлежит акционерам",
    };

    static string Change(double now, double? before) =>
        before is not { } b || b <= 0 ? "" : Fmt.Signed((now / b - 1) * 100, 1) + "% к прошлому году";

    static string Upper(string text) => char.ToUpper(text[0]) + text[1..];
}
