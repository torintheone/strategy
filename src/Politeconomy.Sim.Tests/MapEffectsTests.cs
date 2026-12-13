using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Geo;
using Politeconomy.Sim.Military;
using Politeconomy.Sim.News;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Views;

namespace Politeconomy.Sim.Tests;

public class MapEffectsTests
{
    static readonly WorldMap Map = WorldMap.From(TestData.Game.Map);
    static readonly MapTopology Topology = MapTopology.Build(Map);

    static int Segments(IEnumerable<float[]> lines) => lines.Sum(l => l.Length / 2 - 1);

    [Fact]
    public void BordersFromRegionsMatchMapData()
    {
        var (borders, inner) = Topology.Lines(r => r.Country);
        Assert.Equal(Segments(Map.BorderLines), Segments(borders));
        Assert.InRange(Segments(inner), Segments(Map.InternalLines) - 5, Segments(Map.InternalLines) + 5);
        Assert.Equal(Topology.SharedEdges, Segments(borders) + Segments(inner));
    }

    [Fact]
    public void BordersFollowOwners()
    {
        // Весь мир одной страны: границы остаются только у нейтральных территорий.
        var (borders, inner) = Topology.Lines(r => r.IsNeutral ? null : "ONE");
        Assert.InRange(Segments(borders), 1, Segments(Map.BorderLines) / 20);
        Assert.Equal(Topology.SharedEdges, Segments(borders) + Segments(inner));
    }

    [Fact]
    public void AnnexedRegionMovesBorder()
    {
        var sim = TestData.WithoutAi(3);
        var world = sim.World;
        // Самый населённый регион Гайаны, кроме столицы, — граничит с Венесуэлой.
        var region = world.Regions.Where(r => r.Owner == "GUY" && r.Id != world.War!.Map.Capitals["GUY"]).MaxBy(r => r.Info.Population)!.Id;
        var before = Topology.Lines(r => MapEffects.OwnerOf(r, WorldSnapshot.Capture(world, 1, true, 0))).Borders;
        world.TransferControl(region, "VEN");
        PeaceModel.Annex(world, region, "VEN");
        var snapshot = WorldSnapshot.Capture(world, 1, true, 1);
        Assert.Equal("VEN", MapEffects.OwnerOf(Map.Region(region)!, snapshot));
        var after = Topology.Lines(r => MapEffects.OwnerOf(r, snapshot)).Borders;
        Assert.NotEqual(Segments(before), Segments(after));
    }

    [Fact]
    public void PulsesStandAtRegionOrCapitalAndKeepTheMostImportant()
    {
        var effects = new MapEffects(TestData.Game, Map);
        var date = new DateOnly(2025, 1, 1);
        var region = Map.Country("FRA")!.Regions[0];
        var paris = TestData.Game.Cities.Cities.First(c => c.Country == "FRA" && c.Capital);
        var items = new List<NewsItem>
        {
            new(1, date, "FRA", "economy", "старая", 90),
            new(2, date, "FRA", "economy", "в регионе", 70, Region: region.Id),
            new(3, date, "FRA", "economy", "в столице", 80),
            new(4, date, "DEU", "economy", "неважная", 20),
            new(5, date, "DEU", "economy", "своя неважная", 20, Home: true),
            new(6, date, null, "markets", "о мире", 99),
        };
        var pulses = effects.Pulses(items, afterId: 1);
        Assert.Equal([5, 3, 2], pulses.Select(p => p.NewsId));
        Assert.Equal((region.LabelX, region.LabelY), (pulses[2].X, pulses[2].Y));
        Assert.Equal((paris.X, paris.Y), (pulses[1].X, pulses[1].Y));
        var many = Enumerable.Range(10, 30).Select(i => new NewsItem(i, date, "FRA", "economy", "", 60 + i)).ToList();
        var top = effects.Pulses(many, 0);
        Assert.Equal(TestData.Game.MapEffectsBalance.PulseMax, top.Count);
        Assert.Equal(39, top[0].NewsId);
    }

    [Fact]
    public void TradeRoutesGoToMainPartners()
    {
        var world = GameSetup.NewGame(TestData.Game, 1).Simulation.World;
        var effects = new MapEffects(TestData.Game, Map);
        Assert.Empty(effects.Routes(WorldSnapshot.Capture(world, 1, true, 0)));
        PoliticsActions.PlayAs(world, "MEX");
        var routes = effects.Routes(WorldSnapshot.Capture(world, 1, true, 1));
        Assert.InRange(routes.Count, 1, TestData.Game.MapEffectsBalance.TradePartners);
        // У Мексики главный партнёр — США, и его линия самая толстая.
        Assert.Equal("USA", routes[0].Partner);
        Assert.Equal(routes.Max(r => r.Strength), routes[0].Strength);
        Assert.All(routes, r => Assert.True(r.Share >= TestData.Game.MapEffectsBalance.TradeMinShare));
    }

    [Fact]
    public void FrontIsWhereEnemyAdvances()
    {
        var sim = TestData.WithoutAi(3);
        var world = sim.World;
        Assert.Empty(MapEffects.Front(WorldSnapshot.Capture(world, 1, true, 0)));
        var war = WarModel.Declare(world, "RUS", "UKR");
        Assert.NotNull(war);
        for (var month = 0; month < 6 && war!.Front.Values.All(v => v <= 0); month++)
            sim.RunUntil(world.Date.AddMonths(1));
        var front = MapEffects.Front(WorldSnapshot.Capture(world, 1, true, 1));
        Assert.NotEmpty(front);
        Assert.All(front, id => Assert.Contains(Map.Region(id)!.Country, new[] { "RUS", "UKR" }));
    }
}
