using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;

namespace Politeconomy.Sim.Text;

/// <summary>Беды регионов словами: где идёт протест и что будет с заводом.</summary>
public static class TroubleText
{
    /// <summary>«Началось в регионе „Тува“. Охвачено 5 регионов, 34% жителей страны»; пусто — места неизвестны.</summary>
    public static string Where(GameData data, WorldSnapshot world, ProtestSnapshot protest)
    {
        if (protest.Regions.Count == 0)
            return "";
        var start = $"Началось здесь: {Name(data, protest.Regions[0])}.";
        var share = protest.Regions.Sum(r => world.RegionLife.GetValueOrDefault(r)?.Share ?? 0);
        return protest.Regions.Count == 1 ? start : $"{start} Охвачено {Fmt.Plural(protest.Regions.Count, "регион", "региона", "регионов")}, там живёт {Fmt.Number(share * 100, 0)}% жителей страны.";
    }

    /// <summary>Протест на странице региона: «Начался здесь и охватил ещё 4 региона» или «Пришёл из региона „Тува“».</summary>
    public static string Here(GameData data, ProtestSnapshot protest, string region) =>
        protest.Regions[0] != region ? $"Пришёл сюда из другого региона: {Name(data, protest.Regions[0])}."
        : protest.Regions.Count == 1 ? "Начался здесь и пока не вышел за пределы региона."
        : $"Начался здесь и охватил ещё {Fmt.Plural(protest.Regions.Count - 1, "регион", "региона", "регионов")}.";

    /// <summary>«Металлургический завод компании „Восход“».</summary>
    public static string Plant(ClosureSnapshot x) => $"{char.ToUpperInvariant(x.Kind[0])}{x.Kind[1..]} компании {Fmt.Quote(x.Name)}";

    /// <summary>Что даст решение, числами: люди и настроение.</summary>
    public static string Outcome(ClosureSnapshot x, ClosureChoiceRecord choice) => choice.Jobs <= 0 ? "Без работы никто не останется."
        : $"Без работы останутся {Fmt.People(x.Jobs * choice.Jobs)} человек, безработица в регионе +{Fmt.Number(x.Points * choice.Jobs, 1)}{Fmt.Nbsp}п.{Fmt.Nbsp}п."
          + (choice.Protest >= 0.5 ? " Протест вероятен." : choice.Protest > 0 ? " Протест возможен." : "");

    public static string Name(GameData data, string region) => data.Regions.Regions.First(r => r.Id == region).Name;
}
