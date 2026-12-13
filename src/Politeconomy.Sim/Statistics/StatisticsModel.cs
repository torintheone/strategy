using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;

namespace Politeconomy.Sim.Statistics;

/// <summary>Строка рейтинга: страна, значение и место (у равных значений место одно).</summary>
public sealed record RankRow(string Country, double Value, int Place);

/// <summary>
/// Место страны по показателю: значение, место из Of стран, Score — насколько это хорошо (1 — лучшая в мире, 0 —
/// худшая; null — у показателя нет «лучше» и «хуже»).
/// </summary>
public sealed record PlaceRow(string Stat, double Value, int Place, int Of, double? Score);

/// <summary>Линия графика сравнения: страна (null — медиана мира), значения по годам и текущее.</summary>
public sealed record CompareSeries(string? Country, IReadOnlyList<(int Year, double Value)> Years, double? Now);

/// <summary>
/// Экран «Статистика»: рейтинги стран по любому показателю, место страны в мире, страны для сравнения и линии
/// графика по годам. Считается по снимку мира, ничего не меняет. MODEL.md, «Статистика и персонажи».
/// </summary>
public static class StatisticsModel
{
    /// <summary>+1 — чем больше, тем лучше; −1 — чем меньше, тем лучше; 0 — без оценки.</summary>
    public static int Direction(GameData data, string stat) =>
        data.Statistics.HigherBetter.Contains(stat) ? 1 : data.Statistics.LowerBetter.Contains(stat) ? -1 : 0;

    /// <summary>Значение показателя страны в снимке (null — нет или не число).</summary>
    public static double? Value(CountrySnapshot country, string stat) =>
        country.Stats.TryGetValue(stat, out var v) && double.IsFinite(v.Value) ? v.Value : null;

    /// <summary>
    /// Рейтинг всех стран, у которых есть значение: сначала лучшие (у показателя без оценки — наибольшие). У равных
    /// значений одно место, следующее место пропускается («1, 2, 2, 4»).
    /// </summary>
    public static IReadOnlyList<RankRow> Ranking(GameData data, WorldSnapshot snapshot, string stat)
    {
        var ascending = Direction(data, stat) < 0;
        var values = snapshot.Countries.Values
            .Select(c => (c.Id, Value: Value(c, stat)))
            .Where(x => x.Value != null)
            .Select(x => (x.Id, Value: x.Value!.Value));
        var ordered = (ascending ? values.OrderBy(x => x.Value) : values.OrderByDescending(x => x.Value))
            .ThenBy(x => x.Id, StringComparer.Ordinal)
            .ToList();
        var rows = new List<RankRow>(ordered.Count);
        for (var i = 0; i < ordered.Count; i++)
        {
            var place = i > 0 && Same(ordered[i].Value, ordered[i - 1].Value) ? rows[i - 1].Place : i + 1;
            rows.Add(new RankRow(ordered[i].Id, ordered[i].Value, place));
        }
        return rows;
    }

    /// <summary>Значения, которые на экране выглядят одинаково (разница меньше миллионной доли).</summary>
    static bool Same(double a, double b) => Math.Abs(a - b) <= 1e-6 * Math.Max(1, Math.Max(Math.Abs(a), Math.Abs(b)));

    /// <summary>Место страны по показателю; null — у страны нет значения.</summary>
    public static PlaceRow? Place(GameData data, WorldSnapshot snapshot, string country, string stat) =>
        Place(data, Ranking(data, snapshot, stat), country, stat);

    static PlaceRow? Place(GameData data, IReadOnlyList<RankRow> ranking, string country, string stat)
    {
        var row = ranking.FirstOrDefault(r => r.Country == country);
        if (row == null)
            return null;
        double? score = Direction(data, stat) == 0 ? null : ranking.Count <= 1 ? 1 : 1 - (row.Place - 1.0) / (ranking.Count - 1);
        return new PlaceRow(stat, row.Value, row.Place, ranking.Count, score);
    }

    /// <summary>Раздел «Место в мире»: место страны по каждому показателю из rankings (без тех, где у неё нет значения).</summary>
    public static IReadOnlyList<PlaceRow> Overview(GameData data, WorldSnapshot snapshot, string country) =>
        data.Statistics.Rankings
            .Select(stat => Place(data, snapshot, country, stat))
            .OfType<PlaceRow>()
            .ToList();

    /// <summary>
    /// Страны для сравнения по умолчанию: крупнейшие по ВВП соседи по субрегиону, если их мало — по региону
    /// (без самой страны), всего count.
    /// </summary>
    public static IReadOnlyList<string> Peers(GameData data, WorldSnapshot snapshot, string country, int count)
    {
        var records = data.Countries.Countries.ToDictionary(c => c.Id, StringComparer.Ordinal);
        if (!records.TryGetValue(country, out var me))
            return [];
        double Gdp(string id) => snapshot.Countries.TryGetValue(id, out var c) ? Value(c, "gdp_usd") ?? 0 : 0;
        var candidates = snapshot.Countries.Keys
            .Where(id => id != country && records.ContainsKey(id))
            .ToList();
        var sub = candidates.Where(id => records[id].Subregion == me.Subregion);
        var region = candidates.Where(id => records[id].Region == me.Region && records[id].Subregion != me.Subregion);
        return sub.OrderByDescending(Gdp).ThenBy(id => id, StringComparer.Ordinal)
            .Concat(region.OrderByDescending(Gdp).ThenBy(id => id, StringComparer.Ordinal))
            .Take(count)
            .ToList();
    }

    /// <summary>Линия страны: значения по годам из истории и текущее значение.</summary>
    public static CompareSeries Series(CountrySnapshot country, string stat) =>
        new(country.Id, country.History?.Series(stat) ?? [], Value(country, stat));

    /// <summary>
    /// Медиана мира по годам (по странам, у которых в этот год есть значение; годы, где значений меньше десяти,
    /// пропускаются) и текущая медиана.
    /// </summary>
    public static CompareSeries WorldMedian(WorldSnapshot snapshot, string stat)
    {
        var byYear = new SortedDictionary<int, List<double>>();
        foreach (var c in snapshot.Countries.Values)
        {
            if (c.History == null)
                continue;
            foreach (var (year, value) in c.History.Series(stat))
            {
                if (!byYear.TryGetValue(year, out var list))
                    byYear[year] = list = [];
                list.Add(value);
            }
        }
        var years = byYear.Where(kv => kv.Value.Count >= 10).Select(kv => (kv.Key, Median(kv.Value))).ToList();
        var now = snapshot.Countries.Values.Select(c => Value(c, stat)).OfType<double>().ToList();
        return new CompareSeries(null, years, now.Count > 0 ? Median(now) : null);
    }

    static double Median(List<double> values)
    {
        values.Sort();
        var n = values.Count;
        return n % 2 == 1 ? values[n / 2] : (values[n / 2 - 1] + values[n / 2]) / 2;
    }

    /// <summary>Группа, в которой показатель стоит в списке (null — показателя нет на экране).</summary>
    public static StatGroupRecord? GroupOf(GameData data, string stat) =>
        data.Statistics.Groups.FirstOrDefault(g => g.Stats.Contains(stat));
}
