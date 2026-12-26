using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Military;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Экран «Война» (V): панель справа, карта слева — в режиме «Войны». Вкладки «Фронт», «Армия», «Командующий» и «За рубежом».
/// Армия и мобилизация (нет, частичная, всеобщая —
/// с ценой), военное положение; по каждой нашей войне — силы, потери, усталость, приказы на направлениях (наступать,
/// держать оборону, отходить), главный удар (регион противника: кнопкой в списке или щелчком по карте), наши регионы
/// под угрозой. Мир и перемирие — на вкладке «Войны» в «Дипломатии».
/// </summary>
public partial class WarScreen : SidePanel
{
    static Color Good => UiTheme.Good;

    GameData _data = null!;
    string? _shown;
    WarRoomSnapshot? _room;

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
        InitPanel([("front", "Фронт"), ("army", "Армия"), ("commander", "Командующий"), ("abroad", "За рубежом")], "army");
    }

    public void Open(WorldSnapshot snapshot)
    {
        Visible = true;
        _shown = null;
        Tabs.Active = snapshot.WarRoom?.AtWar == true ? "front" : "army";
        ScrollToTop();
        Refresh(snapshot);
        AnimateIn(new Vector2(Size.X, 0));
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

    protected override void Redraw()
    {
        if (_room != null)
            Render(_room);
    }

    void Render(WarRoomSnapshot room)
    {
        Kit.Clear(Content);
        SetHeader("Война", room.AtWar ? "Щёлкните регион противника на линии фронта, чтобы направить туда главный удар."
            : "Мы ни с кем не воюем. Объявить войну можно в «Дипломатии».");
        Tabs.SetVisible("front", room.AtWar);
        if (!Tabs.Has(Tabs.Active))
            Tabs.Active = "army";
        switch (Tabs.Active)
        {
            case "front":
                foreach (var war in room.Wars)
                    RenderWar(room, war);
                Section("Мир и перемирие");
                ActionRow("Переговоры", "Счёт войны, условия мира и предложения противника.", "Открыть", "diplomacy");
                break;
            case "army":
                RenderArmy(room);
                break;
            case "commander":
                RenderCommander(room);
                break;
            default:
                RenderSupport(room);
                break;
        }
    }

    void AddMeter(string label, double value, Color color, string tooltip = "")
    {
        var meter = new Meter { TooltipText = tooltip, MouseFilter = MouseFilterEnum.Pass };
        meter.Show(label, value, color);
        Content.AddChild(meter);
    }

    void RenderArmy(WarRoomSnapshot room)
    {
        var c = _data.WarCommandBalance;
        var facts = Kit.Row(20);
        Content.AddChild(facts);
        facts.AddChild(Kit.Fact("Сейчас в армии", Fmt.People(room.Soldiers)));
        facts.AddChild(Kit.Fact("В мирное время", Fmt.People(room.Base)));
        AddMeter("Сила армии", room.Strength, UiTheme.Accent, "У сильнейшей армии мира — 100");
        AddMeter("Боевой дух", room.Morale, UiTheme.Info);
        AddMeter("Усталость от войны", room.Exhaustion, room.Exhaustion > 50 ? UiTheme.Critical : UiTheme.TextSecondary);

        Section("Мобилизация");
        var buttons = Kit.Row(6);
        for (var level = 0; level <= 2; level++)
            buttons.AddChild(Toggle(level switch { 0 => "Нет", 1 => "Частичная", _ => "Всеобщая" }, room.Mobilization == level, "mobilize:" + level,
                level switch
                {
                    0 => "Воюет только мирная армия; призванные возвращаются домой.",
                    1 => $"Армия вырастет в {Fmt.Number(WarCommand.Target(_data, 1), 0)} раза за {_data.WarBalance.MobilizationMonths} месяцев. Так страны воюют без особого решения.",
                    _ => $"Армия вырастет в {Fmt.Number(WarCommand.Target(_data, 2), 0)} раза. Больше солдат — но меньше рабочих рук, а за границу уезжает вдвое больше мужчин.",
                }));
        Content.AddChild(buttons);
        Content.AddChild(Kit.Wrapped($"Цель — {Fmt.People(room.MobilizationTarget)} солдат", Kit.Body));
        if (room.MobilizedShare > 0)
            Content.AddChild(Kit.Muted($"Мобилизовано {Fmt.Number(room.MobilizedShare * 100, 1)}% населения: выпуск ниже на {Fmt.Number(room.OutputLoss, 1)}%, настроение всех классов −{Fmt.Number(room.MoodLoss, 1)}." +
                                       (room.Fled >= 1000 ? Sentence($" От призыва уехали {Fmt.People(room.Fled)}") : "")));

        Section("Военное положение");
        var effects = $"Комендантский час, цензура, запрет митингов и выезда мужчин.\nУсталость от войны растёт на {Fmt.Number((1 - c.MartialExhaustion) * 100, 0)}% медленнее, " +
                      $"боевой дух +{Fmt.Number(c.MartialMorale, 0)}, удар войны по экономике вдвое слабее.\nВыборы откладываются, свободы и демократия ниже, образованные горожане и бизнес недовольны.\n" +
                      "С концом войны снимается само.";
        var (title, text, button, command) = room.Martial ? ("Действует", "С концом войны снимется само.", "Отменить", "martial:off")
            : room.MartialBill ? ("Закон готовится", "Через месяц его проголосует парламент.", (string?)null, (string?)null)
            : room.MartialReason.Length > 0 ? ("Не введено", room.MartialReason, null, null)
            : ("Не введено", "Армия воюет дольше, но свобод меньше, а выборы откладываются. Нужен закон.", "Ввести", "martial:on");
        ActionRow(title, text, button, command, critical: !room.Martial, good: room.Martial, tooltip: effects);
    }

    void RenderWar(WarRoomSnapshot room, WarFrontSnapshot war)
    {
        Section(CountryName(war.Enemy));
        var ratio = war.Ours / Math.Max(1e-9, war.Theirs);
        var facts = Kit.Row(16);
        Content.AddChild(facts);
        facts.AddChild(Kit.Fact("Силы", $"{Fmt.Number(ratio, 1)} : 1", ratio >= 1 ? "перевес у нас" : "перевес у них", ratio >= 1 ? Good : UiTheme.Critical));
        facts.AddChild(Kit.Fact("Наши потери", Fmt.People(war.OurLosses), "их: " + Fmt.People(war.TheirLosses)));
        facts.AddChild(Kit.Fact("Усталость", Fmt.Number(war.OurExhaustion, 0), "их: " + Fmt.Number(war.TheirExhaustion, 0)));
        var sides = (war.Allies.Count > 0 ? $" С нами: {string.Join(", ", war.Allies.Select(CountryName))}." : "") +
                    (war.Enemies.Count > 1 ? $" Против нас: {string.Join(", ", war.Enemies.Select(CountryName))}." : "");
        Content.AddChild(Kit.Muted($"С {Fmt.Date(war.Start)}, мы {(war.Side == 1 ? "нападаем" : "обороняемся")}.{sides}"));

        if (war.Directions.Count == 0)
            Content.AddChild(Kit.Wrapped("Линии фронта нет: наши земли с противником не соприкасаются.", Kit.Body, UiTheme.TextMuted));
        foreach (var d in war.Directions)
        {
            Section(war.Directions.Count > 1 ? "Приказ: " + CountryName(d.Enemy) : "Приказ на фронте");
            var buttons = Kit.Row(6);
            foreach (var stance in WarCommand.Stances)
                buttons.AddChild(Toggle(stance switch { WarCommand.Defend => "Держаться", WarCommand.Withdraw => "Отходить", _ => "Наступать" },
                    d.Stance == stance, $"order:{war.Id}:{d.Enemy}:{stance}", StanceHint(stance)));
            Content.AddChild(buttons);
            Content.AddChild(Kit.Muted($"Регионов на фронте: {d.Regions}. Мы продвинулись до {WarFront.Progress(d.Advance)}, противник — до {WarFront.Progress(d.Pressure)}."));
        }

        Section("Главный удар");
        var strike = war.Strike is { } s ? war.Targets.FirstOrDefault(t => t.Id == s) : null;
        if (strike != null)
            ActionRow(strike.Name, $"Туда идёт в {Fmt.Number(_data.WarCommandBalance.Strike, 0)} раза больше сил, продвижение {WarFront.Progress(strike.Progress)}. " +
                                   $"Потери выше на {Fmt.Number((_data.WarCommandBalance.StrikeLosses - 1) * 100, 0)}%.", "Снять", $"unstrike:{war.Id}", good: true);
        else
            Content.AddChild(Kit.Muted("Не выбран: силы делятся по фронту поровну. Выберите регион здесь или на карте."));
        var goal = war.Goal.ToHashSet(StringComparer.Ordinal);
        foreach (var t in war.Targets.Where(t => t.Id != war.Strike).Take(5))
            RegionRow(t, $"продвижение {WarFront.Progress(t.Progress)}" + (goal.Contains(t.Id) ? ", спорный" : ""), "Ударить", $"strike:{war.Id}:{t.Id}");

        var threatened = war.Threatened.Where(t => t.Progress > 0).Take(5).ToList();
        if (threatened.Count == 0)
            return;
        Section("Под угрозой");
        foreach (var t in threatened)
            RegionRow(t, $"противник прошёл {WarFront.Progress(t.Progress)}", null, null, UiTheme.Critical);
    }

    static string StanceHint(string stance) => stance switch
    {
        WarCommand.Defend => "Не наступать здесь: силы уходят на другие направления, оборона крепче, потери и усталость ниже.",
        WarCommand.Withdraw => "Отходить, сберегая солдат: потери и усталость намного ниже, но противник продвигается быстрее.",
        _ => "Наступать: так можно взять регионы, но потери и усталость выше.",
    };

    /// <summary>Регион на фронте: щелчок по названию показывает его на карте.</summary>
    void RegionRow(FrontRegionSnapshot r, string text, string? button, string? command, Color? color = null)
    {
        var row = Kit.Row(8);
        var name = Kit.ListRow(() => Command?.Invoke("show:" + r.Id), false, 2);
        name.TooltipText = "Показать на карте";
        var column = Kit.Column(0);
        name.Body.AddChild(column);
        column.AddChild(Kit.Line(r.Name, 17, color, UiTheme.Medium));
        column.AddChild(Kit.Line(text, Kit.Note, UiTheme.TextMuted));
        name.PassMouse();
        row.AddChild(name);
        if (button != null && command != null)
            row.AddChild(Kit.Push(button, () => Command?.Invoke(command), 110));
        Content.AddChild(row);
    }

    Button Toggle(string text, bool on, string command, string tooltip) => Kit.Choice(text, on, tooltip, () => Command?.Invoke(command));

    void ActionRow(string title, string text, string? button, string? command, bool critical = false, bool good = false, string tooltip = "")
    {
        var row = Kit.ActionRow(title, text, button != null && command != null ? Kit.Push(button, () => Command?.Invoke(command), 120, critical: critical) : null, good ? Good : null);
        row.TooltipText = tooltip;
        Content.AddChild(row);
    }

    /// <summary>Точка в конце предложения, если её ещё нет (числа вида «27,8 тыс.» уже кончаются точкой).</summary>
    static string Sentence(string text) => text.EndsWith('.') ? text : text + ".";

    string CountryName(string id) => _data.Countries.Countries.FirstOrDefault(c => c.Id == id)?.Name ?? id;
}
