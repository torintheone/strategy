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
        Section("Командующий");
        if (room.Commander is { } c)
        {
            var row = Kit.Row(16);
            Content.AddChild(row);
            var portrait = new Portrait { CustomMinimumSize = new Vector2(84, 108), SizeFlagsVertical = SizeFlags.ShrinkBegin };
            portrait.Show(room.Country, PortraitRoles.Military, c.Female, c.Age, c.Id);
            row.AddChild(portrait);
            var column = Kit.Column(2);
            column.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            row.AddChild(column);
            column.AddChild(Kit.Wrapped(c.Name, 19, null, UiTheme.SemiBold));
            column.AddChild(Kit.Muted($"{Fmt.Plural(c.Age, "год", "года", "лет")}, на посту с {Fmt.Date(c.Since)}"));
            column.AddChild(Kit.Wrapped($"{Capital(CommanderModel.TalentWord(c.Talent))} полководец: сила армии {Fmt.Signed(s.Talent * (c.Talent - 50) / 50 * 100, 0)}%"));
            column.AddChild(Kit.Muted($"Регионов взято {c.Captured}, потеряно {c.Lost}"));
            AddMeter("Талант", c.Talent, UiTheme.Accent);
            AddMeter("Лояльность", c.Loyalty, c.Loyalty < s.DangerLoyalty ? UiTheme.Critical : Good);
            AddMeter("Известность", c.Fame, c.Fame > s.DangerFame ? UiTheme.Critical : UiTheme.TextSecondary, "Отставка известного генерала обижает силовиков.");
            AddMeter("Амбиции", c.Ambition, UiTheme.TextSecondary);
            if (c.Danger > 0.05)
                Content.AddChild(Kit.Wrapped($"Знаменит и нелоялен: может взять власть сам (опасность {Fmt.Number(c.Danger * 100, 0)} из 100). Наградите его или смените.", Kit.Body, UiTheme.Critical));
        }
        var buttons = Kit.Row(8);
        buttons.AddChild(Action("Наградить", "reward", room.CanReward,
            $"Орден и премия: лояльность +{Fmt.Number(s.RewardLoyalty, 0)}, но и известность +{Fmt.Number(s.RewardFame, 0)}. " +
            $"Стоит {Fmt.Number(s.RewardCost, 2)}% ВВП, не чаще раза в {Fmt.Plural(s.RewardMonths, "месяц", "месяца", "месяцев")}."));
        buttons.AddChild(Action("Сменить", "candidates", room.CanReplace && room.Candidates.Count == 0,
            $"Выбрать нового командующего из трёх генералов. Отставка известного генерала (известность выше {Fmt.Number(s.ReplaceFame, 0)}) " +
            $"обижает силовиков и стоит популярности главы. Не чаще раза в {Fmt.Plural(s.ReplaceMonths, "месяц", "месяца", "месяцев")}."));
        Content.AddChild(buttons);
        if (room.Candidates.Count == 0)
            return;
        Section("Кандидаты");
        for (var i = 0; i < room.Candidates.Count; i++)
        {
            var x = room.Candidates[i];
            ActionRow($"{x.Name}, {Fmt.Plural(x.Age, "год", "года", "лет")}",
                $"{Capital(CommanderModel.TalentWord(x.Talent))}: талант {Fmt.Number(x.Talent, 0)}, лояльность {Fmt.Number(x.Loyalty, 0)}, " +
                $"известность {Fmt.Number(x.Fame, 0)}, амбиции {Fmt.Number(x.Ambition, 0)}.",
                room.CanReplace ? "Назначить" : null, "appoint:" + i);
        }
        ActionRow("Оставить прежнего", "Кандидаты уйдут.", "Оставить", "appoint:none");
    }

    void RenderSupport(WarRoomSnapshot room)
    {
        var s = _data.WarSupportBalance;
        if (room.Threats.Count + room.ForeignBases.Count > 0)
        {
            Section("Рядом с нами");
            foreach (var x in room.Threats)
                CountryRow(x.Country, $"учения у нашей границы до {Fmt.Date(x.Until)}", null, "", UiTheme.Accent);
            foreach (var x in room.ForeignBases)
                CountryRow(x.Country, x.Host == room.Country ? "военная база на нашей земле" : $"военная база у соседа: {CountryName(x.Host)}", null, "");
        }

        Section("Чужие войны");
        if (room.ForeignWars.Count == 0)
            Content.AddChild(Kit.Muted("Сейчас в мире нет войн, в которых мы не участвуем."));
        foreach (var f in room.ForeignWars)
        {
            Content.AddChild(Kit.Wrapped($"{CountryName(f.Attacker)} против страны {Fmt.Quote(CountryName(f.Defender))}", 17, null, UiTheme.SemiBold));
            Content.AddChild(Kit.Muted($"С {Fmt.Date(f.Start)}, перевес у {(f.Ratio >= 1 ? "нападающих" : "обороняющихся")}: {Fmt.Number(f.Ratio, 1)} : 1"));
            foreach (var recipient in new[] { f.Attacker, f.Defender })
            {
                if (f.Recipient != null && f.Recipient != recipient)
                    continue;
                Content.AddChild(Kit.Line((f.Recipient != null ? "Помогаем стране " : "Помочь стране ") + Fmt.Quote(CountryName(recipient)), Kit.Body, UiTheme.TextSecondary));
                var line = Kit.Row(6);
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
                Content.AddChild(line);
            }
        }

        Section("Учения у границы");
        Content.AddChild(Kit.Hint(Kit.Muted($"Давление на соседа без войны: {Fmt.Plural(s.ExerciseMonths, "месяц", "месяца", "месяцев")}, отношения −{Fmt.Number(s.ExerciseRelations, 0)}, цена {Fmt.Number(s.ExerciseCost, 2)}% ВВП."),
            $"Боевой дух +{Fmt.Number(s.ExerciseMorale, 0)}, популярность главы +{Fmt.Number(s.ExercisePopularity, 0)}; у соседа тревожатся инвесторы: премия за риск +{Fmt.Number(s.ExerciseSpread, 1)} п. п."));
        if (room.ExerciseTarget is { } target)
            Content.AddChild(Kit.Wrapped($"Идут у границы страны {Fmt.Quote(CountryName(target))} до {Fmt.Date(room.ExerciseUntil!.Value)}.", Kit.Body, Good));
        foreach (var n in room.Neighbors.Where(_ => room.ExerciseTarget == null).Take(8))
            CountryRow(n.Id, n.Allowed ? $"отношения {Fmt.Signed(n.Relations, 0)}" : n.Reason, n.Allowed ? "Учения" : null, "exercise:" + n.Id);

        Section("Базы у союзников");
        Content.AddChild(Kit.Hint(Kit.Muted($"База стоит {Fmt.Number(s.BaseCost, 2)}% ВВП в год и защищает союзника нашей армией."),
            "С хозяином отношения крепнут, его недругам база не нравится."));
        if (room.Bases.Count == 0)
            Content.AddChild(Kit.Muted("Союзников нет: базу пускают только члены нашего военного блока или страны с военным союзом."));
        foreach (var b in room.Bases.Take(12))
            CountryRow(b.Host, b.Open ? "наша база открыта" : b.Allowed ? $"отношения {Fmt.Signed(b.Relations, 0)}" : b.Reason,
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
        var b = Kit.Push(text, () => Command?.Invoke(command));
        (b.Disabled, b.TooltipText, b.SizeFlagsHorizontal) = (!enabled, tooltip, SizeFlags.ExpandFill);
        return b;
    }

    void CountryRow(string country, string text, string? button, string command, Color? color = null) =>
        Content.AddChild(CountryLink.Attach(Kit.ActionRow(CountryName(country), text, button != null ? Kit.Push(button, () => Command?.Invoke(command), 110) : null, color), country));

    static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
