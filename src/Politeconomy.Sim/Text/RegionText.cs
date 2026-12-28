using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Regions;

namespace Politeconomy.Sim.Text;

/// <summary>Регион словами: для карточек, меню и экрана «Регионы».</summary>
public static class RegionText
{
    /// <summary>«на 17% ниже среднего», «как в среднем по стране», «в 2,4 раза выше среднего».</summary>
    public static string Income(double toAverage) => toAverage switch
    {
        >= 2 => $"в {Fmt.Number(toAverage, 1)}{Fmt.Nbsp}раза выше среднего",
        <= 0.5 => $"в {Fmt.Number(1 / toAverage, 1)}{Fmt.Nbsp}раза ниже среднего",
        _ when Math.Abs(toAverage - 1) < 0.02 => "как в среднем по стране",
        _ => $"на {Fmt.Number(Math.Abs(toAverage - 1) * 100, 0)}% {(toAverage > 1 ? "выше" : "ниже")} среднего",
    };

    /// <summary>Одна-две строки о жизни региона.</summary>
    public static string Life(RegionLife r) =>
        $"Доход {Income(r.Income)}, безработица {Fmt.Value("percent", r.Unemployment)}. Люди {PeopleText.Mood(r.Mood)}.";

    /// <summary>Чем известен регион: «металлургия, машиностроение»; пусто — ничем особенным.</summary>
    public static string Known(GameData data, RegionLife r) =>
        string.Join(", ", r.Known.Select(i => data.Industries.Industries[i].Name).Select(n => n.StartsWith("ИТ", StringComparison.Ordinal) ? n : char.ToLowerInvariant(n[0]) + n[1..]));

    /// <summary>Что даст помощь к концу срока; quality — сколько из неё доведёт до людей губернатор.</summary>
    public static string Gains(RegionProgramRecord p, double quality = 1)
    {
        var parts = new List<string> { $"настроение +{Fmt.Number(p.Mood, 0)}" };
        if (p.Unemployment > 0)
            parts.Add($"безработица {Fmt.Minus}{Fmt.Number(p.Unemployment * quality, 1)}{Fmt.Nbsp}п.{Fmt.Nbsp}п.");
        if (p.Income > 0)
            parts.Add($"доход +{Fmt.Number(p.Income * quality * 100, 1)}%");
        return string.Join(", ", parts);
    }

    /// <summary>Сколько из этого останется после окончания.</summary>
    public static string Keeps(RegionProgramRecord p) => p.Keep switch
    {
        <= 0 => "Когда выплаты кончатся, всё вернётся как было.",
        >= 1 => "Сделанное останется навсегда.",
        _ => $"Потом останется {Fmt.Number(p.Keep * 100, 0)}% сделанного.",
    };

    /// <summary>Доля ВВП, у маленьких сумм — с тремя знаками.</summary>
    public static string Cost(double percent) => $"{Fmt.Number(percent, percent < 0.095 ? 3 : 2)}% ВВП в год";

    /// <summary>Меню «Помочь региону»: поездка и программы; недоступное — с причиной.</summary>
    public static IReadOnlyList<MenuItem> Help(GameData data, RegionsSnapshot room, RegionLife region) =>
    [
        new("Съездить в регион", "visit:" + region.Id, room.WhyNoVisit ?? $"Настроение +{Fmt.Number(data.RegionsBalance.VisitMood, 0)}", Enabled: room.WhyNoVisit == null, Tone: "good"),
        .. data.RegionEconomy.Programs.Select(p => room.WhyNoProgram(data, region.Id, p.Id) is { } why
            ? new MenuItem(p.Name, $"help:{p.Id}:{region.Id}", why, Enabled: false)
            : new MenuItem(p.Name, $"help:{p.Id}:{region.Id}", $"{Cost(RegionActions.Cost(region, p))}: {Gains(p, room.Governors.GetValueOrDefault(region.Id)?.Quality ?? 1)}")),
    ];
}
