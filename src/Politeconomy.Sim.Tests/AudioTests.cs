using Politeconomy.Sim.Audio;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Military;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Politics;

namespace Politeconomy.Sim.Tests;

public class AudioTests
{
    static MusicBalance B => TestData.Game.MusicBalance;

    static string Mood(World world) => MusicMoods.Of(WorldSnapshot.Capture(world, 1, true, 0), B);

    [Fact]
    public void CalmWithoutPlayerAndInPeacefulCountry()
    {
        var world = GameSetup.NewGame(TestData.Game, 1).Simulation.World;
        Assert.Equal(MusicMoods.Calm, Mood(world));
        PoliticsActions.PlayAs(world, "DEU");
        world.Politics!["DEU"].NextElection = world.Date.AddYears(2);
        Assert.Equal(MusicMoods.Calm, Mood(world));
    }

    /// <summary>Мир, где играем за Польшу и выборы через <paramref name="days"/> дней (снимок политики кешируется — каждый раз новый мир).</summary>
    static World PolandVotesIn(int days)
    {
        var world = TestData.WithoutAi(3).World;
        PoliticsActions.PlayAs(world, "POL");
        world.Politics!["POL"].NextElection = world.Date.AddDays(days);
        return world;
    }

    [Fact]
    public void ElectionNightBeforeVoteAndWarAboveIt()
    {
        Assert.Equal(MusicMoods.Election, Mood(PolandVotesIn(B.ElectionDaysBefore)));
        Assert.NotEqual(MusicMoods.Election, Mood(PolandVotesIn(B.ElectionDaysBefore + 1)));
        var world = PolandVotesIn(1);
        Assert.NotNull(WarModel.Declare(world, "RUS", "POL"));
        Assert.Equal(MusicMoods.War, Mood(world));
    }

    [Fact]
    public void CrisisWhenEconomyFallsOrPeopleRiot()
    {
        var world = GameSetup.NewGame(TestData.Game, 1).Simulation.World;
        PoliticsActions.PlayAs(world, "FRA");
        world.Politics!["FRA"].NextElection = world.Date.AddYears(2);
        var stats = world["FRA"].Stats;
        var growth = stats["gdp_growth_pct"];
        stats["gdp_growth_pct"] = growth with { Value = B.CrisisGrowth - 1 };
        Assert.Equal(MusicMoods.Crisis, Mood(world));
        stats["gdp_growth_pct"] = growth with { Value = 2 };
        stats["unrest_index"] = stats["gdp_growth_pct"] with { Value = B.CrisisUnrest + 5 };
        Assert.Equal(MusicMoods.Crisis, Mood(world));
    }

    [Fact]
    public void TracksGoRoundAndSkipMissingFiles()
    {
        var music = TestData.Game.Music;
        var calm = music.Tracks.Where(t => t.Mood == MusicMoods.Calm).Select(t => t.Id).ToList();
        Assert.True(calm.Count >= 3);
        Assert.Equal(calm[1], MusicMoods.Next(music, MusicMoods.Calm, calm[0], 0, _ => true)!.Id);
        Assert.Equal(calm[0], MusicMoods.Next(music, MusicMoods.Calm, calm[^1], 0, _ => true)!.Id);
        Assert.Equal(calm[2], MusicMoods.Next(music, MusicMoods.Calm, "war_brahms4", 2, _ => true)!.Id);
        Assert.Equal(calm[2], MusicMoods.Next(music, MusicMoods.Calm, calm[0], 0, id => id != calm[1])!.Id);
        Assert.Null(MusicMoods.Next(music, MusicMoods.War, null, 0, _ => false));
    }

    [Fact]
    public void EveryTrackAndSoundIsCreditedAndSoundsExist()
    {
        var licenses = File.ReadAllText(Path.Combine(TestData.Game.Directory, "..", "LICENSES-ASSETS.md"));
        var credits = string.Join("\n", TestData.Game.Menu.Credits.SelectMany(s => s.Lines).Select(l => $"{l.Name} {l.Author} {l.License}"));
        foreach (var t in TestData.Game.Music.Tracks)
        {
            Assert.Contains(t.Title, credits);
            Assert.Contains($"game/audio/music/{t.Id}.ogg", licenses);
            Assert.Contains(t.Source, licenses);
            Assert.True(File.Exists(Path.Combine(TestData.Game.Directory, "..", "game", "audio", "music", t.Id + ".ogg")), t.Id);
        }
        foreach (var id in Sounds.Used)
            Assert.True(File.Exists(Path.Combine(TestData.Game.Directory, "..", "game", "audio", "sfx", id + ".ogg")), id);
        Assert.Contains("tools/make_sounds.py", licenses);
    }
}
