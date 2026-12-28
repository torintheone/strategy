namespace Politeconomy.Sim.Data;

public static partial class DataValidator
{
    /// <summary>governors.json и раздел governors в balance.json: просьбы выполнимы, разговоры с текстом, пределы разумны.</summary>
    static void ValidateGovernors(GameData data, Action<string, string> add)
    {
        const string file = "governors.json";
        var f = data.Governors;
        foreach (var w in f.Wishes)
        {
            if (w.Kind is not ("program" or "visit" or "factory") || string.IsNullOrWhiteSpace(w.Text))
                add(file, $"просьба {w.Id}: нужны вид (program, visit, factory) и текст");
            if (w.Kind == "program" != data.RegionEconomy.Programs.Any(p => p.Id == w.Program))
                add(file, $"просьба {w.Id}: program — программа из region_economy.json и только у вида program");
        }
        foreach (var t in f.Talks.Where(t => string.IsNullOrWhiteSpace(t.Name) || string.IsNullOrWhiteSpace(t.Text)))
            add(file, $"разговор {t.Id}: нужны название и пояснение");
        if (f.Wishes.Select(w => w.Id).Concat(f.Talks.Select(t => t.Id)).GroupBy(x => x, StringComparer.Ordinal).Any(g => g.Count() > 1))
            add(file, "повторяются id");
        if (data.GovernorsBalance is var b && (b.RebelReset <= b.RebelBelow || b.QualityMin > 1 || b.QualityMax < 1 || b.Candidates < 1 || b.TermMonths < 12 || b.WishMonths < 1))
            add("balance.json", "governors: неверные пределы");
    }
}
