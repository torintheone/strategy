using Godot;
using Politeconomy.Sim.Companies;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Что игрок может сделать с компанией: выкупить или забрать частную, а государственной — назначить директора, цены, наём и
/// вложения или продать её. Последствия сделки видны до подтверждения.
/// </summary>
public partial class IndustryScreen
{
    public const string CompanyMoney = "money";
    public const string CompanyControlPage = "control";
    string _companyPage = CompanyMoney;

    /// <summary>Вкладка страницы компании: деньги или управление (у частной — национализация).</summary>
    public void ShowCompanyPage(string page)
    {
        _companyPage = page;
        _pageScroll.ScrollVertical = 0;
        Render();
    }

    /// <summary>Государственные компании страны: сколько их, что они дают бюджету, список.</summary>
    void RenderState()
    {
        var list = Companies.Where(c => c.Ownership == Company.State).ToList();
        if (list.Count == 0)
        {
            _page.AddChild(Kit.Muted("Государственных компаний нет." + (_player ? " Откройте любую компанию, вкладка «Национализация»: её можно выкупить или забрать." : "")));
            return;
        }
        var facts = Kit.Row(28);
        _page.AddChild(facts);
        var profit = list.Sum(c => c.Control?.Net ?? c.Accounts.Profit);
        facts.AddChild(Kit.Fact("Государственных компаний", Fmt.Number(list.Count, 0), $"из {Companies.Count} крупных"));
        facts.AddChild(Kit.Fact("Работников", People(list.Sum(c => c.Accounts.Workers))));
        facts.AddChild(Kit.Fact(profit < 0 ? "Стоят бюджету в год" : "Дают бюджету в год", _money.Big(Math.Abs(profit)), "", profit < 0 ? UiTheme.Critical : null));
        foreach (var company in list)
            _page.AddChild(CompanyRow(company));
    }

    void RenderControl(CompanySnapshot company, CompanyControlSnapshot control)
    {
        if (company.Ownership == Company.State)
        {
            RenderManagement(company, control);
            _page.AddChild(new HSeparator());
            _page.AddChild(Kit.Heading("Продать компанию"));
        }
        else
        {
            _page.AddChild(Kit.Heading("Сделать компанию государственной"));
            _page.AddChild(Kit.Muted("Её прибыль пойдёт в бюджет, а вы сможете назначать директора, цены, наём и вложения. Но государственные компании обычно управляются хуже, особенно при высокой коррупции."));
        }
        foreach (var deal in control.Deals)
            _page.AddChild(DealCard(company, deal));
    }

    void RenderManagement(CompanySnapshot company, CompanyControlSnapshot control)
    {
        _page.AddChild(Kit.ActionRow(control.Net < 0 ? "Стоит бюджету" : "Даёт бюджету", "Прибыль за год после налога и вложений.",
            Kit.Value(_money.Big(Math.Abs(control.Net)), control.Net < 0 ? UiTheme.Critical : UiTheme.Good, 18)));

        _page.AddChild(Kit.Heading("Цены"));
        Choices(company, "price", -1, control.Price, ["Ниже обычных", "Обычные", "Выше обычных"]);
        _page.AddChild(Kit.Muted(control.Price switch
        {
            < 0 => "Люди довольны, покупателей всё больше, но прибыль меньше.",
            > 0 => "Прибыль больше, но люди недовольны, а покупатели понемногу уходят к соперникам.",
            _ => "Низкие цены радуют людей, высокие приносят больше прибыли.",
        }));

        _page.AddChild(Kit.Heading("Работники"));
        Choices(company, "hiring", -1, control.Hiring, ["Сократить", "Сколько нужно", "Нанять больше"]);
        _page.AddChild(Kit.Muted(control.Hiring switch
        {
            < 0 => "Зарплаты обходятся дешевле, но рабочие недовольны, а безработица выше.",
            > 0 => "Безработица ниже, рабочие довольны, но лишние руки съедают прибыль.",
            _ => "Лишние рабочие места снижают безработицу, сокращения поднимают прибыль.",
        }));

        _page.AddChild(Kit.Heading("Вложения в новые мощности"));
        Choices(company, "invest", 0, control.Invest, control.InvestCosts.Select((cost, level) => level == 0 ? "Нет" : _money.Big(cost)).ToArray());
        _page.AddChild(Kit.Muted("Сумма в год, из прибыли компании. Если прибыли не хватит, доплатит бюджет. Компания и вся отрасль будут расти."));

        _page.AddChild(Kit.Heading("Директор"));
        RenderDirector(company, control);
    }

    void Choices(CompanySnapshot company, string kind, int first, int now, IReadOnlyList<string> names)
    {
        var row = Kit.Row(8);
        _page.AddChild(row);
        for (var k = 0; k < names.Count; k++)
        {
            var level = first + k;
            row.AddChild(Kit.Choice(names[k], now == level, "", () => PolicyChosen?.Invoke(_countryId!, company.Id, kind, level)));
        }
    }

    void RenderDirector(CompanySnapshot company, CompanyControlSnapshot control)
    {
        if (control.Director is { } director)
        {
            _page.AddChild(Kit.ActionRow(director.Name, $"{Kind(director).Name}, с {Fmt.Date(director.Since)}. {Qualities(director)}.", null));
            if (control.DirectorFrom is { } from)
            {
                _page.AddChild(Kit.Muted($"Сменить директора можно с {Fmt.Date(from)}."));
                return;
            }
        }
        else
            _page.AddChild(Kit.Muted("Сейчас директора подобрало министерство: работает как все. Вы можете назначить своего."));
        foreach (var candidate in control.Candidates.Where(c => c.Name != control.Director?.Name))
        {
            var name = candidate.Name;
            _page.AddChild(Kit.ActionRow(name, $"{Kind(candidate).Name}. {Qualities(candidate)}.\n{Kind(candidate).Description}",
                Kit.Push("Назначить", () => DirectorChosen?.Invoke(_countryId!, company.Id, name))));
        }
    }

    Politeconomy.Sim.Data.DirectorRecord Kind(Director director) => _data.Companies.Directors.First(d => d.Id == director.Kind);

    static string Qualities(Director d) => $"Умение {Fmt.Number(d.Competence, 0)} из 100, " + d.Corruption switch
    {
        < 30 => "честный человек", < 55 => "честность под вопросом", _ => "может брать взятки",
    };

    // --- Сделки

    static (string Name, string Button, string Text) Words(string action) => action switch
    {
        CompanyControl.Buy => ("Выкупить", "Выкупить", "Владельцы получат полную цену с надбавкой, поэтому обид почти не будет. Деньги — в долг."),
        CompanyControl.Take => ("Забрать без выплаты", "Забрать", "Бесплатно, но бизнес испугается: вырастут ставки по долгу, замедлится рост, пострадает доверие к законам."),
        CompanyControl.SellHome => ("Продать своим", "Продать", "Деньги уменьшат государственный долг. Прибыли компании в бюджете больше не будет."),
        _ => ("Продать за границу", "Продать", "Иностранцы платят больше, но люди недовольны сильнее. Прибыли компании в бюджете больше не будет."),
    };

    Control DealCard(CompanySnapshot company, CompanyDeal deal)
    {
        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        card.AddThemeStyleboxOverride("panel", Kit.CardBox());
        var box = Kit.Column(6);
        card.AddChild(box);
        var (name, button, text) = Words(deal.Action);
        var price = deal.Money == 0 ? "бесплатно" : _money.Big(Math.Abs(deal.Money));
        var push = Kit.Push(button, () => DealRequested?.Invoke(_countryId!, company.Id, deal.Action, $"{name}: {Fmt.Quote(company.Name)}?",
            string.Join("\n\n", new[] { text }.Concat(Consequences(deal))), $"{button} · {price}"));
        push.Disabled = deal.WhyNot != null;
        box.AddChild(Kit.ActionRow($"{name} · {price}", text, push));
        if (deal.WhyNot is { } why)
            box.AddChild(Kit.Wrapped("Сейчас нельзя: " + why + ".", Kit.Note, UiTheme.Critical));
        foreach (var line in Consequences(deal))
            box.AddChild(Kit.Wrapped(line, Kit.Note, UiTheme.TextSecondary));
        return card;
    }

    /// <summary>Последствия сделки по-человечески: кто за, кто против, что скажут другие страны.</summary>
    List<string> Consequences(CompanyDeal deal)
    {
        var lines = new List<string>();
        var classes = _data.Classes.Classes;
        string Classes(Func<double, bool> filter) => string.Join(", ", Enumerable.Range(0, classes.Count).Where(k => filter(deal.Classes[k]))
            .OrderByDescending(k => Math.Abs(deal.Classes[k])).Take(4).Select(k => classes[k].Name.ToLower()));
        string Groups(Func<double, bool> filter) => string.Join(", ", deal.Groups.Where(g => filter(g.Value)).OrderByDescending(g => Math.Abs(g.Value))
            .Select(g => _data.InterestGroups.Groups.First(r => r.Id == g.Key).Name.ToLower()));
        string Parties(IReadOnlyList<string> ids) => string.Join(", ", (_country!.Politics?.Parties ?? []).Where(p => ids.Contains(p.Id)).Select(p => Fmt.Quote(p.Name)));
        void Add(string title, params string[] parts)
        {
            var text = string.Join(", ", parts.Where(p => p.Length > 0));
            if (text.Length > 0)
                lines.Add($"{title}: {text}.");
        }
        Add("Довольны", Classes(v => v >= 0.5), Groups(v => v >= 1));
        Add("Недовольны", Classes(v => v <= -0.5), Groups(v => v <= -1));
        Add("Партии за", Parties(deal.For));
        Add("Партии против", Parties(deal.Against));
        var abroad = deal.Relations.Where(r => Math.Abs(r.Value) >= 1).OrderByDescending(r => Math.Abs(r.Value)).ToList();
        Add("Отношения с другими странами", string.Join(", ", abroad.Take(4).Select(r => $"{ShortName(r.Key)} {Fmt.Signed(r.Value, 0)}")));
        if (deal.Buyer is { } buyer)
            lines.Add($"Покупатель — компания из страны «{ShortName(buyer)}».");
        if (deal.Breaks)
            lines.Add("Договор о защите инвестиций с этой страной будет разорван.");
        return lines;
    }

    string ShortName(string country) => _data.Countries.Countries.First(c => c.Id == country).ShortName;
}
