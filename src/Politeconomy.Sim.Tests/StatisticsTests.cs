using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Save;
using Politeconomy.Sim.Statistics;

namespace Politeconomy.Sim.Tests;

public class StatisticsTests
{
    // Одна партия на все тесты файла: снимок только читается.
    static readonly Lazy<(Simulation Sim, WorldSnapshot Snapshot)> Start = new(() =>
    {
        var sim = GameSetup.NewGame(TestData.Game, 5).Simulation;
        sim.World.PlayerCountry = "DEU";
        return (sim, WorldSnapshot.Capture(sim.World, 1, true, 1));
    });

    static WorldSnapshot Snapshot => Start.Value.Snapshot;

    [Fact]
    public void RankingPutsTheBestFirst()
    {
        var data = TestData.Game;
        var gdp = StatisticsModel.Ranking(data, Snapshot, "gdp_usd");
        Assert.Equal("USA", gdp[0].Country);
        Assert.Equal(1, gdp[0].Place);
        Assert.True(gdp.Count > 150);
        // Меньше — лучше: у безработицы первые места — самые низкие значения.
        var jobs = StatisticsModel.Ranking(data, Snapshot, "unemployment_pct");
        Assert.True(jobs[0].Value <= jobs[^1].Value);
        Assert.All(jobs.Zip(jobs.Skip(1)), p => Assert.True(p.First.Value <= p.Second.Value));
        // Места не убывают, равные значения делят место.
        Assert.All(jobs.Zip(jobs.Skip(1)), p => Assert.True(p.Second.Place >= p.First.Place));
        Assert.All(jobs.Zip(jobs.Skip(1)), p => Assert.Equal(p.First.Value == p.Second.Value, p.First.Place == p.Second.Place));
    }

    [Fact]
    public void PlaceAndScore()
    {
        var data = TestData.Game;
        var usa = StatisticsModel.Place(data, Snapshot, "USA", "gdp_usd")!;
        Assert.Equal(1, usa.Place);
        Assert.Equal(1.0, usa.Score);
        // У показателя без «лучше» и «хуже» оценки нет.
        Assert.Null(StatisticsModel.Place(data, Snapshot, "USA", "population")!.Score);
        var overview = StatisticsModel.Overview(data, Snapshot, "DEU");
        Assert.True(overview.Count >= data.Statistics.Rankings.Count - 2);
        Assert.All(overview, r => Assert.InRange(r.Score!.Value, 0, 1));
        Assert.All(overview, r => Assert.InRange(r.Place, 1, r.Of));
    }

    [Fact]
    public void PeersAreNeighboursByRegion()
    {
        var data = TestData.Game;
        var peers = StatisticsModel.Peers(data, Snapshot, "DEU", 3);
        Assert.Equal(3, peers.Count);
        Assert.DoesNotContain("DEU", peers);
        var regions = data.Countries.Countries.ToDictionary(c => c.Id);
        Assert.All(peers, id => Assert.Equal(regions["DEU"].Region, regions[id].Region));
        // В субрегионе мало стран — добираем по региону.
        Assert.Equal(5, StatisticsModel.Peers(data, Snapshot, "AUS", 5).Count);
    }

    [Fact]
    public void EveryShownStatHasHistoryAndAWorldLine()
    {
        var data = TestData.Game;
        var tracked = Politeconomy.Sim.History.HistoryModel.Tracked(data);
        Assert.All(data.Statistics.Groups.SelectMany(g => g.Stats), stat => Assert.Contains(stat, tracked));
        var line = StatisticsModel.Series(Snapshot.Countries["BRA"], "gdp_growth_pct");
        Assert.True(line.Years.Count >= 8);
        Assert.NotNull(line.Now);
        var world = StatisticsModel.WorldMedian(Snapshot, "gdp_growth_pct");
        Assert.True(world.Years.Count >= 8);
        Assert.InRange(world.Now!.Value, -2, 8);
    }

    [Fact]
    public void OldSavesGetRowsForNewStats()
    {
        var sim = GameSetup.NewGame(TestData.Game, 5).Simulation;
        var history = sim.World.History!;
        // Как будто сохранение сделано до экрана «Статистика»: строки «Беспорядков» не было.
        foreach (var rows in history.Values.Values)
            rows.Remove("unrest_index");
        using var stream = new MemoryStream();
        SaveGame.Write(sim.World, stream);
        stream.Position = 0;
        var resumed = GameSetup.Resume(SaveGame.Read(TestData.Game, stream));
        var row = resumed.World.History!.Values["FRA"]["unrest_index"];
        Assert.Equal(history.LastYear - history.FirstYear + 1, row.Count);
        Assert.All(row, v => Assert.Null(v));
        resumed.RunUntil(new DateOnly(resumed.World.Date.Year + 1, 1, 2));
        Assert.NotNull(resumed.World.History.Values["FRA"]["unrest_index"][^1]);
    }
}
