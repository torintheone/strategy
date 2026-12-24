using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Intelligence;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Экран «Разведка» (R): панель справа, карта слева — в режиме «Сети разведки». Служба и директор, деньги и упор, выбранная
/// страна (сеть, приоритет, сбор сведений, тайные операции, досье), наши сети, проверка своих министров, раскрытые чужие агенты.
/// </summary>
public partial class IntelligenceScreen : GlassPanel
{
    static readonly Color Good = Color.FromHtml("#7fc49a");

    GameData _data = null!;
    Label _title = null!;
    Label _subtitle = null!;
    VBoxContainer _content = null!;
    ScrollContainer _scroll = null!;
    string? _shown;
    /// <summary>Что игрок выбрал в списках операций (вид:страна → вариант): выбор не сбрасывается, когда экран перерисовывается.</summary>
    readonly Dictionary<string, string> _choices = new(StringComparer.Ordinal);

    public event Action? Closed;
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
        SetAnchorsPreset(LayoutPreset.RightWide);
        OffsetLeft = -560;
        OffsetRight = -12;
        OffsetTop = 78;
        OffsetBottom = -64;
        MouseFilter = MouseFilterEnum.Stop;
        InitGlass(radius: 16, padH: 20, padV: 16, tint: 0.92f);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        Body.AddChild(column);
        var header = new HBoxContainer();
        column.AddChild(header);
        var titles = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        titles.AddThemeConstantOverride("separation", 0);
        header.AddChild(titles);
        _title = UiTheme.Text("", 24, UiTheme.SerifBold);
        titles.AddChild(_title);
        _subtitle = Wrapped("", 13, UiTheme.TextMuted);
        titles.AddChild(_subtitle);
        var close = new Button { Text = "×", Flat = true, TooltipText = "Закрыть (Esc)", FocusMode = FocusModeEnum.None };
        close.AddThemeFontSizeOverride("font_size", 22);
        close.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        close.Pressed += () => Closed?.Invoke();
        header.AddChild(close);

        _scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        column.AddChild(_scroll);
        _content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _content.AddThemeConstantOverride("separation", 8);
        _scroll.AddChild(_content);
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
        _scroll.ScrollVertical = 0;
        Refresh(snapshot);
    }

    /// <summary>Прокрутить экран к разделу с заголовком section (для скриншотов). Возвращает false, если раздела нет.</summary>
    public bool ScrollTo(string section)
    {
        foreach (var child in _content.GetChildren())
            if (child is Label label && label.Text == section)
            {
                _scroll.ScrollVertical = (int)label.Position.Y;
                return true;
            }
        return false;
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
        _shown = signature;
        Render(s);
    }

    void Render(IntelligenceSnapshot s)
    {
        foreach (var child in _content.GetChildren())
        {
            _content.RemoveChild(child);
            child.QueueFree();
        }
        _title.Text = "Разведка: " + CountryName(s.Country);
        _subtitle.Text = "Карта слева показывает, где у нас есть агенты: чем светлее страна, тем больше сеть. Щёлкните страну на карте, чтобы увидеть сеть и досье.";
        if (Target != null && s.Targets.TryGetValue(Target, out var target))
            RenderTarget(s, target);
        RenderRunning(s);
        RenderService(s);
        RenderNetworks(s);
        RenderMinisters(s);
        RenderCaught(s);
    }

    void RenderTarget(IntelligenceSnapshot s, IntelTargetSnapshot t)
    {
        var b = _data.IntelligenceBalance;
        Section(CountryName(t.Id).ToUpperInvariant());
        AddMeter("Наша агентурная сеть", t.Network, UiTheme.Accent);
        var full = !t.Priority && s.Priorities >= s.Slots;
        ActionRow(t.Priority ? "Приоритетная страна" : "Сеть не растёт",
            t.Priority ? "Служба вербует здесь агентов: сеть растёт каждый месяц, быстрее — у соседей и в открытых странах."
            : full ? $"Все приоритеты заняты ({s.Priorities} из {s.Slots}). Снимите приоритет с другой страны или усильте службу."
            : $"Сделайте страну приоритетной, чтобы вербовать здесь агентов. Занято приоритетов: {s.Priorities} из {s.Slots}.",
            t.Priority ? "Снять" : full ? null : "В приоритет", $"priority:{t.Id}:{(t.Priority ? "off" : "on")}", good: t.Priority);
        if (t.CollectUntil is { } until)
            ActionRow("Агенты собирают сведения", $"Досье будет готово к {Fmt.MonthYear(until)}.", null, null, good: true);
        else
            ActionRow("Сбор сведений", t.CanCollect
                    ? $"Займёт {Fmt.Plural(t.Months, "месяц", "месяца", "месяцев")}. Вероятность, что агентов поймают, — {Fmt.Number(t.Risk * 100, 0)}%: " +
                      $"тогда отношения станут хуже на {Fmt.Number(b.ExposeRelations, 0)}, а сеть поредеет."
                    : t.Reason,
                t.CanCollect ? "Начать" : null, "collect:" + t.Id);
        RenderCovert(s, t);
        _content.AddChild(UiTheme.Text("ДОСЬЕ", 11, UiTheme.MapCountryFont, UiTheme.Accent));
        if (t.Dossier is not { } dossier)
        {
            _content.AddChild(Wrapped("Досье ещё нет. Оно покажет, готовит ли страна войну и что скрывают её власти.", 12, UiTheme.TextMuted));
            return;
        }
        _content.AddChild(UiTheme.Text($"Досье, {Fmt.Date(dossier.Date)}", 15, UiTheme.SemiBold, UiTheme.TextPrimary));
        if (t.Stale)
            _content.AddChild(Wrapped("Досье устарело: с тех пор многое могло измениться.", 12, UiTheme.Critical));
        foreach (var section in dossier.Sections)
        {
            _content.AddChild(UiTheme.Text(section.Title, 13, UiTheme.SemiBold, UiTheme.TextPrimary));
            foreach (var line in section.Lines)
                _content.AddChild(Wrapped(line, 13, UiTheme.TextSecondary));
        }
        if (b.DossierLevels.FirstOrDefault(x => x > dossier.Network) is > 0 and var next)
            _content.AddChild(Wrapped(next == b.DossierLevels[1]
                ? $"С сетью от {Fmt.Number(next, 0)} агенты узнают и о будущих законах и слабых министрах."
                : $"С сетью от {Fmt.Number(next, 0)} агенты узнают и о том, грозит ли власти переворот и за кем следит её разведка.", 12, UiTheme.TextMuted));
    }

    /// <summary>Тайные операции в выбранной стране: что даёт, цена, удача и раскрытие; доступные — с выбором и кнопкой, остальные — почему нельзя.</summary>
    void RenderCovert(IntelligenceSnapshot s, IntelTargetSnapshot t)
    {
        Section("ТАЙНЫЕ ОПЕРАЦИИ");
        _content.AddChild(Wrapped($"Идёт операций: {s.CovertRunning} из {s.CovertSlots}. Чем больше сеть, тем выше удача и ниже риск. Если агентов поймают, операция сорвётся.", 12, UiTheme.TextMuted));
        if (t.Mole is { } mole)
            _content.AddChild(Wrapped($"На нас работает {mole.Name} — {PostName(mole.Post)}. Досье обновляется само, сеть растёт, другие операции удаются чаще.", 13, Good));
        foreach (var p in s.Pretexts)
            if (p.Culprit == t.Id)
                _content.AddChild(Wrapped($"Её диверсантов поймали у нас: до {Fmt.Date(p.Until)} есть повод к войне, мир осудит нас вдвое слабее.", 13, UiTheme.Critical));
            else if (p.Victim == t.Id)
                _content.AddChild(Wrapped($"Там поймали наших диверсантов: до {Fmt.Date(p.Until)} у этой страны есть повод к войне против нас.", 13, UiTheme.Critical));
        foreach (var record in _data.Operations.Operations)
        {
            var running = s.Operations.FirstOrDefault(o => o.Kind == record.Id && o.Target == t.Id);
            if (running != null)
            {
                ActionRow(record.Name, "Идёт" + (running.Choice.Length > 0 ? $": {running.Choice}" : "") + $". Закончится к {Fmt.MonthYear(running.Until)}.", "Свернуть", $"cancel:{t.Id}:{record.Id}", good: true);
                continue;
            }
            var state = t.Covert.FirstOrDefault(o => o.Id == record.Id);
            if (state is not { Can: true })
            {
                var row = new VBoxContainer { TooltipText = record.Text };
                row.AddThemeConstantOverride("separation", 0);
                row.AddChild(UiTheme.Text(record.Name, 14, UiTheme.SemiBold, UiTheme.TextMuted));
                row.AddChild(Wrapped(state?.Reason ?? $"Нужна сеть не меньше {Fmt.Number(record.Network, 0)}.", 12, UiTheme.TextMuted));
                _content.AddChild(row);
                continue;
            }
            CovertRow(t.Id, record, state);
        }
    }

    void CovertRow(string target, OperationRecord record, OperationSnapshot state)
    {
        var key = $"{record.Id}:{target}";
        var chosen = state.Choices.FirstOrDefault(c => c.Id == _choices.GetValueOrDefault(key)) ?? state.Choices[0];
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 2);
        column.AddChild(UiTheme.Text(record.Name, 14, UiTheme.SemiBold, UiTheme.TextPrimary));
        column.AddChild(Wrapped(record.Text, 12, UiTheme.TextSecondary));
        var odds = Wrapped("", 12, UiTheme.TextPrimary);
        void Odds() => odds.Text = $"Удача {Fmt.Number(chosen.Success * (1 - state.Risk) * 100, 0)}% · поймают {Fmt.Number(state.Risk * 100, 0)}% · " +
                                   $"{Fmt.Plural(record.Months, "месяц", "месяца", "месяцев")} · {Fmt.MoneyBig(state.CostUsd)}";
        Odds();
        column.AddChild(odds);
        column.AddChild(Wrapped("Если поймают: " + char.ToLowerInvariant(record.Danger[0]) + record.Danger[1..], 12, UiTheme.TextMuted));
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        if (record.Choice != null)
        {
            var list = new OptionButton
            {
                FocusMode = FocusModeEnum.None, FitToLongestItem = false, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 28),
                ClipText = true, TooltipText = record.Choice,
            };
            list.AddThemeFontSizeOverride("font_size", 13);
            for (var k = 0; k < state.Choices.Count; k++)
            {
                list.AddItem($"{record.Choice}: {state.Choices[k].Name}");
                if (state.Choices[k] == chosen)
                    list.Selected = k;
            }
            list.ItemSelected += index =>
            {
                chosen = state.Choices[(int)index];
                _choices[key] = chosen.Id;
                Odds();
            };
            row.AddChild(list);
        }
        else
            row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var start = new Button { Text = "Начать", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(110, 28) };
        start.AddThemeFontSizeOverride("font_size", 13);
        start.Pressed += () => Command?.Invoke($"covert:{target}:{record.Id}:{chosen.Id}");
        row.AddChild(start);
        column.AddChild(row);
        _content.AddChild(column);
    }

    /// <summary>Все идущие тайные операции — в любой стране.</summary>
    void RenderRunning(IntelligenceSnapshot s)
    {
        if (s.Operations.Count == 0)
            return;
        Section("ИДУТ ОПЕРАЦИИ");
        foreach (var o in s.Operations)
            Row(CountryName(o.Target), $"{_data.Operations.Operation(o.Kind)?.Name} · до {Fmt.MonthYear(o.Until)}", "Открыть", "show:" + o.Target, UiTheme.TextPrimary);
    }

    string PostName(string post) => _data.Government.Posts.FirstOrDefault(p => p.Id == post)?.Name.ToLowerInvariant() ?? post;

    void RenderService(IntelligenceSnapshot s)
    {
        var b = _data.IntelligenceBalance;
        Section("СЛУЖБА");
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        if (s.Director is { } d)
        {
            var portrait = new Portrait { CustomMinimumSize = new Vector2(64, 80), SizeFlagsVertical = SizeFlags.ShrinkBegin };
            portrait.Show(s.Country, d.Role, d.Female, d.Age, d.Id);
            row.AddChild(portrait);
        }
        var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", 2);
        if (s.Director is { } director)
        {
            column.AddChild(UiTheme.Text($"{director.Name}, {Fmt.Age(director.Age)}", 15, UiTheme.SemiBold, UiTheme.TextPrimary));
            column.AddChild(Wrapped($"Директор спецслужбы: компетентность {Fmt.Number(director.Competence, 0)}, лояльность {Fmt.Number(director.Loyalty, 0)}.", 12, UiTheme.TextMuted));
        }
        foreach (var (label, value, color) in new[]
                 {
                     ("Сила службы", s.Service, UiTheme.Accent), ("Контрразведка", s.Counter, Good),
                     ("Чужие агенты у нас (оценка)", s.ForeignAgents, s.ForeignAgents > 60 ? UiTheme.Critical : UiTheme.TextSecondary),
                 })
        {
            var meter = new Meter();
            meter.Show(label, value, color);
            column.AddChild(meter);
        }
        row.AddChild(column);
        _content.AddChild(row);
        ActionRow("Директор", "Талантливый директор делает службу сильнее. Нелояльный может проболтаться министру о проверке.", "Сменить…", "director");

        _content.AddChild(UiTheme.Text("Деньги", 15, UiTheme.SemiBold, UiTheme.TextPrimary));
        var funding = new HBoxContainer();
        funding.AddThemeConstantOverride("separation", 6);
        string[] names = ["Урезать", "Обычно", "Больше", "Не жалеть"];
        for (var k = 0; k < b.Funding.Count; k++)
            funding.AddChild(Toggle(names[k], s.Funding == k, "funding:" + k, $"{Fmt.Number(b.BudgetShare * b.Funding[k], 2)}% ВВП в год. Больше денег — сильнее служба и быстрее растут сети."));
        _content.AddChild(funding);
        _content.AddChild(Wrapped($"Сейчас {Fmt.Number(s.BudgetPct, 2)}% ВВП, это {Fmt.MoneyBig(s.BudgetUsd)} в год из статьи «Полиция и безопасность».", 12, UiTheme.TextMuted));

        _content.AddChild(UiTheme.Text("Упор", 15, UiTheme.SemiBold, UiTheme.TextPrimary));
        var focus = new HBoxContainer();
        focus.AddThemeConstantOverride("separation", 6);
        focus.AddChild(Toggle("Агенты за рубежом", s.Focus == IntelligenceModel.Agents, "focus:" + IntelligenceModel.Agents, "Сети растут быстрее, но контрразведка слабее."));
        focus.AddChild(Toggle("Поровну", s.Focus == IntelligenceModel.Balanced, "focus:" + IntelligenceModel.Balanced, "Силы делятся поровну."));
        focus.AddChild(Toggle("Контрразведка", s.Focus == IntelligenceModel.Counter, "focus:" + IntelligenceModel.Counter,
            "Чужим агентам у нас труднее, проверки министров точнее, но наши сети растут медленнее."));
        _content.AddChild(focus);
    }

    void RenderNetworks(IntelligenceSnapshot s)
    {
        Section("НАШИ СЕТИ");
        _content.AddChild(Wrapped($"Приоритетных стран: {s.Priorities} из {s.Slots}. Чем их меньше, тем быстрее растёт каждая сеть; без приоритета сеть понемногу тает.",
            12, UiTheme.TextMuted));
        foreach (var t in s.Targets.Values.Where(t => t.Network >= 1 || t.Priority).OrderByDescending(t => t.Priority).ThenByDescending(t => t.Network)
                     .ThenBy(t => t.Id, StringComparer.Ordinal).Take(12))
        {
            var text = $"сеть {Fmt.Number(t.Network, 0)}" + (t.Priority ? " · приоритет" : " · тает") +
                       (t.CollectUntil != null ? " · идёт сбор сведений" : t.Dossier is { } d ? $" · досье {Fmt.MonthYear(d.Date)}" : "");
            Row(CountryName(t.Id), text, "Открыть", "show:" + t.Id, t.Id == Target ? UiTheme.Accent : UiTheme.TextPrimary);
        }
    }

    void RenderMinisters(IntelligenceSnapshot s)
    {
        var b = _data.IntelligenceBalance;
        Section("СВОИ МИНИСТРЫ");
        _content.AddChild(Wrapped($"Проверка покажет, приукрашивает ли министр доклады. Она идёт {Fmt.Plural(b.VetMonths, "месяц", "месяца", "месяцев")}, по одной. " +
                                  "Министр может узнать о ней и обидеться.", 12, UiTheme.TextMuted));
        foreach (var m in s.Ministers)
        {
            var post = _data.Government.Posts.First(p => p.Id == m.Post);
            var text = m.Until is { } until ? $"идёт проверка до {Fmt.MonthYear(until)}"
                : m.Check is { } c ? (c.Found ? DossierWriter.Verdict(c.Spin) : "улик собрать не удалось") + $" ({Fmt.MonthYear(c.Date)})"
                : "не проверяли";
            var color = m.Check is { Found: true, Spin: >= 0.1 } ? UiTheme.Critical : m.Check is { Found: true, Spin: <= 0.005 } ? Good : UiTheme.TextPrimary;
            Row($"{post.Short}: {m.Name}", text, m.CanCheck ? "Проверить" : null, "vet:" + m.Post, color, m.Reason);
            foreach (var line in m.Check?.Lines ?? [])
                _content.AddChild(Wrapped("    " + line, 12, UiTheme.TextMuted));
        }
    }

    void RenderCaught(IntelligenceSnapshot s)
    {
        Section("РАСКРЫТЫЕ ЧУЖИЕ АГЕНТЫ");
        if (s.Caught.Count == 0)
            _content.AddChild(Wrapped("Пока никого не поймали. Чем сильнее контрразведка, тем чаще она раскрывает чужие сети.", 12, UiTheme.TextMuted));
        foreach (var c in s.Caught)
            _content.AddChild(Wrapped($"{Fmt.MonthYear(c.Date)} · {CountryName(c.Country)}{(c.Operation != null ? $" · {c.Operation}" : "")}", 13, UiTheme.TextSecondary));
    }

    void AddMeter(string label, double value, Color color)
    {
        var meter = new Meter();
        meter.Show(label, value, color);
        _content.AddChild(meter);
    }

    void Row(string title, string text, string? button, string command, Color color, string? why = null)
    {
        var row = new HBoxContainer { TooltipText = button == null ? why ?? "" : "" };
        row.AddThemeConstantOverride("separation", 8);
        var name = UiTheme.Text(title, 13, UiTheme.SemiBold, color);
        name.CustomMinimumSize = new Vector2(235, 0);
        name.ClipText = true;
        name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        name.VerticalAlignment = VerticalAlignment.Center;
        name.TooltipText = title;
        name.MouseFilter = MouseFilterEnum.Pass;
        row.AddChild(name);
        var label = Wrapped(text, 12, UiTheme.TextMuted);
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        label.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(label);
        if (button != null)
            row.AddChild(Push(button, command, 90));
        _content.AddChild(row);
    }

    void ActionRow(string title, string text, string? button, string? command, bool good = false)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", 0);
        column.AddChild(UiTheme.Text(title, 14, UiTheme.SemiBold, good ? Good : UiTheme.TextPrimary));
        column.AddChild(Wrapped(text, 12, UiTheme.TextMuted));
        row.AddChild(column);
        if (button != null && command != null)
            row.AddChild(Push(button, command, 110));
        _content.AddChild(row);
    }

    Button Push(string text, string command, float width)
    {
        var b = new Button { Text = text, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(width, 28), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        b.AddThemeFontSizeOverride("font_size", 13);
        b.Pressed += () => Command?.Invoke(command);
        return b;
    }

    Button Toggle(string text, bool on, string command, string tooltip)
    {
        var b = new Button { Text = text, ToggleMode = true, ButtonPressed = on, FocusMode = FocusModeEnum.None, TooltipText = tooltip, CustomMinimumSize = new Vector2(0, 30) };
        b.AddThemeFontSizeOverride("font_size", 13);
        b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        if (on)
            b.AddThemeColorOverride("font_pressed_color", UiTheme.Accent);
        b.Pressed += () =>
        {
            b.ButtonPressed = true;
            if (!on)
                Command?.Invoke(command);
        };
        return b;
    }

    void Section(string text) => _content.AddChild(UiTheme.Text(text, 11, UiTheme.MapCountryFont, UiTheme.Accent));

    string CountryName(string id) => _data.Countries.Countries.FirstOrDefault(c => c.Id == id)?.Name ?? id;

    static Label Wrapped(string text, int size, Color color)
    {
        var label = UiTheme.Text(text, size, null, color);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }
}
