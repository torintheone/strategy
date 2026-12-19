using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Diplomacy;

// Дипломатические последствия решений вокруг фронта: помощь чужой войне, блокада, учения, базы. MODEL.md, «Вокруг фронта».
public static partial class DiplomacyModel
{
    /// <summary>
    /// Сдвиг отношений страны с несколькими странами сразу (память, как у событий): у игрока — с пересчётом сразу, у
    /// остальных — только отношения этой страны. refresh = false — только запомнить (пересчёт — в конце месяца).
    /// </summary>
    public static void WarRelations(World world, string country, IEnumerable<(string Other, double Value)> shifts, bool refresh = true)
    {
        if (world.Diplomacy is not { } d)
            return;
        Ensure(world);
        var any = false;
        foreach (var (other, value) in shifts.OrderBy(s => s.Other, StringComparer.Ordinal))
            if (other != country && value != 0 && world.ById(other) is not null)
            {
                Remember(world, country, other, value);
                any = true;
            }
        if (!any || !refresh)
            return;
        if (country == world.PlayerCountry)
            Refresh(world);
        else
            Recompute(world, [d.Index[country]]);
    }
}
