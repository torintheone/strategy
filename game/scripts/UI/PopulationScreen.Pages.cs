using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Society;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>Страницы экрана «Население»: сколько нас, доходы, одна группа населения.</summary>
public partial class PopulationScreen
{
    /// <summary>Вклад в настроение, при котором полоса доходит до края.</summary>
    const double MoodScale = 20;

    void RenderOverview(IReadOnlyList<ClassSnapshot> classes)
    {
        var population = Stat("population");
        var (births, deaths, migration) = (Stat("birth_rate") * population / 1000, Stat("death_rate") * population / 1000, Stat("net_migration_rate") * population / 1000);
        var growth = births - deaths + migration;
        _page.AddChild(Kit.Title($"Нас {Fmt.People(population)}"));
        var facts = Kit.Row(28);
        _page.AddChild(facts);
        facts.AddChild(Fact("За год", (growth >= 0 ? "+" : "") + SignedPeople(growth), growth >= 0 ? "население растёт" : "население сокращается",
            growth >= 0 ? UiTheme.Good : UiTheme.Critical, "Родившиеся минус умершие плюс приехавшие минус уехавшие за последние 12 месяцев."));
        facts.AddChild(Fact("Средний возраст", Fmt.Age((int)Math.Round(Stat("median_age"))), "половина людей моложе", null, _data.Indicator("median_age").Description));
        facts.AddChild(Fact("Живут в среднем", Fmt.Age((int)Math.Round(Stat("life_expectancy"))), LifeBySex(), null, _data.Indicator("life_expectancy").Description));
        facts.AddChild(Fact("Детей на женщину", Fmt.Number(Stat("fertility_rate"), 2), Stat("fertility_rate") >= 2.1 ? "поколения растут" : "меньше 2,1: без приезжих страна убывает", null,
            _data.Indicator("fertility_rate").Description));

        var columns = Kit.Row(44);
        _page.AddChild(columns);
        var left = Kit.Column(8, 1.1f);
        columns.AddChild(left);
        left.AddChild(Kit.Heading("Сколько людей каждого возраста"));
        var pyramid = new AgePyramid { Large = true };
        pyramid.Show(_country.Ages);
        left.AddChild(pyramid);

        var right = Kit.Column(8);
        columns.AddChild(right);
        right.AddChild(Kit.Heading("Что изменилось за год"));
        var most = Math.Max(1, new[] { births, deaths, Math.Abs(migration) }.Max());
        right.AddChild(BarRow("Родились", births / most, UiTheme.Good, "+" + Fmt.People(births), 130, 110));
        right.AddChild(BarRow("Умерли", deaths / most, UiTheme.Critical, SignedPeople(-deaths), 130, 110));
        right.AddChild(BarRow(migration >= 0 ? "Приехали" : "Уехали", Math.Abs(migration) / most, migration >= 0 ? UiTheme.Good : UiTheme.Critical,
            (migration >= 0 ? "+" : "") + SignedPeople(migration), 130, 110));
        right.AddChild(new Control { CustomMinimumSize = new Vector2(0, 6) });
        right.AddChild(Kit.Heading("Дети, взрослые, пожилые"));
        var (children, old) = (Stat("age_0_14_pct"), Stat("age_65_plus_pct"));
        var ages = new SplitBar();
        ages.Show(
        [
            AgePart(children, UiTheme.Palette.Sources[1], "до 15", "Дети до 15 лет"),
            AgePart(100 - children - old, UiTheme.Palette.Sources[0], "15–64", "От 15 до 64 лет"),
            AgePart(old, UiTheme.Palette.Sources[2], "65+", "65 лет и старше"),
        ]);
        right.AddChild(ages);
        if (old > 0)
            right.AddChild(Kit.Muted($"Взрослых на одного пожилого: {Fmt.Number((100 - children - old) / old, 1)}. Чем их меньше, тем тяжелее платить пенсии."));
        right.AddChild(Kit.Heading("Город и село"));
        var urban = Stat("urban_pct");
        var towns = new SplitBar();
        towns.Show([AgePart(urban, UiTheme.Info, "город", "Живут в городах"), AgePart(100 - urban, UiTheme.Good, "село", "Живут в сёлах")]);
        right.AddChild(towns);

        _page.AddChild(Kit.Heading("Из кого состоит страна"));
        var groups = new SplitBar { CustomMinimumSize = new Vector2(80, 40) };
        groups.Show(classes.OrderByDescending(c => c.Size).Select(c =>
        {
            var r = Record(c.Id);
            var name = r.ShortName ?? r.Name;
            return new SplitBar.Part(c.Share, UiTheme.Hex(r.Color), name, $"{r.Name}: {Fmt.People(c.Size)}, {Fmt.Value("percent", c.Share)} населения", c.Id);
        }));
        groups.Chosen += Open;
        _page.AddChild(groups);
        _page.AddChild(Kit.Muted("Щёлкните по группе, чтобы узнать, сколько она получает и чем недовольна."));

        var series = (_country.History?.Series("population") ?? []).Select(p => (Year(p.Year), p.Value)).Append(("сейчас", population)).ToList();
        var chart = Kit.Column(6);
        _page.AddChild(chart);
        Chart(chart, "Как менялось население", series, "people", null, lastIsNow: true);
    }

    static SplitBar.Part AgePart(double percent, Color color, string label, string tooltip)
    {
        var text = Fmt.Number(percent, 0) + "%";
        return new SplitBar.Part(percent, color, $"{label}: {text}", $"{tooltip}: {text}", Short: text);
    }

    static string SignedPeople(double people) => people < 0 ? Fmt.Minus + Fmt.People(-people) : Fmt.People(people);

    string LifeBySex() =>
        _country.Stat("life_expectancy")?.Factors is { Count: >= 2 } f
            ? $"женщины {Fmt.Number(f[0].Value, 0)}, мужчины {Fmt.Number(f[1].Value, 0)}" : "лет";

    void RenderIncomes(IReadOnlyList<ClassSnapshot> classes, IncomeSnapshot incomes)
    {
        var title = Kit.Row(20);
        _page.AddChild(title);
        title.AddChild(Kit.Title("Сколько люди получают"));
        title.AddChild(Currency());
        var (change, color) = YearChange(incomes.Average, incomes.AverageAgo);
        var levels = _data.Classes.Levels;
        var hundred = PeopleText.OfHundred(incomes.Levels);
        var poor = levels.Select((l, i) => l.Poor ? hundred[i] : 0).Sum();
        var ranked = _world!.Countries.Values.Where(c => c.Incomes != null).OrderByDescending(c => c.Incomes!.Average).ToList();
        var facts = Kit.Row(28);
        _page.AddChild(facts);
        facts.AddChild(Fact("Доход на человека в месяц", Monthly(incomes.Average), change, color,
            "Среднее по всем жителям вместе с детьми и стариками, после налогов."));
        facts.AddChild(Fact("Бедных", $"{poor} из 100", poor == 0 ? "почти нет" : "хватает лишь на самое нужное", null, _data.Indicator("poverty_pct").Description));
        facts.AddChild(Fact("Разрыв доходов", "в " + (incomes.Gap < 10 ? Fmt.Number(incomes.Gap, 1) + Fmt.Nbsp + "раза" : Fmt.Plural((long)Math.Round(incomes.Gap), "раз", "раза", "раз")), "10% богатых и 10% бедных", null, _data.Indicator("income_gap").Description));
        facts.AddChild(Fact("Место в мире по доходам", $"{ranked.FindIndex(c => c.Id == _countryId) + 1} из {ranked.Count}", "с поправкой на местные цены", null,
            _data.Indicator("household_income_ppp").Description));

        var columns = Kit.Row(44);
        _page.AddChild(columns);
        var left = Kit.Column(8);
        columns.AddChild(left);
        left.AddChild(Kit.Heading("Если бы в стране жили 100 человек"));
        var colors = LevelColors();
        var figures = new PeopleFigures();
        figures.Show(levels.Select((l, i) => (hundred[i], colors[i], l.Name)).ToList());
        left.AddChild(figures);
        for (var i = 0; i < levels.Count; i++)
        {
            var row = Kit.Row(10);
            row.AddChild(Kit.Dot(colors[i].ToHtml(false)));
            var name = Kit.Line(levels[i].Name, Kit.Body, null, UiTheme.SemiBold);
            (name.CustomMinimumSize, name.SizeFlagsHorizontal) = (new Vector2(104, 0), SizeFlags.Fill);
            row.AddChild(name);
            row.AddChild(Kit.Line(levels[i].Text, Kit.Note, UiTheme.TextSecondary));
            row.AddChild(Kit.Value(hundred[i].ToString(System.Globalization.CultureInfo.InvariantCulture), null, 17, 34));
            left.AddChild(row);
        }

        var right = Kit.Column(2);
        columns.AddChild(right);
        right.AddChild(Kit.Heading("Кто сколько получает в месяц"));
        right.AddChild(Kit.Muted("На каждого человека в семье, после налогов. Щёлкните по группе."));
        var sorted = classes.Where(c => c.Size > 0).OrderByDescending(c => c.Income).ToList();
        // Крупный капитал получает в десятки раз больше остальных: его полоса — с разрывом, чтобы другие было видно.
        var scale = sorted.Count > 1 && sorted[0].Income > sorted[1].Income * 2.5 ? sorted[1].Income * 1.25 : sorted[0].Income;
        foreach (var c in sorted)
        {
            var r = Record(c.Id);
            var row = Kit.ListRow(() => Open(r.Id), false, 3);
            row.Body.AddChild(BarRow(r.ShortName ?? r.Name, c.Income / scale, UiTheme.Info, Monthly(c.Income), 190, 120, r.Color));
            row.TooltipText = $"{r.Name}: {Monthly(c.Income)} в месяц на человека" + (c.Income > scale ? "\nПолоса с разрывом: в масштабе она не поместится" : "");
            row.PassMouse();
            right.AddChild(row);
        }

        var chart = Kit.Column(6);
        _page.AddChild(chart);
        // Прошлые доходы — в нынешних деньгах: рост на графике — это рост того, что можно купить.
        var points = incomes.Years.Select(y => (Year(y.Year), y.Size.Sum() > 0 ? Enumerable.Range(0, y.Size.Length).Sum(k => y.Income[k] * y.Size[k]) / y.Size.Sum() : 0)).ToList();
        IncomeChart(chart, "Как менялся доход на человека", points, incomes.Average);
    }

    Control Currency()
    {
        var picker = new CurrencyPicker(_data) { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        picker.Chosen += () => Kit.Later(() => CurrencyChosen?.Invoke());
        return picker;
    }

    /// <summary>Ступени достатка от бедных к богатым: от красного через серый к синему — различимо и при дальтонизме.</summary>
    static Color[] LevelColors() =>
    [
        UiTheme.Critical, UiTheme.Critical.Lerp(UiTheme.Panel, 0.45f), UiTheme.TextMuted.Lerp(UiTheme.Panel, 0.35f),
        UiTheme.Info.Lerp(UiTheme.Panel, 0.35f), UiTheme.Info,
    ];

    /// <summary>График дохода в месяц по годам, все точки — в нынешних ценах и выбранной валюте.</summary>
    void IncomeChart(VBoxContainer box, string title, IReadOnlyList<(string Year, double Income)> years, double now)
    {
        var points = years.Append(("сейчас", now)).Select(p => (p.Item1, Rounded(p.Item2) * _money.PerUnit)).ToList();
        // В первый месяц игры «сейчас» — это и есть январь.
        if (years.Count < 2)
            points = [];
        Chart(box, title + ", в нынешних ценах", points, "number0", _money.Symbol, lastIsNow: true);
    }

    void RenderClass(ClassRecord r, ClassSnapshot c, IncomeSnapshot incomes)
    {
        var d = c.Details;
        var k = _data.Classes.Classes.ToList().FindIndex(x => x.Id == r.Id);
        var titles = Kit.Column(2);
        _page.AddChild(titles);
        var title = Kit.Row(20);
        title.AddChild(Kit.Title(r.Name));
        title.AddChild(Currency());
        titles.AddChild(title);
        titles.AddChild(Kit.Muted(r.About));

        var facts = Kit.Row(28);
        _page.AddChild(facts);
        facts.AddChild(Fact("Сколько их", Fmt.People(c.Size), $"{Fmt.Value("percent", c.Share)} населения с семьями", null,
            $"Сами — {Fmt.People(d.Heads)}, остальные — дети и неработающие члены семей."));
        var (change, color) = YearChange(c.Income, d.IncomeAgo);
        facts.AddChild(Fact("Доход на человека в месяц", Monthly(c.Income), change, color, "На каждого в семье, после налогов и с помощью родных."));
        facts.AddChild(Fact("Настроение", PeopleText.Mood(c.Satisfaction), $"{Fmt.Number(c.Satisfaction, 0)} из 100, {PeopleText.Radicalism(c.Radicalism)}",
            c.Radicalism >= 30 ? UiTheme.Critical : null, "50 — спокойствие. Ниже 35 люди злятся, а радикальные и организованные выходят на улицу."));
        facts.AddChild(Fact("Влияние на власть", Fmt.Value("percent", c.Influence), c.Influence > c.Share * 1.3 ? "больше, чем их доля" : c.Influence < c.Share * 0.7 ? "меньше, чем их доля" : "по их числу", null,
            "Зависит от численности, денег, организованности и близости к власти. Сумма всех групп — 100%."));

        var columns = Kit.Row(44);
        _page.AddChild(columns);
        var left = Kit.Column(8);
        columns.AddChild(left);
        RenderMoney(left, c, d);
        var right = Kit.Column(6);
        columns.AddChild(right);
        RenderMood(right, d);
        RenderWishes(right, r, k);

        var chart = Kit.Column(6);
        _page.AddChild(chart);
        IncomeChart(chart, "Как менялся доход", incomes.Years.Select(y => (Year(y.Year), y.Income[k])).ToList(), c.Income);
    }

    /// <summary>Откуда деньги, сколько уходит на налоги и на что хватает.</summary>
    static void RenderMoney(VBoxContainer box, ClassSnapshot c, ClassDetails d)
    {
        box.AddChild(Kit.Heading("Откуда деньги"));
        var colors = UiTheme.Palette.Sources;
        var sources = new (string Name, double Value, Color Color)[]
        {
            ("Зарплата и подработки", d.Wages, colors[0]), ("Своё дело, проценты, аренда", d.Profits, colors[1]),
            ("Пенсии и пособия", d.Benefits, colors[2]), ("Помощь родных", Math.Max(0, d.Family), colors[3]),
        };
        var total = sources.Sum(s => s.Value);
        if (total > 0)
        {
            var bar = new SplitBar();
            bar.Show(sources.Select(s => new SplitBar.Part(s.Value, s.Color, Percent(s.Value / total), $"{s.Name}: {Percent(s.Value / total)}")));
            box.AddChild(bar);
            foreach (var s in sources.Where(s => s.Value / total >= 0.005))
            {
                var row = Kit.Row(10);
                row.AddChild(Kit.Dot(s.Color.ToHtml(false)));
                row.AddChild(Kit.Line(s.Name, Kit.Body));
                row.AddChild(Kit.Value(Percent(s.Value / total)));
                box.AddChild(row);
            }
            var help = d.Family < -0.01 * total ? $" Ещё {Fmt.Number(-d.Family / total * 100, 0)} — помощь старикам и безработным родным." : "";
            box.AddChild(Kit.Muted($"Из каждых 100, что приходят в семью, {Fmt.Number(d.Taxes / total * 100, 0)} уходит на налоги, вместе с налогами в ценах.{help}"));
        }
        box.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });
        box.AddChild(Kit.Heading("На что хватает"));
        foreach (var (name, share, hint) in new[]
                 {
                     ("Еда, жильё, одежда", d.Basic, "Самое нужное. Дорожает вместе с мировыми ценами на еду."),
                     ("Врачи, транспорт, учёба детей", d.Everyday, "Обычная жизнь."),
                     ("Отдых, машина, роскошь", d.Prestige, "Всё сверх обычной жизни."),
                 })
            box.AddChild(Kit.Hint(BarRow(name, share, share >= 0.995 ? UiTheme.Good : UiTheme.Info, share >= 0.995 ? "хватает" : Percent(share), 250, 80, track: true), hint));
        box.AddChild(Kit.Muted($"Уровень жизни — {Fmt.Number(c.StandardOfLiving, 0)} из 100, привыкли к {Fmt.Number(c.Expectations, 0)}."));
    }

    static string Percent(double share) => Fmt.Number(share * 100, 0) + "%";

    static void RenderMood(VBoxContainer box, ClassDetails d)
    {
        box.AddChild(Kit.Heading("Почему такое настроение"));
        var causes = PeopleText.Causes.Select((c, i) => (c.Name, c.Hint, Value: d.Mood[i]))
            .Where(c => Math.Abs(c.Value) >= 0.5).OrderByDescending(c => Math.Abs(c.Value)).ToList();
        foreach (var (name, hint, value) in causes)
            box.AddChild(new MoodRow(name, value, MoodScale, hint, 260));
        if (causes.Count == 0)
            box.AddChild(Kit.Wrapped("Ничего особенного: живут как привыкли.", Kit.Body, UiTheme.TextSecondary));
    }

    /// <summary>Что порадует группу: законы с переходом к ним и группы интересов, которые говорят от её имени.</summary>
    void RenderWishes(VBoxContainer box, ClassRecord r, int k)
    {
        box.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });
        box.AddChild(Kit.Heading("Какие законы их обрадуют"));
        var wishes = _country.Laws is { } laws ? PeopleText.Wishes(_data, laws, k, 3) : [];
        if (wishes.Count == 0)
            box.AddChild(Kit.Wrapped("Все законы, которые им нравятся, уже действуют или готовятся.", Kit.Body, UiTheme.TextSecondary));
        foreach (var wish in wishes)
            box.AddChild(Kit.ActionRow(wish.Law.Name, wish.Variant.Name,
                _player && _countryId is { } id ? Kit.Push("К закону", () => LawRequested?.Invoke(id, wish.Law.Id, wish.Variant.Id), 120) : null));
        var speakers = _data.InterestGroups.Groups
            .Where(g => g.Classes.GetValueOrDefault(r.Id) >= 0.3 || (r.Id == "capitalists" && g.Industries is { Count: > 0 }))
            .Where(g => _country.Politics?.Groups?.Any(x => x.Id == g.Id) == true).ToList();
        if (speakers.Count == 0)
            return;
        box.AddChild(Kit.Heading("Кто говорит от их имени"));
        var row = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("h_separation", 8);
        row.AddThemeConstantOverride("v_separation", 8);
        box.AddChild(row);
        foreach (var g in speakers)
            row.AddChild(Kit.Push(g.Name, () => GroupRequested?.Invoke(_countryId!, g.Id)));
    }
}
