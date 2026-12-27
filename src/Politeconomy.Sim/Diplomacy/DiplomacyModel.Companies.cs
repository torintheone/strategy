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
            Announce(world, country, "diplomacy", $"Договор о защите инвестиций со {Instrumental(world, breaks)} разорван: её компанию забрали без выплаты.", "treaty_cancel", breaks);
            changed = true;
        }
        if (changed)
            Refresh(world);
    }

    /// <summary>Договор о поставках подписан или разорван: отношения сторон сдвигаются, как после событий.</summary>
    internal static void SupplyRelations(World world, string a, string b, double value)
    {
        if (world.Diplomacy == null || value == 0)
            return;
        Ensure(world);
        Remember(world, a, b, value);
        Refresh(world);
    }

    /// <summary>
    /// Сообщить о хозяйственном решении или событии: у игрока — в журнал, у страны под управлением ИИ — в её список решений. Новость
    /// выходит, если источник (news, иначе kind) есть в news.json; заголовок без «мы» — headline.
    /// </summary>
    internal static void Announce(World world, string country, string kind, string text, string? news = null, string? partner = null, string? headline = null)
    {
        if (world.PlayerCountry == country)
        {
            if (headline == null && partner == null)
                world.Log(country, kind, text, news);
            else
            {
                world.Log(country, kind, text, News.NewsModel.None);
                News.NewsModel.Report(world, country, news ?? kind, headline ?? text, partner);
            }
            return;
        }
        if (world.Diplomacy is { Actor: { } actor, OnNote: { } note } && actor == country)
            note(text);
        else
            Ai.AiModel.Remember(world, country, kind, text);
        News.NewsModel.Report(world, country, news ?? kind, headline ?? text, partner);
    }

    /// <summary>Договор о защите инвестиций (diplomacy.json).</summary>
    public const string Investment = "investment";
}
