namespace Politeconomy.Sim.Data;

public static partial class DataValidator
{
    /// <summary>region_economy.json и раздел regions в balance.json: отрасли и регионы существуют, помощь платится из настоящих статей.</summary>
    static void ValidateRegionEconomy(GameData data, Action<string, string> add)
    {
        const string file = "region_economy.json";
        var f = data.RegionEconomy;
        var industries = data.Industries.Industries.Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var id in industries.Where(id => f.Industries.Count(i => i.Id == id) != 1))
            add(file, $"industries: отрасль {id} нужна ровно один раз");
        foreach (var i in f.Industries.Where(i => !industries.Contains(i.Id) || i.Spread < 0 || i.Capital <= 0))
            add(file, $"industries: {i.Id} — нет такой отрасли или неверные числа");

        var regions = data.Regions.Regions.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var r in f.Regions)
        {
            if (!seen.Add(r.Id))
                add(file, $"регион {r.Id} записан дважды");
            if (!regions.Contains(r.Id))
                add(file, $"нет региона {r.Id}");
            if (r.Income is < 0.1 or > 6)
                add(file, $"{r.Id}: доход {r.Income} к среднему — вне разумных пределов");
            if (r.Main.Count == 0 || r.Main.Distinct(StringComparer.Ordinal).Count() != r.Main.Count || r.Main.Any(m => !industries.Contains(m)))
                add(file, $"{r.Id}: main — разные отрасли из industries.json");
        }

        foreach (var p in f.Programs)
        {
            if (string.IsNullOrWhiteSpace(p.Name) || string.IsNullOrWhiteSpace(p.Text) || data.Budget.Spending.All(s => s.Id != p.Item))
                add(file, $"программа {p.Id}: нужны название, пояснение и статья бюджета");
            if (p.Months <= 0 || p.Cost <= 0 || p.Keep is < 0 or > 1 || p.Unemployment < 0 || p.Income < 0)
                add(file, $"программа {p.Id}: неверные числа");
        }
        if (f.Programs.Select(p => p.Id).Distinct(StringComparer.Ordinal).Count() != f.Programs.Count)
            add(file, "programs: повторяются id");
        if (f.Support.Count(s => s.Id == "usual" && s is { Cost: 0, Growth: 0 }) != 1)
            add(file, "support: нужно правило usual без цены и поправок");
        foreach (var s in f.Support.Where(s => s.Equal is <= 0 or > 1 || string.IsNullOrWhiteSpace(s.Name) || string.IsNullOrWhiteSpace(s.Text)))
            add(file, $"support {s.Id}: equal — от 0 до 1, нужны название и пояснение");
        foreach (var p in f.Closures.Plants.Where(p => string.IsNullOrWhiteSpace(p.Name) || string.IsNullOrWhiteSpace(p.Object) || data.Companies.Industries.All(i => i.Industry != p.Industry)))
            add(file, $"closures: {p.Industry} — нет такой отрасли с компаниями или названия предприятия");
        if (f.Closures.Plants.Select(p => p.Industry).Distinct(StringComparer.Ordinal).Count() != f.Closures.Plants.Count || f.Closures.Plants.Count == 0)
            add(file, "closures: отрасли должны быть разными");
        foreach (var id in new[] { Sim.Regions.ClosureModel.Buy, Sim.Regions.ClosureModel.Ignore }.Where(id => f.Closures.Choices.Count(c => c.Id == id) != 1))
            add(file, $"closures: решение {id} нужно ровно одно");
        foreach (var c in f.Closures.Choices.Where(c => string.IsNullOrWhiteSpace(c.Name) || string.IsNullOrWhiteSpace(c.Text) || string.IsNullOrWhiteSpace(c.Done)
                     || c.Cost < 0 || c.Months < 0 || c.Cost > 0 != c.Months > 0 || c.Jobs is < 0 or > 1 || c.Protest is < 0 or > 1))
            add(file, $"closures: решение {c.Id} — нужны тексты и верные числа");
        if (data.RegionTroubleBalance is var t && (t.Reach.Count != 5 || t.Reach.Any(x => x is < 0 or > 1) || t.SpreadSteps < 1 || t.SafeMargin <= 0 || t.MoodScale <= 0
                || t.PlantMin <= 0 || t.PlantMax < t.PlantMin || t.PointsMax <= 0 || t.AnswerMonths < 1 || t.Recover is < 0 or > 1))
            add("balance.json", "region_trouble: неверные пределы");
        if (data.RegionsBalance is var b && (b.Main.Count == 0 || b.TrendMonths < 1 || b.JobsMin >= 1 || b.JobsMax <= 1 || b.AlertReset <= b.AlertBelow))
            add("balance.json", "regions: неверные пределы");
    }
}
