using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;

namespace Politeconomy.Sim.Audio;

/// <summary>
/// Настроение музыки (MODEL.md, «Музыка и звуки»): главное меню; война, если страна игрока воюет; ночь выборов —
/// за несколько дней до выборов в стране игрока и сразу после; кризис — спад, беспорядки или народ не одобряет власть;
/// иначе — мирное время. Пока страна не выбрана — мирное время.
/// </summary>
public static class MusicMoods
{
    public const string Menu = "menu";
    public const string Calm = "calm";
    public const string Crisis = "crisis";
    public const string War = "war";
    public const string Election = "election";

    public static readonly IReadOnlyList<string> All = [Menu, Calm, Crisis, War, Election];

    public static string Of(WorldSnapshot snapshot, MusicBalance b)
    {
        if (snapshot.PlayerCountry is not { } me || !snapshot.Countries.TryGetValue(me, out var country))
            return Calm;
        if (snapshot.Wars.Active.Any(w => w.Side(me) != 0))
            return War;
        var politics = country.Politics;
        if (politics?.NextElection is { } next && next >= snapshot.Date && next.DayNumber - snapshot.Date.DayNumber <= b.ElectionDaysBefore)
            return Election;
        if (politics?.LastElection is { } last && last.Date <= snapshot.Date && snapshot.Date.DayNumber - last.Date.DayNumber <= b.ElectionDaysAfter)
            return Election;
        if (country.Stat("gdp_growth_pct")?.Value < b.CrisisGrowth || country.Stat("unrest_index")?.Value > b.CrisisUnrest
            || country.Stat("approval_pct")?.Value < b.CrisisApproval)
            return Crisis;
        return Calm;
    }

    /// <summary>
    /// Следующая запись настроения: по кругу после <paramref name="previous"/> (если он того же настроения), иначе
    /// <paramref name="start"/>-я по счёту; только из тех, что есть (<paramref name="available"/>). Нет ни одной — null.
    /// </summary>
    public static MusicTrackRecord? Next(MusicFile music, string mood, string? previous, int start, Func<string, bool> available)
    {
        var tracks = music.Tracks.Where(t => t.Mood == mood && available(t.Id)).ToList();
        if (tracks.Count == 0)
            return null;
        var at = tracks.FindIndex(t => t.Id == previous);
        return tracks[at >= 0 ? (at + 1) % tracks.Count : Math.Abs(start) % tracks.Count];
    }
}
