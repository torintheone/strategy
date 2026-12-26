using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Diplomacy;

// Как другие страны отвечают на национализацию и продажу компаний. MODEL.md, «Государственные компании».
public static partial class DiplomacyModel
{
    /// <summary>
    /// Сделка с компанией сдвигает отношения (память, как у событий). breaks — страна, чью компанию забрали без выплаты: договор о
    /// защите инвестиций с ней разорван. Пересчёт мира — сразу и один.
    /// </summary>
    public static void CompanyDeal(World world, string country, IEnumerable<(string Other, double Value)> shifts, string? breaks)
    {
        if (world.Diplomacy is not { } d)
            return;
        Ensure(world);
        var changed = false;
        foreach (var (other, value) in shifts.OrderBy(s => s.Other, StringComparer.Ordinal))
            if (other != country && value != 0 && world.ById(other) is not null)
            {
                Remember(world, country, other, value);
                changed = true;
            }
        if (breaks != null && d.Treaties.RemoveAll(t => t.Type == Investment && t.Involves(country) && t.Involves(breaks)) > 0)
        {
            Remember(world, country, breaks, -world.Data.DiplomacyBalance.CancelRelations);
            world.Log(country, "diplomacy", $"Договор о защите инвестиций со {Instrumental(world, breaks)} разорван: её компанию забрали без выплаты.", "treaty_cancel");
            changed = true;
        }
        if (changed)
            Refresh(world);
    }

    /// <summary>Договор о защите инвестиций (diplomacy.json).</summary>
    public const string Investment = "investment";
}
