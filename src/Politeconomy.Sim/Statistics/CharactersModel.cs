using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Statistics;

/// <summary>
/// Человек на экране «Персонажи»: кто он (Role — должность или «лидер партии»), в какой стране, партия (снимок, если
/// партия есть), доля партии в опросах и места в парламенте (только у оппозиции).
/// </summary>
public sealed record PersonRow(CharacterSnapshot Person, string Country, string Role, PartySnapshot? Party, double? Poll = null, int? Seats = null);

/// <summary>
/// Экран «Персонажи»: правительство страны, лидеры оппозиции и главы других стран — по снимку мира, ничего не
/// меняет. MODEL.md, «Статистика и персонажи».
/// </summary>
public static class CharactersModel
{
    /// <summary>Глава и министры в порядке постов из government.json.</summary>
    public static IReadOnlyList<PersonRow> Government(GameData data, WorldSnapshot snapshot, string country)
    {
        if (!snapshot.Countries.TryGetValue(country, out var c) || c.Government is not { } g)
            return [];
        var politics = c.Politics;
        var rows = new List<PersonRow> { new(g.Leader, country, g.LeaderTitle, politics?.Party(g.Leader.Party)) };
        foreach (var post in data.Government.Posts)
            if (g.Minister(post.Id) is { } m)
                rows.Add(new PersonRow(m, country, post.Name, politics?.Party(m.Party)));
        return rows;
    }

    /// <summary>
    /// Лидеры партий, которые не входят в правящий блок, — от самой популярной. Партии без отдельного лидера (их
    /// возглавляет глава власти) не показываются.
    /// </summary>
    public static IReadOnlyList<PersonRow> Opposition(WorldSnapshot snapshot, string country)
    {
        if (!snapshot.Countries.TryGetValue(country, out var c) || c.Politics is not { } p)
            return [];
        return p.Parties
            .Where(x => !x.Ruling && x.Leader != null)
            .OrderByDescending(x => x.Poll)
            .ThenBy(x => x.Id, StringComparer.Ordinal)
            .Select(x => new PersonRow(x.Leader!, country, "Лидер партии " + Fmt.Quote(x.Name), x, x.Poll, x.Seats))
            .ToList();
    }

    /// <summary>Главы всех стран, кроме указанной, — от самой мощной (индекс мощи), равные — по id страны.</summary>
    public static IReadOnlyList<PersonRow> WorldLeaders(WorldSnapshot snapshot, string? except)
    {
        return snapshot.Countries.Values
            .Where(c => c.Id != except && c.Government != null)
            .OrderByDescending(c => StatisticsModel.Value(c, "power_index") ?? 0)
            .ThenBy(c => c.Id, StringComparer.Ordinal)
            .Select(c => new PersonRow(c.Government!.Leader, c.Id, c.Government.LeaderTitle, c.Politics?.Party(c.Government.Leader.Party)))
            .ToList();
    }

    /// <summary>Сколько времени на посту: «3 года», «8 месяцев», «меньше месяца».</summary>
    public static string Tenure(DateOnly since, DateOnly now)
    {
        var months = (now.Year - since.Year) * 12 + now.Month - since.Month - (now.Day < since.Day ? 1 : 0);
        if (months < 1)
            return "меньше месяца";
        if (months < 12)
            return Fmt.Plural(months, "месяц", "месяца", "месяцев");
        var years = months / 12;
        return Fmt.Plural(years, "год", "года", "лет");
    }

    /// <summary>
    /// Взгляды словами по трём осям: «за рынок», «за порядок», «за суверенитет» (у умеренных — «умеренный» по оси).
    /// Порог — 20 из 100.
    /// </summary>
    public static IReadOnlyList<string> ViewWords(IReadOnlyList<double> views)
    {
        string Axis(int a, string left, string right) =>
            a >= views.Count ? "" : views[a] <= -20 ? left : views[a] >= 20 ? right : "";
        return new[]
        {
            Axis(0, "за перераспределение", "за рынок"),
            Axis(1, "за свободы", "за порядок"),
            Axis(2, "за открытость миру", "за суверенитет"),
        }.Where(s => s.Length > 0).ToList();
    }
}
