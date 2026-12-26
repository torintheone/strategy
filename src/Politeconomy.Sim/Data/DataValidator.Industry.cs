namespace Politeconomy.Sim.Data;

public static partial class DataValidator
{
    /// <summary>chains.json и раздел industry в balance.json: отрасли существуют, у каждой есть запись, нормы расхода разумны.</summary>
    static void ValidateIndustry(GameData data, Action<string, string> add)
    {
        const string file = "chains.json";
        var industries = data.Industries.Industries.Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
        var goods = new HashSet<string>(StringComparer.Ordinal);
        foreach (var g in data.Chains.Goods)
        {
            if (!goods.Add(g.Industry))
                add(file, $"товар отрасли {g.Industry} встречается дважды");
            if (!industries.Contains(g.Industry))
                add(file, $"нет отрасли «{g.Industry}» в industries.json");
            if (string.IsNullOrWhiteSpace(g.Name) || string.IsNullOrWhiteSpace(g.Genitive))
                add(file, $"{g.Industry}: нужны name и genitive");
            if (g.Price is not (null or "oil" or "ores" or "food"))
                add(file, $"{g.Industry}: price — oil, ores, food или нет");
        }
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in data.Chains.Industries)
        {
            if (!seen.Add(c.Industry))
                add(file, $"отрасль {c.Industry} встречается дважды");
            if (string.IsNullOrWhiteSpace(c.Makes))
                add(file, $"{c.Industry}: не написано, что она выпускает (makes)");
            foreach (var (good, value) in c.Needs)
            {
                if (!goods.Contains(good))
                    add(file, $"{c.Industry}: нет товара «{good}»");
                if (good == c.Industry || value is <= 0 or > 2)
                    add(file, $"{c.Industry}: расход «{good}» — чужой товар, больше 0 и не больше 2");
            }
        }
        foreach (var id in industries.Where(i => !seen.Contains(i)))
            add(file, $"нет записи об отрасли «{id}»");
        foreach (var id in seen.Where(i => !industries.Contains(i)))
            add(file, $"нет отрасли «{id}» в industries.json");
        var b = data.IndustryBalance;
        if (b.SupportRates.Count < 2 || b.SupportRates[0] != 0 || b.SupportRates.Any(r => r is < 0 or > 0.5))
            add("balance.json", "industry: support_rates — с нуля, каждая ступень не больше 0,5");
        if (b.ImportMonths < 1 || b.WorldAdaptYears <= 0 || b.CutMax is <= 0 or >= 1 || b.Bypass is < 0 or > 1 || b.IndustrialUse is <= 0 or > 1)
            add("balance.json", "industry: import_months ≥ 1, world_adapt_years > 0, cut_max, bypass и industrial_use — доли");
    }
}
