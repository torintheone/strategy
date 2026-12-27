using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Intelligence;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Экран «Разведка» (R): панель справа, карта слева — в режиме «Сети разведки». Вкладки «Страна», «Сети», «Служба», «Министры». Служба и директор, деньги и упор, выбранная
/// страна (сеть, приоритет, сбор сведений, тайные операции, досье), наши сети, проверка своих министров, раскрытые чужие агенты.
/// </summary>
public partial class IntelligenceScreen : SidePanel
{
    static Color Good => UiTheme.Good;

    GameData _data = null!;
    string? _shown;
    IntelligenceSnapshot? _snapshot;
    /// <summary>Раскрытая операция: остальные — одной строкой.</summary>
    string? _operation;
    /// <summary>Что игрок выбрал в списках операций (вид:страна → вариант): выбор не сбрасывается, когда экран перерисовывается.</summary>
    readonly Dictionary<string, string> _choices = new(StringComparer.Ordinal);

    /// <summary>
    /// Решение: funding:уровень, focus:упор, priority:страна:on|off, collect:страна, vet:пост, covert:страна:операция:вариант, cancel:страна:операция; director — открыть
    /// правительство; show:страна — показать на карте.
    /// </summary>
    public event Action<string>? Command;

    /// <summary>Страна, выбранная на карте или в списке: её сеть и досье — вверху экрана.</summary>
    public string? Target { get; private set; }

    public void Setup(GameData data)
    {
        _data = data;
        InitPanel([("target", "Страна"), ("networks", "Сети"), ("service", "Служба"), ("ministers", "Министры")], "networks");
    }

    public void Open(WorldSnapshot snapshot, string? target)
    {
        Visible = true;
        Select(target, snapshot);
        AnimateIn(new Vector2(Size.X, 0));
    }

    /// <summary>Выбрать страну (null — ни одной): экран прокручивается к ней.</summary>
    public void Select(string? target, WorldSnapshot snapshot)
    {
        Target = target != null && snapshot.Intelligence?.Targets.ContainsKey(target) == true ? target : null;
        _shown = null;
        Tabs.Active = Target != null ? "target" : "networks";
        ScrollToTop();
        Refresh(snapshot);
    }

    public void Refresh(WorldSnapshot snapshot)
    {
        if (snapshot.Intelligence is not { } s)
            return;
        var state = new HashCode();
        state.Add(s.Country);
        state.Add(Target);
        state.Add(s.Funding);
        state.Add(s.Focus);
        state.Add(s.Slots);
        state.Add(Math.Round(s.Service));
        state.Add(Math.Round(s.Counter));
        state.Add(s.Director?.Id);
        state.Add(s.Director is { } d ? Math.Round(d.Loyalty) : 0);
        state.Add(s.Caught.Count);
        state.Add(s.CovertSlots);
        state.Add(s.Pretexts.Count);
        foreach (var o in s.Operations)
        {
            state.Add(o.Kind);
            state.Add(o.Target);
            state.Add(o.Until);
        }
        if (Target != null && s.Targets.TryGetValue(Target, out var chosen))
        {
            state.Add(chosen.Mole?.Person);
            foreach (var o in chosen.Covert)
            {
                state.Add(o.Can);
                state.Add(Math.Round(o.Risk * 100));
                state.Add(o.Choices.Count);
                state.Add(o.Choices.Count > 0 ? Math.Round(o.Choices[0].Success * 100) : 0);
            }
        }
        foreach (var t in s.Targets.Values)
            if (t.Network > 0 || t.Priority || t.Id == Target)
            {
                state.Add(t.Id);
                state.Add(Math.Round(t.Network));
                state.Add(t.Priority);
                state.Add(t.CollectUntil);
                state.Add(t.CanCollect);
                state.Add(t.Dossier?.Date);
                state.Add(t.Stale);
            }
        foreach (var m in s.Ministers)
        {
            state.Add(m.Name);
            state.Add(m.CanCheck);
            state.Add(m.Until);
            state.Add(m.Check?.Date);
        }
        var signature = $"{snapshot.Date:yyyy-MM}|{state.ToHashCode()}";
        if (signature == _shown)
            return;
        (_shown, _snapshot) = (signature, s);
        Render(s);
    }

    protected override void Redraw()
    {
        if (_snapshot != null)
            Render(_snapshot);
    }

    void Render(IntelligenceSnapshot s)
    {
        Kit.Clear(Content);
        SetHeader("Разведка", "Чем ярче страна на карте, тем больше у нас там агентов. Щёлкните страну, чтобы открыть её.");
        switch (Tabs.Active)
        {
            case "target":
                if (Target != null && s.Targets.TryGetValue(Target, out var target))
                    RenderTarget(s, target);
                else
                    Content.AddChild(Kit.Wrapped("Страна не выбрана. Щёлкните её на карте или откройте на вкладке «Сети».", 17, UiTheme.TextSecondary));
                break;
            case "service":
                RenderService(s);
                RenderCaught(s);
                break;
            case "ministers":
                RenderMinisters(s);
                break;
            default:
                RenderRunning(s);
                RenderNetworks(s);
                break;
        }
    }

    void RenderTarget(IntelligenceSnapshot s, IntelTargetSnapshot t)
    {
        var b = _data.IntelligenceBalance;
        Section(CountryName(t.Id));
        AddMeter("Наши агенты", t.Network, UiTheme.Accent);
        var full = !t.Priority && s.Priorities >= s.Slots;
        ActionRow(t.Priority ? "Сеть растёт" : "Сеть не растёт",
            t.Priority ? "Служба вербует здесь агентов."
            : full ? $"Все приоритеты заняты ({s.Priorities} из {s.Slots}): снимите с другой страны или усильте службу."
            : $"Сделайте страну приоритетной. Занято приоритетов: {s.Priorities} из {s.Slots}.",
            t.Priority ? "Снять" : full ? null : "В приоритет", $"priority:{t.Id}:{(t.Priority ? "off" : "on")}", good: t.Priority);

        Section("Досье");
        if (t.CollectUntil is { } until)
            ActionRow("Агенты собирают сведения", $"Будет готово к {Fmt.MonthYear(until)}.", null, null, good: true);
        else
            ActionRow(t.Dossier == null ? "Собрать сведения" : "Обновить досье", t.CanCollect
                    ? $"{Fmt.Plural(t.Months, "месяц", "месяца", "месяцев")}, поймают с вероятностью {Fmt.Number(t.Risk * 100, 0)}%: тогда отношения −{Fmt.Number(b.ExposeRelations, 0)}."
                    : t.Reason,
                t.CanCollect ? "Начать" : null, "collect:" + t.Id);
        if (t.Dossier is { } dossier)
        {
            var fold = new FoldSection($"Что известно на {Fmt.Date(dossier.Date)}") { Open = _dossierOpen };
            Content.AddChild(fold);
            fold.Toggled += open => _dossierOpen = open;
            if (t.Stale)
                fold.Content.AddChild(Kit.Wrapped("Досье устарело: с тех пор многое могло измениться.", Kit.Body, UiTheme.Critical));
            foreach (var section in dossier.Sections)
            {
                fold.Content.AddChild(Kit.Wrapped(section.Title, 17, null, UiTheme.SemiBold));
                foreach (var line in section.Lines)
                    fold.Content.AddChild(Kit.Wrapped(line, Kit.Body, UiTheme.TextSecondary));
            }
            if (b.DossierLevels.FirstOrDefault(x => x > dossier.Network) is > 0 and var next)
                fold.Content.AddChild(Kit.Muted(next == b.DossierLevels[1]
                    ? $"С сетью от {Fmt.Number(next, 0)} агенты узнают и о будущих законах и слабых министрах."
                    : $"С сетью от {Fmt.Number(next, 0)} агенты узнают и о том, грозит ли власти переворот и за кем следит её разведка."));
        }
        else
            Content.AddChild(Kit.Muted("Досье покажет, готовит ли страна войну и что скрывают её власти."));
        RenderCovert(s, t);
    }

    bool _dossierOpen;

    /// <summary>Тайные операции в выбранной стране: идущие, доступные (одна раскрыта: что даёт, цена, удача, выбор) и недоступные одной строкой.</summary>
    void RenderCovert(IntelligenceSnapshot s, IntelTargetSnapshot t)
    {
        Section("Тайные операции");
        Content.AddChild(Kit.Hint(Kit.Muted($"Идёт {s.CovertRunning} из {s.CovertSlots}. Чем больше сеть, тем выше удача и ниже риск."), "Если агентов поймают, операция сорвётся."));
        if (t.Mole is { } mole)
            Content.AddChild(Kit.Wrapped($"На нас работает {mole.Name} — {PostName(mole.Post)}. Досье обновляется само, другие операции удаются чаще.", Kit.Body, Good));
        foreach (var p in s.Pretexts)
            if (p.Culprit == t.Id)
                Content.AddChild(Kit.Wrapped($"Её диверсантов поймали у нас: до {Fmt.Date(p.Until)} есть повод к войне, мир осудит нас вдвое слабее.", Kit.Body, UiTheme.Critical));
            else if (p.Victim == t.Id)
                Content.AddChild(Kit.Wrapped($"Там поймали наших диверсантов: до {Fmt.Date(p.Until)} у этой страны есть повод к войне против нас.", Kit.Body, UiTheme.Critical));
        var locked = new List<(string Name, string Why, string Text)>();
        foreach (var record in _data.Operations.Operations)
        {
            if (s.Operations.FirstOrDefault(o => o.Kind == record.Id && o.Target == t.Id) is { } running)
                ActionRow(record.Name, "Идёт" + (running.Choice.Length > 0 ? $": {running.Choice}" : "") + $". Закончится к {Fmt.MonthYear(running.Until)}.", "Свернуть", $"cancel:{t.Id}:{record.Id}", good: true);
            else if (t.Covert.FirstOrDefault(o => o.Id == record.Id) is { Can: true } state)
                CovertRow(t.Id, record, state);
            else
                locked.Add((record.Name, t.Covert.FirstOrDefault(o => o.Id == record.Id)?.Reason ?? $"Нужна сеть не меньше {Fmt.Number(record.Network, 0)}.", record.Text));
        }
        if (locked.Count == 0)
            return;
        var fold = new FoldSection($"Пока недоступны: {locked.Count}") { Open = _lockedOpen };
        fold.Toggled += open => _lockedOpen = open;
        Content.AddChild(fold);
        foreach (var (name, why, text) in locked)
        {
            var row = Kit.ActionRow(name, why, null, UiTheme.TextSecondary);
            row.TooltipText = text;
            fold.Content.AddChild(row);
        }
    }

    bool _lockedOpen;

    void CovertRow(string target, OperationRecord record, OperationSnapshot state)
    {
        var key = $"{record.Id}:{target}";
        var chosen = state.Choices.FirstOrDefault(c => c.Id == _choices.GetValueOrDefault(key)) ?? state.Choices[0];
        string Luck() => $"удача {Fmt.Number(chosen.Success * (1 - state.Risk) * 100, 0)}%";
        var open = _operation == record.Id;
        var header = Kit.ListRow(record.Name, () =>
        {
            _operation = open ? null : record.Id;
            Redraw();
        }, open, Luck());
        header.TooltipText = record.Text;
        Content.AddChild(header);
        if (!open)
            return;
        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 12);
        Content.AddChild(margin);
        var column = Kit.Column(6);
        margin.AddChild(column);
        column.AddChild(Kit.Wrapped(record.Text));
        var odds = Kit.Wrapped("", Kit.Body, null, UiTheme.SemiBold);
        void Odds() => odds.Text = $"{Luck()}, поймают {Fmt.Number(state.Risk * 100, 0)}%, {Fmt.Plural(record.Months, "месяц", "месяца", "месяцев")}, {Fmt.MoneyBig(state.CostUsd)}";
        Odds();
        column.AddChild(odds);
        column.AddChild(Kit.Muted("Если поймают: " + char.ToLowerInvariant(record.Danger[0]) + record.Danger[1..]));
        if (record.Choice != null)
        {
            column.AddChild(Kit.Line(record.Choice, Kit.Note, UiTheme.TextMuted));
            var list = new OptionButton
            {
                FocusMode = FocusModeEnum.None, FitToLongestItem = false, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 38), ClipText = true,
            };
            list.AddThemeFontSizeOverride("font_size", Kit.Body);
            for (var k = 0; k < state.Choices.Count; k++)
            {
                list.AddItem(state.Choices[k].Name);
                if (state.Choices[k] == chosen)
                    list.Selected = k;
            }
            list.ItemSelected += index =>
            {
                chosen = state.Choices[(int)index];
                _choices[key] = chosen.Id;
                Odds();
            };
            column.AddChild(list);
        }
        column.AddChild(Kit.Push("Начать операцию", () => Command?.Invoke($"covert:{target}:{record.Id}:{chosen.Id}"), primary: true));
    }

    /// <summary>Все идущие тайные операции — в любой стране.</summary>
    void RenderRunning(IntelligenceSnapshot s)
    {
        if (s.Operations.Count == 0)
            return;
        Section("Идут операции");
        foreach (var o in s.Operations)
            Row(CountryName(o.Target), $"{_data.Operations.Operation(o.Kind)?.Name}, до {Fmt.MonthYear(o.Until)}", "Открыть", "show:" + o.Target, country: o.Target);
    }

    string PostName(string post) => _data.Government.Posts.FirstOrDefault(p => p.Id == post)?.Name.ToLowerInvariant() ?? post;

    void RenderService(IntelligenceSnapshot s)
    {
        var b = _data.IntelligenceBalance;
        Section("Служба");
        if (s.Director is { } d)
        {
            var row = Kit.Row(16);
            Content.AddChild(row);
            var portrait = new Portrait { CustomMinimumSize = new Vector2(72, 94), SizeFlagsVertical = SizeFlags.ShrinkBegin };
            portrait.Show(s.Country, d.Role, d.Female, d.Age, d.Id);
            row.AddChild(portrait);
            var column = Kit.Column(2);
            column.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            row.AddChild(column);
            column.AddChild(Kit.Wrapped(d.Name, 19, null, UiTheme.SemiBold));
            column.AddChild(Kit.Muted($"Директор, {Fmt.Age(d.Age)}"));
            column.AddChild(Kit.Wrapped($"Компетентность {Fmt.Number(d.Competence, 0)}, лояльность {Fmt.Number(d.Loyalty, 0)}"));
            var change = Kit.Push("Сменить", () => Command?.Invoke("director"), 110);
            change.TooltipText = "Талантливый директор делает службу сильнее. Нелояльный может проболтаться министру о проверке.";
            row.AddChild(change);
        }
        AddMeter("Сила службы", s.Service, UiTheme.Accent);
        AddMeter("Контрразведка", s.Counter, Good);
        AddMeter("Чужие агенты у нас", s.ForeignAgents, s.ForeignAgents > 60 ? UiTheme.Critical : UiTheme.TextSecondary, "Оценка: точно не знает никто.");

        Section("Деньги");
        var funding = Kit.Row(6);
        string[] names = ["Урезать", "Обычно", "Больше", "Не жалеть"];
        for (var k = 0; k < b.Funding.Count; k++)
            funding.AddChild(Toggle(names[k], s.Funding == k, "funding:" + k, $"{Fmt.Number(b.BudgetShare * b.Funding[k], 2)}% ВВП в год. Больше денег — сильнее служба и быстрее растут сети."));
        Content.AddChild(funding);
        Content.AddChild(Kit.Hint(Kit.Muted($"Сейчас {Fmt.MoneyBig(s.BudgetUsd)} в год, {Fmt.Number(s.BudgetPct, 2)}% ВВП."), "Из статьи бюджета «Полиция и безопасность»."));

        Section("Чем занята");
        var focus = Kit.Row(6);
        focus.AddChild(Toggle("За рубежом", s.Focus == IntelligenceModel.Agents, "focus:" + IntelligenceModel.Agents, "Сети растут быстрее, но контрразведка слабее."));
        focus.AddChild(Toggle("Поровну", s.Focus == IntelligenceModel.Balanced, "focus:" + IntelligenceModel.Balanced, "Силы делятся поровну."));
        focus.AddChild(Toggle("Контрразведка", s.Focus == IntelligenceModel.Counter, "focus:" + IntelligenceModel.Counter,
            "Чужим агентам у нас труднее, проверки министров точнее, но наши сети растут медленнее."));
        Content.AddChild(focus);
    }

    void RenderNetworks(IntelligenceSnapshot s)
    {
        Section("Наши сети");
        Content.AddChild(Kit.Hint(Kit.Muted($"Приоритетных стран: {s.Priorities} из {s.Slots}. Без приоритета сеть понемногу тает."), "Чем меньше приоритетов, тем быстрее растёт каждая сеть."));
        foreach (var t in s.Targets.Values.Where(t => t.Network >= 1 || t.Priority).OrderByDescending(t => t.Priority).ThenByDescending(t => t.Network)
                     .ThenBy(t => t.Id, StringComparer.Ordinal).Take(12))
        {
            var text = $"агенты {Fmt.Number(t.Network, 0)}, " + (t.Priority ? "сеть растёт" : "сеть тает") +
                       (t.CollectUntil != null ? ", собирают сведения" : t.Dossier is { } d ? $", досье {Fmt.MonthYear(d.Date)}" : "");
            Row(CountryName(t.Id), text, "Открыть", "show:" + t.Id, t.Id == Target ? UiTheme.Accent : null, country: t.Id);
        }
    }

    void RenderMinisters(IntelligenceSnapshot s)
    {
        var b = _data.IntelligenceBalance;
        Section("Свои министры");
        Content.AddChild(Kit.Muted($"Проверка покажет, приукрашивает ли министр доклады. Идёт {Fmt.Plural(b.VetMonths, "месяц", "месяца", "месяцев")}, по одной. " +
                                   "Министр может узнать и обидеться."));
        foreach (var m in s.Ministers)
        {
            var post = _data.Government.Posts.First(p => p.Id == m.Post);
            var text = m.Until is { } until ? $"идёт проверка до {Fmt.MonthYear(until)}"
                : m.Check is { } c ? (c.Found ? DossierWriter.Verdict(c.Spin) : "улик собрать не удалось") + $" ({Fmt.MonthYear(c.Date)})"
                : "не проверяли";
            Color? color = m.Check is { Found: true, Spin: >= 0.1 } ? UiTheme.Critical : m.Check is { Found: true, Spin: <= 0.005 } ? Good : null;
            Row(m.Name, $"{post.Short}, {text}", m.CanCheck ? "Проверить" : null, "vet:" + m.Post, color, string.Join('\n', (m.Check?.Lines ?? []).Append(m.CanCheck ? "" : m.Reason)).Trim());
        }
    }

    void RenderCaught(IntelligenceSnapshot s)
    {
        Section("Раскрытые чужие агенты");
        if (s.Caught.Count == 0)
            Content.AddChild(Kit.Muted("Пока никого не поймали. Чем сильнее контрразведка, тем чаще это случается."));
        foreach (var c in s.Caught)
            Row(CountryName(c.Country), Fmt.MonthYear(c.Date) + (c.Operation != null ? $", {c.Operation}" : ""), null, "", country: c.Country);
    }

    void AddMeter(string label, double value, Color color, string tooltip = "")
    {
        var meter = new Meter { TooltipText = tooltip, MouseFilter = MouseFilterEnum.Pass };
        meter.Show(label, value, color);
        Content.AddChild(meter);
    }

    void Row(string title, string text, string? button, string command, Color? color = null, string tooltip = "", string? country = null)
    {
        var row = Kit.ActionRow(title, text, button != null ? Kit.Push(button, () => Command?.Invoke(command), 120) : null, color);
        row.TooltipText = tooltip;
        if (country != null)
            CountryLink.Attach(row, country);
        Content.AddChild(row);
    }

    void ActionRow(string title, string text, string? button, string? command, bool good = false) =>
        Content.AddChild(Kit.ActionRow(title, text, button != null && command != null ? Kit.Push(button, () => Command?.Invoke(command), 130) : null, good ? Good : null));

    Button Toggle(string text, bool on, string command, string tooltip) => Kit.Choice(text, on, tooltip, () => Command?.Invoke(command));

    string CountryName(string id) => _data.Countries.Countries.FirstOrDefault(c => c.Id == id)?.Name ?? id;
}
