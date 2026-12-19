using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Military;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Экран «Война» (V): панель справа, карта слева — в режиме «Войны». Армия и мобилизация (нет, частичная, всеобщая —
/// с ценой), военное положение; по каждой нашей войне — силы, потери, усталость, приказы на направлениях (наступать,
/// держать оборону, отходить), главный удар (регион противника: кнопкой в списке или щелчком по карте), наши регионы
/// под угрозой. Мир и перемирие — на вкладке «Войны» в «Дипломатии».
/// </summary>
public partial class WarScreen : GlassPanel
{
    static readonly Color Good = Color.FromHtml("#7fc49a");

    GameData _data = null!;
    Label _title = null!;
    Label _subtitle = null!;
    VBoxContainer _content = null!;
    ScrollContainer _scroll = null!;
    string? _shown;
    WarRoomSnapshot? _room;

    public event Action? Closed;
    /// <summary>
    /// Решение: order:война:противник:приказ, strike:война:регион, unstrike:война, mobilize:уровень, martial:on|off,
    /// diplomacy (открыть переговоры о мире), show:регион (показать на карте); reward, candidates, appoint:номер|none
    /// (командующий), aid:война:получатель:вид, stopaid:война:вид, exercise:страна, base:страна, unbase:страна.
    /// </summary>
    public event Action<string>? Command;

    public WarRoomSnapshot? Room => _room;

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
        _subtitle = UiTheme.Text("", 13, null, UiTheme.TextMuted);
        _subtitle.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        titles.AddChild(_subtitle);
        var close = new Button { Text = "×", Flat = true, TooltipText = "Закрыть (Esc)", FocusMode = FocusModeEnum.None };
        close.AddThemeFontSizeOverride("font_size", 22);
        close.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        close.Pressed += () => Closed?.Invoke();
        header.AddChild(close);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        column.AddChild(scroll);
        _scroll = scroll;
        _content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _content.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(_content);
    }

    public void Open(WorldSnapshot snapshot)
    {
        Visible = true;
        _shown = null;
        Refresh(snapshot);
        AnimateIn(new Vector2(Size.X, 0));
    }

    /// <summary>Прокрутить экран к разделу с заголовком section (для скриншотов). Возвращает false, если раздела нет.</summary>
    public bool ScrollTo(string section)
    {
        foreach (var child in _content.GetChildren())
            if (child is Label { } label && label.Text == section)
            {
                _scroll.ScrollVertical = (int)label.Position.Y;
                return true;
            }
        return false;
    }

    public void Refresh(WorldSnapshot snapshot)
    {
        if (snapshot.WarRoom is not { } room)
            return;
        var state = new HashCode();
        state.Add(room.Mobilization);
        state.Add(room.MobilizationChosen);
        state.Add(Math.Round(room.Soldiers / Math.Max(1, room.Base) * 50));
        state.Add(Math.Round(room.Exhaustion));
        state.Add(room.Martial);
        state.Add(room.MartialBill);
        foreach (var w in room.Wars)
        {
            state.Add(w.Id);
            state.Add(w.Strike);
            state.Add(Math.Round(w.OurLosses / 1000));
            foreach (var d in w.Directions)
            {
                state.Add(d.Enemy);
                state.Add(d.Stance);
                state.Add(Math.Round(d.Advance / 5));
                state.Add(Math.Round(d.Pressure / 5));
            }
            foreach (var r in w.Targets.Take(8).Concat(w.Threatened.Take(5)))
            {
                state.Add(r.Id);
                state.Add(Math.Round(r.Progress / 5));
            }
        }
        SupportState(ref state, room);
        var signature = $"{snapshot.Date:yyyy-MM}|{state.ToHashCode()}";
        if (signature == _shown)
            return;
        _shown = signature;
        _room = room;
        Render(room);
    }

    void Render(WarRoomSnapshot room)
    {
        foreach (var child in _content.GetChildren())
            child.QueueFree();
        _title.Text = "Война: " + CountryName(room.Country);
        _subtitle.Text = room.AtWar
            ? "Карта слева — в режиме «Войны». Щёлкните регион противника на линии фронта, чтобы направить туда главный удар."
            : "Сейчас мы ни с кем не воюем. Здесь — армия и командующий, помощь чужим войнам, учения у границы и базы у союзников; объявить войну можно в «Дипломатии» у соседа.";

        RenderArmy(room);
        RenderCommander(room);
        foreach (var war in room.Wars)
            RenderWar(room, war);
        if (room.AtWar)
            ActionRow("Мир и перемирие", "Счёт войны, условия мира и предложения противника — на вкладке «Войны» в «Дипломатии».", "Открыть", "diplomacy");
        RenderSupport(room);
    }

    void RenderArmy(WarRoomSnapshot room)
    {
        var c = _data.WarCommandBalance;
        Section("АРМИЯ");
        var meter = new Meter();
        meter.Show("Сила армии (у сильнейшей в мире — 100)", room.Strength, UiTheme.Accent);
        _content.AddChild(meter);
        var tired = new Meter();
        tired.Show("Усталость от войны", room.Exhaustion, room.Exhaustion > 50 ? UiTheme.Critical : UiTheme.TextSecondary);
        _content.AddChild(tired);
        _content.AddChild(Wrapped($"В армии {Fmt.People(room.Soldiers)} (мирная численность — {Fmt.People(room.Base)}), боевой дух {Fmt.Number(room.Morale, 0)}.",
            13, UiTheme.TextPrimary));

        Section("МОБИЛИЗАЦИЯ");
        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 6);
        for (var level = 0; level <= 2; level++)
        {
            var l = level;
            var text = level switch { 0 => "Без мобилизации", 1 => "Частичная", _ => "Всеобщая" };
            buttons.AddChild(Toggle(text, room.Mobilization == level, "mobilize:" + l,
                level switch
                {
                    0 => "Воюет только мирная армия; призванные возвращаются домой.",
                    1 => $"Армия вырастет в {Fmt.Number(WarCommand.Target(_data, 1), 0)} раза за {_data.WarBalance.MobilizationMonths} месяцев. Так страны воюют без особого решения.",
                    _ => $"Армия вырастет в {Fmt.Number(WarCommand.Target(_data, 2), 0)} раза. Больше солдат — но меньше рабочих рук, а за границу уезжает вдвое больше мужчин.",
                }));
        }
        _content.AddChild(buttons);
        var auto = room.MobilizationChosen ? "" : room.AtWar ? " Решения ещё не было: на войне идёт частичная мобилизация." : "";
        var cost = room.MobilizedShare > 0
            ? $" Сейчас мобилизовано {Fmt.Number(room.MobilizedShare * 100, 1)}% населения: выпуск ниже на {Fmt.Number(room.OutputLoss, 1)}%, " +
              $"настроение всех классов −{Fmt.Number(room.MoodLoss, 1)}."
            : "";
        var fled = room.Fled >= 1000 ? Sentence($" От призыва уехали за границу: {Fmt.People(room.Fled)}") : "";
        _content.AddChild(Wrapped($"Цель — {Fmt.People(room.MobilizationTarget)}.{auto}{cost}{fled}", 12, UiTheme.TextMuted));

        Section("ВОЕННОЕ ПОЛОЖЕНИЕ");
        var effects = $"Комендантский час, военная цензура, запрет митингов и выезда мужчин. Усталость от войны растёт на {Fmt.Number((1 - c.MartialExhaustion) * 100, 0)}% медленнее, " +
                      $"боевой дух +{Fmt.Number(c.MartialMorale, 0)}, удар войны по росту экономики вдвое слабее, от призыва почти не уезжают; выборы откладываются, " +
                      "свободы и демократия ниже, образованные горожане и бизнес недовольны. С концом войны снимается само.";
        if (room.Martial)
            ActionRow("Действует военное положение", effects, "Отменить", "martial:off", good: true);
        else if (room.MartialBill)
            ActionRow("Закон о военном положении готовится", "Проект будет готов через месяц, потом его проголосует парламент (экран «Законы»). " + effects, null, null);
        else if (room.MartialReason.Length > 0)
            ActionRow("Ввести военное положение", room.MartialReason + " " + effects, null, null);
        else
            ActionRow("Ввести военное положение", "Закон готовится месяц и проходит через парламент. " + effects, "Ввести", "martial:on", critical: true);
    }

    void RenderWar(WarRoomSnapshot room, WarFrontSnapshot war)
    {
        var enemy = CountryName(war.Enemy);
        Section($"ВОЙНА СО СТРАНОЙ {Fmt.Quote(enemy).ToUpperInvariant()}");
        var sides = (war.Allies.Count > 0 ? $"С нами: {string.Join(", ", war.Allies.Select(CountryName))}. " : "") +
                    (war.Enemies.Count > 1 ? $"Против нас: {string.Join(", ", war.Enemies.Select(CountryName))}. " : "");
        var ratio = war.Ours / Math.Max(1e-9, war.Theirs);
        _content.AddChild(Wrapped($"С {Fmt.Date(war.Start)}, мы {(war.Side == 1 ? "нападаем" : "обороняемся")}. {sides}" +
                                  $"Соотношение сил {Fmt.Number(ratio, 1)} : 1. " + Sentence($"Погибли наши солдаты: {Fmt.People(war.OurLosses)}, их — {Fmt.People(war.TheirLosses)}") + " " +
                                  $"Усталость: наша {Fmt.Number(war.OurExhaustion, 0)}, их {Fmt.Number(war.TheirExhaustion, 0)}.",
            13, ratio >= 1 ? UiTheme.TextPrimary : UiTheme.Critical));

        _content.AddChild(UiTheme.Text("Направления", 15, UiTheme.SemiBold, UiTheme.TextPrimary));
        if (war.Directions.Count == 0)
            _content.AddChild(Wrapped("Линии фронта нет: наши земли с противником не соприкасаются.", 12, UiTheme.TextMuted));
        foreach (var d in war.Directions)
        {
            var row = new VBoxContainer();
            row.AddThemeConstantOverride("separation", 2);
            row.AddChild(UiTheme.Text($"{CountryName(d.Enemy)} — регионов на фронте: {d.Regions}", 14, UiTheme.SemiBold, UiTheme.TextPrimary));
            row.AddChild(Wrapped($"Мы продвинулись до {WarFront.Progress(d.Advance)}, противник на нас — до {WarFront.Progress(d.Pressure)}.", 12, UiTheme.TextMuted));
            var buttons = new HBoxContainer();
            buttons.AddThemeConstantOverride("separation", 6);
            foreach (var stance in WarCommand.Stances)
                buttons.AddChild(Toggle(stance switch { WarCommand.Defend => "Держать оборону", WarCommand.Withdraw => "Отходить", _ => "Наступать" },
                    d.Stance == stance, $"order:{war.Id}:{d.Enemy}:{stance}", StanceHint(stance)));
            row.AddChild(buttons);
            _content.AddChild(row);
        }

        _content.AddChild(UiTheme.Text("Главный удар", 15, UiTheme.SemiBold, UiTheme.TextPrimary));
        var strike = war.Strike is { } s ? war.Targets.FirstOrDefault(t => t.Id == s) : null;
        if (strike != null)
            ActionRow($"Удар на «{strike.Name}»", $"Туда идёт в {Fmt.Number(_data.WarCommandBalance.Strike, 0)} раза больше сил; продвижение {WarFront.Progress(strike.Progress)}. " +
                                                 $"Потери наступающих выше на {Fmt.Number((_data.WarCommandBalance.StrikeLosses - 1) * 100, 0)}%.", "Снять", $"unstrike:{war.Id}", good: true);
        else
            _content.AddChild(Wrapped("Не выбран: силы делятся по фронту поровну (на спорные регионы — вдвое больше). Выберите регион ниже или щёлкните его на карте.",
                12, UiTheme.TextMuted));
        var goal = war.Goal.ToHashSet(StringComparer.Ordinal);
        foreach (var t in war.Targets.Where(t => t.Id != war.Strike).Take(6))
            RegionRow(t, $"{CountryName(t.Controller)} · продвижение {WarFront.Progress(t.Progress)}" + (goal.Contains(t.Id) ? " · спорный" : ""),
                "Ударить", $"strike:{war.Id}:{t.Id}");

        var threatened = war.Threatened.Where(t => t.Progress > 0).Take(5).ToList();
        _content.AddChild(UiTheme.Text("Под угрозой", 15, UiTheme.SemiBold, UiTheme.TextPrimary));
        if (threatened.Count == 0)
            _content.AddChild(Wrapped("Противник нигде не продвигается.", 12, UiTheme.TextMuted));
        foreach (var t in threatened)
            RegionRow(t, $"противник продвинулся на {WarFront.Progress(t.Progress)}", null, null, UiTheme.Critical);
    }

    static string StanceHint(string stance) => stance switch
    {
        WarCommand.Defend => "Не наступать здесь: силы уходят на другие направления, оборона крепче, потери и усталость ниже.",
        WarCommand.Withdraw => "Отходить, сберегая солдат: потери и усталость намного ниже, но противник продвигается быстрее.",
        _ => "Наступать: так можно взять регионы, но потери и усталость выше.",
    };

    void RegionRow(FrontRegionSnapshot r, string text, string? button, string? command, Color? color = null)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        var name = new Button { Text = r.Name, Flat = true, FocusMode = FocusModeEnum.None, TooltipText = "Показать на карте" };
        name.AddThemeFontSizeOverride("font_size", 13);
        name.AddThemeColorOverride("font_color", color ?? UiTheme.TextPrimary);
        name.Pressed += () => Command?.Invoke("show:" + r.Id);
        row.AddChild(name);
        var label = UiTheme.Text(text, 12, null, UiTheme.TextMuted);
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        label.VerticalAlignment = VerticalAlignment.Center;
        label.ClipText = true;
        row.AddChild(label);
        if (button != null && command != null)
        {
            var b = new Button { Text = button, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(90, 26) };
            b.AddThemeFontSizeOverride("font_size", 12);
            b.Pressed += () => Command?.Invoke(command);
            row.AddChild(b);
        }
        _content.AddChild(row);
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

    void ActionRow(string title, string text, string? button, string? command, bool critical = false, bool good = false)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", 0);
        column.AddChild(UiTheme.Text(title, 14, UiTheme.SemiBold, good ? Good : UiTheme.TextPrimary));
        column.AddChild(Wrapped(text, 12, UiTheme.TextMuted));
        row.AddChild(column);
        if (button != null && command != null)
        {
            var b = new Button { Text = button, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(110, 30) };
            b.AddThemeFontSizeOverride("font_size", 13);
            if (critical)
                b.AddThemeColorOverride("font_color", UiTheme.Critical);
            b.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            b.Pressed += () => Command?.Invoke(command);
            row.AddChild(b);
        }
        _content.AddChild(row);
    }

    /// <summary>Точка в конце предложения, если её ещё нет (числа вида «27,8 тыс.» уже кончаются точкой).</summary>
    static string Sentence(string text) => text.EndsWith('.') ? text : text + ".";

    void Section(string text) => _content.AddChild(UiTheme.Text(text, 11, UiTheme.MapCountryFont, UiTheme.Accent));

    string CountryName(string id) => _data.Countries.Countries.FirstOrDefault(c => c.Id == id)?.Name ?? id;

    static Label Wrapped(string text, int size, Color color)
    {
        var label = UiTheme.Text(text, size, null, color);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }
}
