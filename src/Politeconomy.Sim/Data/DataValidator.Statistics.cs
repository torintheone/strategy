namespace Politeconomy.Sim.Data;

public static partial class DataValidator
{
    /// <summary>Экран «Статистика» (statistics.json).</summary>
    static void ValidateStatistics(GameData data, Action<string, string> add)
    {
        const string file = "statistics.json";
        var s = data.Statistics;
        var known = data.Indicators.Indicators.Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
        var listed = new HashSet<string>(StringComparer.Ordinal);
        var groups = new HashSet<string>(StringComparer.Ordinal);
        foreach (var g in s.Groups)
        {
            if (!groups.Add(g.Id))
                add(file, $"группа {g.Id} повторяется");
            if (g.Name.Length == 0 || g.Stats.Count == 0)
                add(file, $"группа {g.Id}: нужны название и показатели");
            foreach (var stat in g.Stats)
            {
                if (!known.Contains(stat))
                    add(file, $"группа {g.Id}: нет показателя {stat} в indicators.json");
                if (!listed.Add(stat))
                    add(file, $"показатель {stat} встречается в группах дважды");
            }
        }
        foreach (var stat in s.HigherBetter.Concat(s.LowerBetter).Where(x => !listed.Contains(x)))
            add(file, $"higher_better/lower_better: показателя {stat} нет ни в одной группе");
        foreach (var stat in s.HigherBetter.Intersect(s.LowerBetter, StringComparer.Ordinal))
            add(file, $"показатель {stat} и в higher_better, и в lower_better");
        foreach (var stat in s.Rankings.Where(x => !s.HigherBetter.Contains(x) && !s.LowerBetter.Contains(x)))
            add(file, $"rankings: у показателя {stat} не сказано, что лучше (higher_better или lower_better)");
        if (s.Rankings.Distinct(StringComparer.Ordinal).Count() != s.Rankings.Count)
            add(file, "rankings: показатели повторяются");
        if (s.CompareMax is < 2 or > 10)
            add(file, "compare_max — от 2 до 10 стран");
    }
}
