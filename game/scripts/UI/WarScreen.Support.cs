using Godot;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Military;
using Politeconomy.Sim.Portraits;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Экран «Война», часть 10.5: командующий (качества, опасность, наградить, сменить — из трёх кандидатов), чужие войны
/// (оружие, добровольцы, блокада одной из сторон), учения у границы соседа и базы у союзников.
/// </summary>
public partial class WarScreen
{
    /// <summary>Добавка к подписи состояния экрана: всё, что меняет разделы этой части.</summary>
    static void SupportState(ref HashCode state, WarRoomSnapshot room)
    {
        if (room.Commander is { } c)
        {
            state.Add(c.Id);
            state.Add(Math.Round(c.Loyalty / 2));
            state.Add(Math.Round(c.Fame / 2));
            state.Add(c.Captured);
            state.Add(c.Lost);
        }
        state.Add(room.Candidates.Count);
        state.Add(room.CanReplace);
        state.Add(room.CanReward);
        foreach (var f in room.ForeignWars)
        {
            state.Add(f.Id);
            state.Add(Math.Round(f.Ratio * 10));
            foreach (var kind in f.Aid)
                state.Add(kind);
            foreach (var o in f.Options)
                state.Add(o.Allowed);
        }
        state.Add(room.ExerciseTarget);
        foreach (var x in room.Threats)
            state.Add(x.Country);
        foreach (var x in room.ForeignBases)
        {
            state.Add(x.Country);
            state.Add(x.Host);
        }
        foreach (var n in room.Neighbors)
            state.Add(n.Allowed);
        foreach (var b in room.Bases)
        {
            state.Add(b.Host);
            state.Add(b.Open);
            state.Add(b.Allowed);
        }
    }

    void RenderCommander(WarRoomSnapshot room)
    {
        var s = _data.WarSupportBalance;
        Section("КОМАНДУЮЩИЙ");
        if (room.Commander is { } c)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 12);
            var portrait = new Portrait { CustomMinimumSize = new Vector2(64, 80), SizeFlagsVertical = SizeFlags.ShrinkBegin };
            portrait.Show(room.Country, PortraitRoles.Military, c.Female, c.Age, c.Id);
            row.AddChild(portrait);
            var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            column.AddThemeConstantOverride("separation", 2);
            column.AddChild(UiTheme.Text($"{c.Name}, {Fmt.Plural(c.Age, "год", "года", "лет")}", 15, UiTheme.SemiBold, UiTheme.TextPrimary));
            column.AddChild(Wrapped($"{Capital(CommanderModel.TalentWord(c.Talent))} полководец: сила армии в боях {Fmt.Signed(s.Talent * (c.Talent - 50) / 50 * 100, 0)}%. " +
                                    $"На посту с {Fmt.Date(c.Since)}; регионов взято — {c.Captured}, потеряно — {c.Lost}.", 12, UiTheme.TextMuted));
            foreach (var (label, value, color) in new[]
                     {
                         ("Талант", c.Talent, UiTheme.Accent),
                         ("Лояльность правительству", c.Loyalty, c.Loyalty < s.DangerLoyalty ? UiTheme.Critical : Good),
                         ("Известность в стране", c.Fame, c.Fame > s.DangerFame ? UiTheme.Critical : UiTheme.TextSecondary),
                         ("Амбиции", c.Ambition, UiTheme.TextSecondary),
                     })
            {
                var meter = new Meter();
                meter.Show(label, value, color);
                column.AddChild(meter);
            }
            row.AddChild(column);
            _content.AddChild(row);
            if (c.Danger > 0.05)
                _content.AddChild(Wrapped($"Опасен: знаменит и нелоялен — может взять власть сам (опасность {Fmt.Number(c.Danger * 100, 0)} из 100). " +
                                          "Наградите его или смените, пока не поздно.", 13, UiTheme.Critical));
        }
        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 6);
        buttons.AddChild(Action("Наградить", "reward", room.CanReward,
            $"Орден и премия: лояльность +{Fmt.Number(s.RewardLoyalty, 0)}, но и известность +{Fmt.Number(s.RewardFame, 0)}. " +
            $"Стоит {Fmt.Number(s.RewardCost, 2)}% ВВП, не чаще раза в {Fmt.Plural(s.RewardMonths, "месяц", "месяца", "месяцев")}."));
        buttons.AddChild(Action("Сменить…", "candidates", room.CanReplace && room.Candidates.Count == 0,
            $"Выбрать нового командующего из трёх генералов. Отставка известного генерала (известность выше {Fmt.Number(s.ReplaceFame, 0)}) " +
            $"обижает силовиков и стоит популярности главы. Не чаще раза в {Fmt.Plural(s.ReplaceMonths, "месяц", "месяца", "месяцев")}."));
        _content.AddChild(buttons);
        if (room.Candidates.Count == 0)
            return;
        _content.AddChild(UiTheme.Text("Кандидаты", 15, UiTheme.SemiBold, UiTheme.TextPrimary));
        for (var i = 0; i < room.Candidates.Count; i++)
        {
            var x = room.Candidates[i];
            ActionRow($"{x.Name}, {Fmt.Plural(x.Age, "год", "года", "лет")}",
                $"{Capital(CommanderModel.TalentWord(x.Talent))}: талант {Fmt.Number(x.Talent, 0)}, лояльность {Fmt.Number(x.Loyalty, 0)}, " +
                $"известность {Fmt.Number(x.Fame, 0)}, амбиции {Fmt.Number(x.Ambition, 0)}.",
                room.CanReplace ? "Назначить" : null, "appoint:" + i);
        }
        ActionRow("Оставить прежнего", "Кандидаты уйдут, командующий останется на посту.", "Оставить", "appoint:none");
    }

    void RenderSupport(WarRoomSnapshot room)
    {
        var s = _data.WarSupportBalance;
        Section("ЧУЖИЕ ВОЙНЫ");
        if (room.ForeignWars.Count == 0)
            _content.AddChild(Wrapped("Сейчас в мире нет войн, в которых мы не участвуем.", 12, UiTheme.TextMuted));
        foreach (var f in room.ForeignWars)
        {
            _content.AddChild(UiTheme.Text($"{CountryName(f.Attacker)} против страны {Fmt.Quote(CountryName(f.Defender))}", 14, UiTheme.SemiBold, UiTheme.TextPrimary));
            var helping = f.Recipient != null
                ? $" Мы помогаем стране {Fmt.Quote(CountryName(f.Recipient))}: {string.Join(", ", f.Aid.Select(WarSupport.KindName))}."
                : "";
            _content.AddChild(Wrapped($"С {Fmt.Date(f.Start)}. Соотношение сил {Fmt.Number(f.Ratio, 1)} : 1 в пользу " +
                                      $"{(f.Ratio >= 1 ? "нападающих" : "обороняющихся")}.{helping}", 12, UiTheme.TextMuted));
            foreach (var recipient in new[] { f.Attacker, f.Defender })
            {
                if (f.Recipient != null && f.Recipient != recipient)
                    continue;
                var line = new HBoxContainer();
                line.AddThemeConstantOverride("separation", 6);
                var name = UiTheme.Text("За " + Fmt.Quote(CountryName(recipient)) + ":", 12, null, UiTheme.TextSecondary);
                name.CustomMinimumSize = new Vector2(130, 0);
                name.ClipText = true;
                name.VerticalAlignment = VerticalAlignment.Center;
                line.AddChild(name);
                foreach (var kind in WarSupport.Kinds)
                {
                    var on = f.Aid.Contains(kind) && f.Recipient == recipient;
                    var option = f.Options.FirstOrDefault(o => o.Recipient == recipient && o.Kind == kind);
                    var title = kind switch { WarSupport.Arms => "Оружие", WarSupport.Volunteers => "Добровольцы", _ => "Блокада" };
                    var hint = AidHint(kind, s) + (option is { Allowed: false } && !on ? "\nСейчас нельзя: " + option.Reason : "");
                    var b = Action(on ? title + " ✓" : title, on ? $"stopaid:{f.Id}:{kind}" : $"aid:{f.Id}:{recipient}:{kind}",
                        on || option?.Allowed == true, on ? "Идёт. Нажмите, чтобы прекратить.\n" + hint : hint);
                    if (on)
                        b.AddThemeColorOverride("font_color", Good);
                    line.AddChild(b);
                }
                _content.AddChild(line);
            }
        }

        if (room.Threats.Count + room.ForeignBases.Count > 0)
        {
            Section("РЯДОМ С НАМИ");
            foreach (var x in room.Threats)
                CountryRow(x.Country, $"проводит учения у нашей границы — до {Fmt.Date(x.Until)}", null, "", UiTheme.Accent);
            foreach (var x in room.ForeignBases)
                CountryRow(x.Country, x.Host == room.Country ? "военная база на нашей земле" : $"военная база у соседа: {CountryName(x.Host)}", null, "");
        }

        Section("УЧЕНИЯ У ГРАНИЦЫ");
        _content.AddChild(Wrapped($"Давление на соседа без войны: {Fmt.Plural(s.ExerciseMonths, "месяц", "месяца", "месяцев")} учений, боевой дух +{Fmt.Number(s.ExerciseMorale, 0)}, " +
                                  $"популярность главы +{Fmt.Number(s.ExercisePopularity, 0)}; у соседа тревожатся инвесторы (премия за риск +{Fmt.Number(s.ExerciseSpread, 1)} п. п.), " +
                                  $"отношения −{Fmt.Number(s.ExerciseRelations, 0)}. Стоит {Fmt.Number(s.ExerciseCost, 2)}% ВВП.", 12, UiTheme.TextMuted));
        if (room.ExerciseTarget is { } target)
            _content.AddChild(Wrapped($"Идут учения у границы страны {Fmt.Quote(CountryName(target))} — до {Fmt.Date(room.ExerciseUntil!.Value)}.", 13, Good));
        foreach (var n in room.Neighbors.Where(n => n.Allowed || n.Id != room.ExerciseTarget).Take(8))
            CountryRow(n.Id, $"отношения {Fmt.Signed(n.Relations, 0)}" + (n.Allowed ? "" : " · " + n.Reason), n.Allowed ? "Учения" : null, "exercise:" + n.Id);

        Section("БАЗЫ У СОЮЗНИКОВ");
        _content.AddChild(Wrapped($"База стоит {Fmt.Number(s.BaseCost, 2)}% ВВП в год. С хозяином отношения крепнут, его недругам она не нравится; " +
                                  "если на союзника нападут, наш гарнизон воюет за него в полную силу, как главная сторона.", 12, UiTheme.TextMuted));
        if (room.Bases.Count == 0)
            _content.AddChild(Wrapped("Союзников нет: базу пускают только члены нашего военного блока или страны с военным союзом.", 12, UiTheme.TextMuted));
        foreach (var b in room.Bases.Take(12))
            CountryRow(b.Host, b.Open ? "наша база открыта" : $"отношения {Fmt.Signed(b.Relations, 0)}" + (b.Allowed ? "" : " · " + b.Reason),
                b.Open ? "Закрыть" : b.Allowed ? "Открыть" : null, (b.Open ? "unbase:" : "base:") + b.Host, b.Open ? Good : null);
    }

    static string AidHint(string kind, Politeconomy.Sim.Data.WarSupportBalance s) => kind switch
    {
        WarSupport.Arms => $"Поставки оружия: оснащение получателя растёт, а наши расходы на оборону — на {Fmt.Number(s.ArmsSpending, 1)}% ВВП. " +
                           $"Отношения с его противником −{Fmt.Number(s.ArmsRelations, 0)}.",
        WarSupport.Volunteers => $"Добровольцы: {Fmt.Number(s.VolunteersCommit * 100, 0)}% силы нашей армии воюет за получателя. Наши солдаты гибнут, " +
                                 $"усталость растёт. Отношения с его противником −{Fmt.Number(s.VolunteersRelations, 0)}.",
        _ => $"Морская блокада противника: его рост {Fmt.Signed(s.BlockadeGrowth, 1)} п. п., инвесторы бегут, оснащение тает. Нужна армия и флот не слабее, " +
             $"чем у него. Наши расходы на оборону +{Fmt.Number(s.BlockadeSpending, 2)}% ВВП, отношения с ним −{Fmt.Number(s.BlockadeRelations, 0)}.",
    };

    Button Action(string text, string command, bool enabled, string tooltip)
    {
        var b = new Button { Text = text, FocusMode = FocusModeEnum.None, TooltipText = tooltip, Disabled = !enabled, CustomMinimumSize = new Vector2(0, 28) };
        b.AddThemeFontSizeOverride("font_size", 12);
        b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        b.Pressed += () => Command?.Invoke(command);
        return b;
    }

    void CountryRow(string country, string text, string? button, string command, Color? color = null)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        var name = UiTheme.Text(CountryName(country), 13, UiTheme.SemiBold, color ?? UiTheme.TextPrimary);
        name.CustomMinimumSize = new Vector2(150, 0);
        name.ClipText = true;
        name.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(name);
        var label = UiTheme.Text(text, 12, null, UiTheme.TextMuted);
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        label.VerticalAlignment = VerticalAlignment.Center;
        label.ClipText = true;
        label.TooltipText = text;
        label.MouseFilter = MouseFilterEnum.Pass;
        row.AddChild(label);
        if (button != null)
        {
            var b = new Button { Text = button, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(90, 26) };
            b.AddThemeFontSizeOverride("font_size", 12);
            b.Pressed += () => Command?.Invoke(command);
            row.AddChild(b);
        }
        _content.AddChild(row);
    }

    static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
