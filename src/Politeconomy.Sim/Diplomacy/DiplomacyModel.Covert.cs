using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Diplomacy;

// Дипломатические последствия тайных операций. MODEL.md, «Тайные операции».
public static partial class DiplomacyModel
{
    /// <summary>
    /// Последствия тайной операции страны country против target: сдвиги отношений country (память, как у событий), санкции target
    /// против неё (если таких или жёстче ещё нет) и разрыв договоров между ними. Пересчёт мира — один на все операции месяца
    /// (<see cref="Flush"/>). Возвращает уровень введённых санкций или null.
    /// </summary>
    public static string? Covert(World world, string country, string target, IEnumerable<(string Other, double Value)> shifts, string? sanctions, bool breakTreaties)
    {
        if (world.Diplomacy is not { } d)
            return null;
        Ensure(world);
        foreach (var (other, value) in shifts.OrderBy(s => s.Other, StringComparer.Ordinal))
            if (other != country && world.ById(other) is not null)
                Remember(world, country, other, value);
        if (breakTreaties)
            d.Treaties.RemoveAll(t => t.Involves(country) && t.Involves(target));
        string? imposed = null;
        if (sanctions != null && SanctionLevel(world, target, country) is var current && current != "full" && current != sanctions)
        {
            d.Sanctions.RemoveAll(s => s.By == target && s.Target == country);
            d.Sanctions.Add(new Sanction(target, country, sanctions, world.Date));
            imposed = sanctions;
        }
        d.Dirty = true;
        return imposed;
    }
}
