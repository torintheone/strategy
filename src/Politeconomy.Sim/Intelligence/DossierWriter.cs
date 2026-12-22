using Politeconomy.Sim.Ai;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Diplomacy;
using Politeconomy.Sim.Government;
using Politeconomy.Sim.Military;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Intelligence;

/// <summary>
/// Что узнала разведка — словами, на день сбора: официальные цифры против настоящих, армия, планы войны (та же оценка, по
/// которой решает ИИ), законы в подготовке, министры, угроза власти, чужие сети. MODEL.md, «Разведка».
/// </summary>
public static class DossierWriter
{
    static readonly string[] Figures = ["gdp_growth_pct", "inflation_pct", "unemployment_pct", "approval_pct", "crime_index"];

    public static Dossier Write(World world, string me, string target, double network)
    {
        var levels = world.Data.IntelligenceBalance.DossierLevels;
        var dossier = new Dossier { Date = world.Date, Network = network };
        dossier.Sections.Add(new DossierSection("Планы войны", War(world, me, target)));
        dossier.Sections.Add(new DossierSection("Цифры властей и настоящие", Official(world, target)));
        dossier.Sections.Add(new DossierSection("Армия", Army(world, target)));
        if (network >= levels[1])
        {
            dossier.Sections.Add(new DossierSection("Законы в подготовке", Bills(world, target)));
            dossier.Sections.Add(new DossierSection("Слабые места правительства", Ministers(world, target)));
        }
        if (network >= levels[2])
        {
            dossier.Sections.Add(new DossierSection("Крепко ли держится власть", Power(world, target)));
            dossier.Sections.Add(new DossierSection("Их разведка", Spies(world, me, target)));
        }
        return dossier;
    }

    static List<string> War(World world, string me, string target)
    {
        var lines = new List<string>();
        var b = world.Data.WarBalance;
        var names = (IEnumerable<string> ids) => string.Join(", ", ids.Select(id => world[id].Name));
        if (WarModel.WarBetween(world, target, me) != null)
            lines.Add("Страна уже воюет с нами.");
        else if (world.Ai?.Countries.GetValueOrDefault(target) is { } ai && world.War != null)
        {
            var wanted = AiWar.Candidates(world, target).ToList();
            var plan = wanted.Contains(me) ? AiWar.Weigh(world, world[target], ai, me) : null;
            if (WarModel.AtWar(world, target))
                lines.Add("На нас не нападёт, пока не закончит нынешнюю войну.");
            else if (world.War.Armies[target].Exhaustion > 20)
                lines.Add("Устала от прошлой войны и новой пока не начнёт.");
            else if (plan is { Attacks: true } p)
                lines.Add($"Готовит нападение на нас: перевес сил {Fmt.Number(p.Ratio, 1)} : 1, ему хватает {Fmt.Number(p.Need, 1)} : 1. Удар возможен в любой месяц.");
            else if (plan is { } weak)
                lines.Add(weak.Ratio < weak.Need
                    ? $"Считает нас целью, но нападать не решается: перевес сил {Fmt.Number(weak.Ratio, 1)} : 1, а нужен {Fmt.Number(weak.Need, 1)} : 1."
                    : "Считает нас целью, но война ему сейчас невыгодна.");
            else
                lines.Add(wanted.Contains(me) ? "Считает нас целью, но напасть сейчас не может или боится." : "Нападать на нас не собирается.");
            if (!WarModel.AtWar(world, target) && world.War.Armies[target].Exhaustion <= 20)
            {
                var others = wanted.Where(x => x != me && AiWar.Weigh(world, world[target], ai, x) is { Attacks: true }).ToList();
                if (others.Count > 0)
                    lines.Add($"Готов напасть на другие страны: {names(others)}.");
            }
        }
        var allies = WarModel.Defenders(world, me, target).Where(x => x != target)
            .OrderByDescending(x => WarModel.Strength(world, x)).ThenBy(x => x, StringComparer.Ordinal).ToList();
        lines.Add(allies.Count > 0 ? $"Если нападём мы, за эту страну вступятся: {names(allies.Take(8))}{(allies.Count > 8 ? $" и ещё {allies.Count - 8}" : "")}." : "Если нападём мы, за эту страну никто не вступится.");
        return lines;
    }

    /// <summary>Насколько власти страны приукрашивают официальные цифры (доля).</summary>
    public static double OfficialSpin(World world, string target)
    {
        var b = world.Data.IntelligenceBalance;
        var country = world[target];
        if (country.Regime == Regime.Democracy)
            return 0;
        var corruption = country.Stat("corruption_index");
        return (country.Regime == Regime.Authoritarian ? b.OfficialAuthoritarian : b.OfficialHybrid)
               + b.OfficialCorruption * Math.Max(0, (double.IsFinite(corruption) ? corruption : 50) - 50) / 50;
    }

    static List<string> Official(World world, string target)
    {
        var spin = OfficialSpin(world, target);
        var lines = Compare(world, target, Figures, spin, "власти сообщают", "на деле");
        if (lines.Count == 0)
            lines.Add("Власти публикуют честные цифры.");
        return lines;
    }

    /// <summary>Строки «показатель: сообщают X, на деле Y» — только где разница видна в записи числа.</summary>
    static List<string> Compare(World world, string country, IEnumerable<string> stats, double spin, string said, string real)
    {
        var lines = new List<string>();
        if (spin <= 0)
            return lines;
        foreach (var id in stats)
        {
            var value = world[country].Stat(id);
            if (!double.IsFinite(value) || !MinistryReport.Spinnable(world.Data, id))
                continue;
            var def = world.Data.Indicator(id);
            var values = world.Countries.Select(c => c.Stat(id)).Where(double.IsFinite).Order().ToList();
            var shown = Fmt.Value(def.Format, MinistryReport.Reported(world.Data, id, value, values[values.Count / 2], spin), def.Unit);
            var truth = Fmt.Value(def.Format, value, def.Unit);
            if (shown != truth)
                lines.Add($"{def.Name}: {said} {shown}, {real} {truth}.");
        }
        return lines;
    }

    static List<string> Army(World world, string target)
    {
        if (world.War?.Armies.GetValueOrDefault(target) is not { } a)
            return ["Армии нет."];
        var strength = world[target].Stat("military_strength");
        var lines = new List<string>
        {
            $"В строю {Fmt.People(a.Soldiers)}, сила {Fmt.Number(double.IsFinite(strength) ? strength : 0, 0)} из 100, боевой дух {Fmt.Number(a.Morale, 0)}, усталость от войны {Fmt.Number(a.Exhaustion, 0)}.",
        };
        if (a.Commander is { } c)
            lines.Add($"Командующий — {c.Person.Name}: {CommanderModel.TalentWord(c.Talent)} полководец, лояльность правительству {Fmt.Number(c.Loyalty, 0)} из 100.");
        return lines;
    }

    static List<string> Bills(World world, string target)
    {
        var laws = world.Data.Laws.Laws.ToDictionary(l => l.Id, StringComparer.Ordinal);
        var lines = (world.Laws?.Countries.GetValueOrDefault(target)?.Bills ?? []).Where(x => x.Decided == null && laws.ContainsKey(x.Law))
            .Select(x => $"{laws[x.Law].Name}: готовят вариант {Fmt.Quote(laws[x.Law].Variants.FirstOrDefault(v => v.Id == x.Variant)?.Name ?? x.Variant)}, решение — {Fmt.MonthYear(x.Ready)}.")
            .ToList();
        return lines.Count > 0 ? lines : ["Новых законов правительство не готовит."];
    }

    static List<string> Ministers(World world, string target)
    {
        var g = world.Government![target];
        var lines = new List<string>();
        foreach (var post in world.Data.Government.Posts)
        {
            if (g.Minister(post.Id) is not { } m)
                continue;
            var faults = new List<string>();
            if (m.Corruption >= 65)
                faults.Add("берёт взятки");
            if (m.Loyalty < 35)
                faults.Add("нелоялен главе");
            if (m.Competence < 30)
                faults.Add("не справляется");
            if (faults.Count > 0)
                lines.Add($"{post.Name} {m.Name} — {string.Join(", ", faults)}.");
        }
        return lines.Count > 0 ? lines.Take(6).ToList() : ["Явных слабых мест среди министров нет."];
    }

    static List<string> Power(World world, string target)
    {
        if (world.Politics?.Countries.GetValueOrDefault(target) is not { } p)
            return ["Сведений нет."];
        var t = PowerModel.Estimate(world, world[target], p);
        // Вероятности — за месяц; игроку понятнее за год.
        var lines = new[] { ("военный переворот", t.MilitaryCoup), ("дворцовый переворот", t.PalaceCoup), ("революция", t.Revolution),
                ("вотум недоверия", t.NoConfidence), ("импичмент", t.Impeachment) }
            .Select(x => (x.Item1, Year: (1 - Math.Pow(1 - x.Item2, 12)) * 100)).Where(x => x.Year >= 1)
            .Select(x => $"Вероятность за год: {x.Item1} — {Fmt.Number(x.Year, 0)}%.").ToList();
        return lines.Count > 0 ? lines : ["Власть держится крепко: ни переворот, ни отставка ей не грозят."];
    }

    static List<string> Spies(World world, string me, string target)
    {
        var c = world.Intelligence![target];
        var size = c.Network(me);
        var lines = new List<string>
        {
            size >= 1 ? $"Сеть этой страны у нас — {Fmt.Number(size, 0)} из 100." : "Агентов этой страны у нас нет.",
            $"Сила службы {Fmt.Number(c.Service, 0)}, контрразведка {Fmt.Number(c.Counter, 0)} из 100.",
        };
        var others = c.Targets.Where(x => x != me).Select(x => world[x].Name).ToList();
        if (others.Count > 0)
            lines.Add($"Кроме нас, следит за странами: {string.Join(", ", others)}.");
        return lines;
    }

    /// <summary>Вердикт проверки министра словами.</summary>
    public static string Verdict(double spin) => spin switch
    {
        <= 0.005 => "докладывает честно",
        < 0.1 => "слегка приукрашивает доклады",
        < 0.2 => "заметно приукрашивает доклады",
        _ => "сильно искажает доклады",
    };

    /// <summary>Что нашла проверка министра: какие цифры его доклада расходятся с настоящими сейчас и берёт ли он взятки.</summary>
    public static List<string> MinisterLines(World world, string country, PostRecord post, Character minister, double spin)
    {
        var lines = Compare(world, country, post.Stats ?? [], spin, "в докладе", "на деле").Take(4).ToList();
        if (spin > 0.005 && lines.Count == 0)
            lines.Add("Сейчас это почти не меняет цифр в его докладе.");
        if (minister.Corruption >= 65)
            lines.Add("Есть свидетельства, что министр берёт взятки.");
        if (minister.Loyalty < 35)
            lines.Add("В частных разговорах ругает правительство: лояльность низкая.");
        return lines;
    }
}
