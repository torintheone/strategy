using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Экран «Жизнь людей»: слева — протесты и силовики, классы и группы интересов со словом о настроении, справа — выбранное.
/// У группы — влияние, одобрение и из чего оно сложилось, чем она давит или помогает, и требования с переходом к закону
/// или бюджету.
/// </summary>
public partial class SocietyScreen : SheetScreen
{
    public const string Order = "order";
    public const string Classes = "classes";
    /// <summary>Вклад в одобрение, при котором полоса доходит до края.</summary>
    const double ReasonScale = 20;

    GameData _data = null!;
    VBoxContainer _list = null!;
    VBoxContainer _page = null!;
    ScrollContainer _pageScroll = null!;
    string? _countryId;
    /// <summary>Что открыто справа: order, classes или id группы интересов.</summary>
    string _open = Order;
    CountrySnapshot? _country;
    bool _player;

    public event Action<string, string, string>? LawRequested;
    public event Action<string>? BudgetRequested;
    public event Action<string, int>? ProtestRequested;
    public event Action<string>? ArrestRequested;

    public string? CountryId => _countryId;

    public void Setup(GameData data)
    {
        _data = data;
        InitSheet(data, "society");
        var split = Split();
        split.AddChild(Kit.Scroll(360, 1, out _list));
        split.AddChild(new VSeparator());
        _pageScroll = Kit.Scroll(0, 14, out _page);
        split.AddChild(_pageScroll);
    }

    public void ShowCountry(string countryId, WorldSnapshot snapshot)
    {
        _countryId = countryId;
        _country = null;
        Appear(() => Refresh(snapshot));
    }

    public void Refresh(WorldSnapshot snapshot)
    {
        if (_countryId == null || !snapshot.Countries.TryGetValue(_countryId, out var country))
            return;
        var player = snapshot.PlayerCountry == _countryId;
        if (_country != null && ReferenceEquals(country.Politics, _country.Politics) && ReferenceEquals(country.Classes, _country.Classes) && player == _player)
            return;
        (_country, _player) = (country, player);
        var angry = country.Politics?.Groups?.Count(g => g.Approval < 40) ?? 0;
        Info = !player ? _data.Countries.Countries.First(c => c.Id == _countryId).ShortName + ". Это не ваша страна, можно только смотреть"
            : angry == 0 ? "Все влиятельные группы терпят власть"
            : $"Против власти: {Fmt.Plural(angry, "влиятельная группа", "влиятельные группы", "влиятельных групп")}";
        Render();
    }

    /// <summary>Открыть страницу: order (протесты и силовики), classes или группу интересов по id.</summary>
    public void Open(string page)
    {
        _open = page;
        _pageScroll.ScrollVertical = 0;
        Render();
    }

    void Render()
    {
        if (_country is not { } country)
            return;
        var groups = country.Politics?.Groups ?? [];
        if (_open is not (Order or Classes) && groups.All(g => g.Id != _open))
            _open = Order;
        RenderList(country, groups);
        Kit.Clear(_page);
        if (_open == Order)
            RenderOrder(country);
        else if (_open == Classes)
            RenderClasses(country);
        else
            RenderGroup(_data.InterestGroups.Groups.First(r => r.Id == _open), groups.First(g => g.Id == _open));
    }

    void RenderList(CountrySnapshot country, IReadOnlyList<GroupSnapshot> groups)
    {
        Kit.Clear(_list);
        var protests = country.Politics?.Protests?.Count ?? 0;
        _list.AddChild(Kit.ListRow("Протесты и порядок", () => Open(Order), _open == Order, protests > 0 ? Fmt.Plural(protests, "протест", "протеста", "протестов") : "спокойно",
            protests > 0 ? UiTheme.Critical : UiTheme.TextMuted));
        _list.AddChild(Kit.ListRow("Классы", () => Open(Classes), _open == Classes));
        if (groups.Count == 0)
            return;
        _list.AddChild(new HSeparator());
        var caption = Kit.Row(0);
        caption.AddChild(new Control { CustomMinimumSize = new Vector2(12, 0) });
        caption.AddChild(Kit.Line("Группы интересов, от самой сильной", Kit.Note, UiTheme.TextMuted));
        _list.AddChild(caption);
        foreach (var g in groups.OrderByDescending(g => g.Influence))
            if (_data.InterestGroups.Groups.FirstOrDefault(r => r.Id == g.Id) is { } r)
            {
                var (status, color) = Status(g.Approval);
                _list.AddChild(Kit.ListRow(r.Name, () => Open(r.Id), _open == r.Id, status, color, r.Color));
            }
    }

    /// <summary>Протесты (с кнопкой ответа в своей стране) и силовики: лояльность, репрессии, аресты оппозиции, угрозы власти.</summary>
    void RenderOrder(CountrySnapshot country)
    {
        if (country.Politics is not { } p || _countryId is not { } id)
            return;
        var protests = p.Protests ?? [];
        _page.AddChild(Kit.Title(protests.Count == 0 ? "Протестов нет" : $"Идут протесты: {protests.Count}"));
        if (protests.Count == 0)
            _page.AddChild(Kit.Wrapped("Протест начинается, когда класс зол, радикален и организован. Поводом может стать закон, который ему сильно не нравится.",
                Kit.Body, UiTheme.TextSecondary));
        foreach (var x in protests.OrderByDescending(x => x.Stage))
        {
            Button? answer = null;
            if (_player)
            {
                answer = Kit.Push(x.Answered ? "Уже ответили" : "Ответить", () => ProtestRequested?.Invoke(id, x.Id), 140);
                answer.Disabled = x.Answered;
                answer.TooltipText = x.Answered ? "На протест можно ответить раз в месяц" : "Уступить, договориться, промолчать или разогнать";
            }
            _page.AddChild(Kit.ActionRow($"{_data.Classes.Classes[x.Class].Name}: {x.StageName}",
                $"{x.CauseText}. Около {Fmt.People(x.Participants)} человек, {Fmt.Plural(Math.Max(1, x.Months), "месяц", "месяца", "месяцев")}" +
                (x.Response != null ? $", ответ власти: {ResponseName(x.Response)}" : "") + ".", answer,
                x.Stage >= 3 ? UiTheme.Critical : x.Stage >= 2 ? UiTheme.Accent : null));
        }
        if (p.Security is not { } sec)
            return;
        _page.AddChild(new HSeparator());
        var columns = Kit.Row(44);
        _page.AddChild(columns);
        var left = Kit.Column(6);
        columns.AddChild(left);
        left.AddChild(Kit.Heading("Силовики и порядок"));
        void Bar(string label, double value, bool bad, string hint)
        {
            var meter = new Meter { MouseFilter = MouseFilterEnum.Pass, TooltipText = hint };
            meter.Show(label, value, bad ? UiTheme.Critical : UiTheme.Info);
            left.AddChild(meter);
        }
        const string loyalty = "От того, довольна ли властью группа «Силовики», и от нагрузки: каждый разгон изматывает. Нелояльные хуже разгоняют протесты.";
        Bar("Лояльность полиции", sec.PoliceLoyalty, sec.PoliceLoyalty < 35, loyalty);
        Bar("Лояльность армии", sec.ArmyLoyalty, sec.ArmyLoyalty < 35, loyalty);
        Bar("Беспорядки", p.Unrest, p.Unrest > 30, "Сколько протестов и насколько они сильны.");
        Bar("Репрессии", sec.Repression, sec.Repression > 30, "От разгонов и арестов: бьют по свободам, растят радикализм, со временем забываются.");
        if (_player && p.Party(sec.ArrestTarget) is { } target)
        {
            var arrest = Kit.Push("Аресты оппозиции", () => ArrestRequested?.Invoke(id), critical: true);
            arrest.Disabled = !sec.CanArrest;
            arrest.TooltipText = sec.CanArrest ? $"Задержать лидеров «{target.Name}»" : $"Снова — не раньше {Fmt.Date(sec.NextArrest ?? default)}";
            arrest.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            left.AddChild(arrest);
        }
        var right = Kit.Column(6);
        columns.AddChild(right);
        right.AddChild(Kit.Heading("Что грозит власти"));
        RenderThreats(right, sec);
    }

    /// <summary>Угрозы власти за месяц: что и с какой вероятностью может её сменить без выборов.</summary>
    static void RenderThreats(VBoxContainer box, SecuritySnapshot security)
    {
        if (security.Junta)
            box.AddChild(Kit.Wrapped("У власти военные. " + (security.HandOver is { } d ? $"Обещают вернуть власть гражданским к {Fmt.Date(d)}." : "Сроков передачи власти не называют."), 17));
        var threats = security.Threats is not { } t ? [] : new[]
        {
            ("Вотум недоверия", t.NoConfidence, "Когда у правительства нет большинства или его не любят."),
            ("Импичмент", t.Impeachment, "При скандале или очень низком одобрении."),
            ("Дворцовый переворот", t.PalaceCoup, "Когда недовольны элиты и падает легитимность."),
            ("Военный переворот", t.MilitaryCoup, "Когда армия нелояльна."),
            ("Революция", t.Revolution, "Когда идёт восстание, а армия не готова его подавить."),
        }.Where(x => x.Item2 >= 0.001).ToArray();
        if (threats.Length == 0)
            box.AddChild(Kit.Wrapped("Сейчас ничего: элиты спокойны, армия лояльна, парламент не готовит отставку.", 17, UiTheme.TextSecondary));
        foreach (var (name, chance, hint) in threats)
        {
            var row = Kit.Hint(Kit.Row(), hint);
            row.AddChild(Kit.Line(name, 17));
            row.AddChild(Kit.Value($"{Fmt.Number(chance * 100, chance < 0.01 ? 1 : 0)}% в месяц", chance >= 0.03 ? UiTheme.Critical : UiTheme.Accent, 17));
            box.AddChild(row);
        }
    }

    static string ResponseName(string response) => response switch
    {
        "concede" => "уступки",
        "negotiate" => "переговоры",
        "disperse" => "разгон",
        _ => "молчание",
    };

    void RenderGroup(InterestGroupRecord r, GroupSnapshot g)
    {
        var titles = Kit.Column(2);
        _page.AddChild(titles);
        titles.AddChild(Kit.Title(r.Name));
        titles.AddChild(Kit.Muted($"{r.Description}. Опирается на {Base(r)}."));
        var (status, color) = Status(g.Approval);
        var facts = Kit.Row(36);
        _page.AddChild(facts);
        facts.AddChild(Kit.Fact("Влияние", Fmt.Value("percent", g.Influence * 100), "от силы всех групп"));
        facts.AddChild(Kit.Fact("Отношение к власти", Fmt.Number(g.Approval, 0) + " из 100", status, color));
        var effect = Kit.Column(2, 2);
        effect.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        facts.AddChild(effect);
        var bar = new ApprovalBar { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        bar.Show(g.Approval, color);
        effect.AddChild(bar);
        effect.AddChild(g.Pressure > 0.01 ? Kit.Wrapped("Давит на власть: " + r.Pressure + ".", Kit.Body, UiTheme.Critical)
            : g.Pressure < -0.01 ? Kit.Wrapped("Помогает власти: " + r.Support + ".", Kit.Body, UiTheme.Good)
            : Kit.Muted("Ниже 40 группа давит на власть, выше 60 — помогает."));
        _page.AddChild(new HSeparator());

        var columns = Kit.Row(44);
        _page.AddChild(columns);
        var demands = Kit.Column(10, 3);
        columns.AddChild(demands);
        demands.AddChild(Kit.Heading("Чего хочет"));
        if (g.Demands.Count == 0)
            demands.AddChild(Kit.Wrapped("Требований пока нет, новые появятся в январе.", Kit.Body, UiTheme.TextMuted));
        foreach (var d in g.Demands)
            demands.AddChild(DemandRow(d));
        var why = Kit.Column(4, 2);
        columns.AddChild(why);
        why.AddChild(Kit.Heading("Почему так относится"));
        var parts = new[]
            {
                ("Жизнь её классов", g.FromClasses, "Настроение классов, на которые опирается группа."),
                ("Законы", g.FromLaws, "Принятые после начала игры законы, которые ей нравятся или нет."),
                ("Бюджет", g.FromBudget, "Расходы на важные ей статьи; у финансистов — и дефицит."),
                ("Взгляды власти", g.FromGovernment, "Насколько правящие партии близки ей по взглядам."),
                ("Репрессии", g.FromRepression, "Разгоны и аресты."),
                ("Выполненные требования", g.FromDemands, "Благодарность со временем проходит."),
            }.Where(x => Math.Abs(x.Item2) >= 0.5).ToList();
        foreach (var (name, value, hint) in parts)
            why.AddChild(new MoodRow(name, value, ReasonScale, hint, 200));
        if (parts.Count == 0)
            why.AddChild(Kit.Wrapped("Ничего особенного: группа нейтральна.", Kit.Body, UiTheme.TextMuted));
    }

    Control DemandRow(DemandSnapshot d)
    {
        var note = d.Kind switch
        {
            "spending" => $"Сейчас {Fmt.Number(d.Current * 100, 2)}%",
            "deficit" => $"Сейчас {Fmt.Number(d.Current, 1)}%",
            _ => "",
        };
        Button? button = null;
        if (_player && _countryId is { } id)
            button = Kit.Push(d.Kind == "law" ? "К закону" : "К бюджету", () =>
            {
                if (d.Kind == "law" && d.Variant != null)
                    LawRequested?.Invoke(id, d.Target, d.Variant);
                else
                    BudgetRequested?.Invoke(id);
            }, 120);
        var row = Kit.Row(16);
        var text = Kit.Column(0);
        text.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(text);
        text.AddChild(Kit.Wrapped(Capital(d.Text), 17));
        if (note.Length > 0)
            text.AddChild(Kit.Muted(note));
        if (button != null)
            row.AddChild(button);
        return row;
    }

    /// <summary>На кого опирается группа: её классы и отрасли крупного капитала.</summary>
    string Base(InterestGroupRecord r)
    {
        var parts = r.Classes.OrderByDescending(kv => kv.Value)
            .Select(kv => _data.Classes.Classes.FirstOrDefault(c => c.Id == kv.Key))
            .Where(c => c != null)
            .Select(c => (c!.ShortName ?? c.Name).ToLowerInvariant())
            .ToList();
        if (r.Religious)
            parts = ["верующих всех классов"];
        if (r.Industries is { Count: > 0 } industries)
        {
            var names = industries.Select(i => _data.Industries.Industries.FirstOrDefault(x => x.Id == i)?.Name.ToLowerInvariant()).Where(n => n != null).ToList();
            parts.Add("крупный капитал (" + (names.Count > 3 ? "обрабатывающая промышленность и стройка" : string.Join(", ", names)) + ")");
        }
        return string.Join(", ", parts);
    }

    static (string Text, Color Color) Status(double approval) => approval switch
    {
        < 25 => ("враждебна", UiTheme.Critical),
        < 40 => ("недовольна", UiTheme.Critical),
        < 60 => ("нейтральна", UiTheme.TextSecondary),
        < 75 => ("довольна", UiTheme.Good),
        _ => ("лояльна", UiTheme.Good),
    };

    void RenderClasses(CountrySnapshot country)
    {
        _page.AddChild(Kit.Title("Классы"));
        if (country.Classes is not { Count: > 0 } classes)
            return;
        var records = _data.Classes.Classes;
        var bar = new ClassShareBar { CustomMinimumSize = new Vector2(0, 22) };
        bar.Setup(records.Select(c => UiTheme.Hex(c.Color)).ToArray());
        bar.Show(classes.Select(c => c.Share).ToArray(), records.Select(c => c.Name).ToArray());
        _page.AddChild(bar);
        var grid = new GridContainer { Columns = 6, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 30);
        grid.AddThemeConstantOverride("v_separation", 8);
        _page.AddChild(grid);
        grid.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        foreach (var (text, hint) in new[]
                 {
                     ("Доля людей", ""), ("Доход в год", "На человека"), ("Уровень жизни", "0–100"), ("Настроение", "0–100: ниже 35 класс недоволен"),
                     ("Радикализм", "0–100: чем выше, тем скорее класс выйдет на улицу"),
                 })
            grid.AddChild(Kit.Hint(Kit.Value(text, UiTheme.TextMuted, Kit.Note), hint));
        for (var k = 0; k < records.Count && k < classes.Count; k++)
        {
            var (r, c) = (records[k], classes[k]);
            var name = Kit.Row(10);
            name.AddChild(Kit.Dot(r.Color));
            var label = Kit.Line(r.Name, 17);
            var speakers = _data.InterestGroups.Groups
                .Where(g => g.Classes.GetValueOrDefault(r.Id) >= 0.3 || (r.Id == "capitalists" && g.Industries is { Count: > 0 }))
                .Select(g => g.Name.ToLowerInvariant());
            label.TooltipText = $"{r.Name}\nИнтересы: {string.Join(", ", r.Interests).ToLowerInvariant()}\nВлияние на политику: {Fmt.Value("percent", c.Influence)}\n" +
                                $"Говорят от его имени: {string.Join(", ", speakers)}";
            name.AddChild(label);
            grid.AddChild(name);
            grid.AddChild(Kit.Value(Fmt.Value("percent", c.Share), null, 17));
            grid.AddChild(Kit.Value(Fmt.Value("money", c.Income), null, 17));
            grid.AddChild(Kit.Value(Fmt.Number(c.StandardOfLiving, 0), null, 17));
            grid.AddChild(Kit.Value(Fmt.Number(c.Satisfaction, 0), ClassTable.MoodColor(c.Satisfaction), 17));
            grid.AddChild(Kit.Value(Fmt.Number(c.Radicalism, 0), c.Radicalism >= 30 ? UiTheme.Critical : c.Radicalism >= 15 ? UiTheme.Accent : null, 17));
        }
        _page.AddChild(Kit.Muted("Наведите на класс, чтобы узнать, чего он хочет и кто говорит от его имени."));
    }

    static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    /// <summary>Шкала одобрения 0–100: зоны давления (до 40) и помощи (от 60), отметка — нынешнее одобрение.</summary>
    sealed partial class ApprovalBar : Control
    {
        double _value;
        Color _color;

        public ApprovalBar()
        {
            CustomMinimumSize = new Vector2(80, 24);
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public void Show(double value, Color color)
        {
            (_value, _color) = (value, color);
            QueueRedraw();
        }

        public override void _Draw()
        {
            var y = Size.Y / 2;
            var w = Size.X;
            DrawLine(new Vector2(0, y), new Vector2(w * 0.4f, y), new Color(UiTheme.Critical, 0.3f), 8);
            DrawLine(new Vector2(w * 0.4f, y), new Vector2(w * 0.6f, y), UiTheme.Track, 8);
            DrawLine(new Vector2(w * 0.6f, y), new Vector2(w, y), new Color(UiTheme.Good, 0.3f), 8);
            var x = Math.Clamp((float)_value / 100 * w, 9, w - 9);
            DrawCircle(new Vector2(x, y), 11, UiTheme.Panel);
            DrawCircle(new Vector2(x, y), 9, _color);
        }
    }
}
