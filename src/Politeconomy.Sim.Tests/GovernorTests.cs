using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Regions;
using Politeconomy.Sim.Save;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Tests;

/// <summary>Губернаторы: есть в каждом регионе игрока, просят, обижаются, выступают против, меняются по закону.</summary>
public class GovernorTests
{
    const string Home = "BRA";

    static World New(string? player = Home, bool? elected = null)
    {
        var world = GameSetup.NewGame(TestData.Game, 5).Simulation.World;
        if (player == null)
            return world;
        if (elected is { } e)
            world.Laws![player].Current["local_government"] = e ? "elected" : "appointed";
        Politics.PoliticsActions.PlayAs(world, player);
        return world;
    }

    static SortedDictionary<string, Governor> All(World world) => world.RegionLife!.Countries[Home].Governors;

    static string Big(World world) => RegionModel.Of(world, Home)[0].Id;

    [Fact]
    public void EveryOwnRegionHasAGovernor()
    {
        var world = New();
        var own = world.Regions.Where(r => r.Owner == Home && r.Controller == Home).Select(r => r.Id).ToHashSet();
        Assert.Equal(own, All(world).Keys.ToHashSet());
        Assert.All(All(world).Values, g => Assert.False(g.Rebel));
        Assert.Equal(All(world).Count, All(world).Values.Select(g => g.Person.Id).Distinct().Count());
        Assert.True(All(world).Values.Max(g => g.Person.Loyalty) - All(world).Values.Min(g => g.Person.Loyalty) > 10);
        Assert.All(world.RegionLife!.Countries.Where(c => c.Key != Home), c => Assert.Empty(c.Value.Governors));
    }

    [Fact]
    public void GovernorsDoNotTouchThePoliticiansNumbers()
    {
        var (watching, playing) = (New(null), New());
        Assert.Equal(watching.Government!.NextId, playing.Government!.NextId);
        Assert.Equal(watching.Random.State, playing.Random.State);
    }

    [Fact]
    public void AppointedCanBeReplacedAndElectedCannot()
    {
        var world = New(elected: false);
        var region = Big(world);
        var g = All(world)[region];
        g.Person.Popularity = 90;
        var (old, mood) = (g.Person, RegionModel.Find(world, region)!.Mood);
        Assert.True(GovernorActions.RequestCandidates(world, Home, region));
        Assert.Equal(TestData.Game.GovernorsBalance.Candidates, g.Candidates.Count);
        Assert.False(GovernorActions.Appoint(world, "ARG", region, 0));
        Assert.True(GovernorActions.Appoint(world, Home, region, 0));
        Assert.NotEqual(old.Id, g.Person.Id);
        Assert.True(RegionModel.Find(world, region)!.Mood < mood, "снятого любимца должны жалеть");
        Assert.False(GovernorActions.RequestCandidates(world, Home, region), "дважды подряд нельзя");

        var other = New(elected: true);
        Assert.All(All(other).Values, x => Assert.NotNull(x.Election));
        Assert.False(GovernorActions.RequestCandidates(other, Home, Big(other)));
    }

    [Fact]
    public void WishesCanBeGrantedOrRefused()
    {
        var world = New();
        var region = Big(world);
        var g = All(world)[region];
        g.Person.Loyalty = 50;
        g.Wish = new GovernorWish("roads", world.Date, world.Date.AddMonths(6));
        Assert.True(RegionActions.Help(world, Home, region, "roads"));
        Assert.Null(g.Wish);
        Assert.Equal(50 + TestData.Game.GovernorsBalance.WishGranted, g.Person.Loyalty, 1e-9);
        g.Wish = new GovernorWish("visit", world.Date, world.Date.AddMonths(6));
        Assert.True(GovernorActions.Refuse(world, Home, region));
        Assert.True(g.Person.Loyalty < 50 + TestData.Game.GovernorsBalance.WishGranted);
        Assert.False(GovernorActions.Refuse(world, Home, region));
    }

    [Fact]
    public void TalksWorkOnceInAWhile()
    {
        var world = New();
        var region = Big(world);
        var g = All(world)[region];
        (g.Person.Loyalty, g.Person.Corruption) = (50, 20);
        Assert.True(GovernorActions.Talk(world, Home, region, "warn"));
        Assert.True(g.Person.Loyalty < 50, "честного угрозы обижают");
        Assert.False(GovernorActions.Talk(world, Home, region, "praise"), "слишком часто");
        (g.Talked, g.Person.Loyalty, g.Person.Corruption) = (null, 50, 80);
        Assert.True(GovernorActions.Talk(world, Home, region, "warn"));
        Assert.True(g.Person is { Loyalty: > 50, Corruption: < 80 });
    }

    [Fact]
    public void BadGovernorWastesHelp()
    {
        double Income(double competence, double corruption)
        {
            var world = New();
            var region = Big(world);
            var p = All(world)[region].Person;
            (p.Competence, p.Corruption) = (competence, corruption);
            RegionActions.Help(world, Home, region, "roads");
            var running = world.RegionLife!.Countries[Home].Programs[0];
            world.RegionLife.Countries[Home].Programs[0] = running with { Started = world.Date.AddYears(-1), Ends = world.Date.AddDays(1) };
            // Любое решение пересчитывает регионы.
            RegionActions.Visit(world, Home, RegionModel.Of(world, Home)[1].Id);
            return RegionModel.Find(world, region)!.Output;
        }
        Assert.True(Income(90, 10) > Income(20, 90));
    }

    [Fact]
    public void YearsPassAndGovernorsLiveTheirLives()
    {
        var sim = GameSetup.NewGame(TestData.Game, 5).Simulation;
        var world = sim.World;
        world.Laws![Home].Current["local_government"] = "elected";
        Politics.PoliticsActions.PlayAs(world, Home);
        var people = All(world).ToDictionary(x => x.Key, x => x.Value.Person.Id);
        var angry = Big(world);
        All(world)[angry].Person.Loyalty = 5;
        sim.RunUntil(world.Date.AddMonths(2));
        Assert.True(All(world)[angry].Rebel);
        Assert.Contains(RegionModel.Find(world, angry)!.Factors, f => f.Label == "Губернатор");
        sim.RunUntil(world.Date.AddMonths(28));
        Assert.Contains(world.Journal, e => e.Kind == "region" && e.Text.Contains("просит"));
        Assert.Contains(All(world), x => x.Value.Person.Id != people[x.Key]);
        Assert.All(All(world).Values, g => Assert.True(g.Election > world.Date));
        Assert.InRange(All(world).Values.Count(g => g.Wish != null), 0, TestData.Game.GovernorsBalance.WishLimit);

        using var file = new MemoryStream();
        SaveGame.Write(world, file);
        file.Position = 0;
        var copy = GameSetup.Resume(SaveGame.Read(TestData.Game, file)).World;
        Assert.Equal(All(world).Select(x => (x.Key, x.Value.Person.Name, x.Value.Wish, x.Value.Election)), All(copy).Select(x => (x.Key, x.Value.Person.Name, x.Value.Wish, x.Value.Election)));
    }

    [Fact]
    public void LoadingDoesNotChangeTheFuture()
    {
        var sim = GameSetup.NewGame(TestData.Game, 5).Simulation;
        Politics.PoliticsActions.PlayAs(sim.World, Home);
        GovernorActions.Talk(sim.World, Home, Big(sim.World), "praise");
        using var file = new MemoryStream();
        SaveGame.Write(sim.World, file);
        file.Position = 0;
        var copy = GameSetup.Resume(SaveGame.Read(TestData.Game, file));
        sim.RunUntil(sim.World.Date.AddMonths(3));
        copy.RunUntil(sim.World.Date);
        Assert.Equal(SaveGame.Hash(sim.World), SaveGame.Hash(copy.World));
    }

    [Fact]
    public void OldSaveGetsGovernorsNextMonth()
    {
        var world = New();
        using var file = new MemoryStream();
        SaveGame.Write(SaveGame.Restore(TestData.Game, SaveGame.Capture(world) with { RegionLife = null }), file);
        file.Position = 0;
        var copy = GameSetup.Resume(SaveGame.Read(TestData.Game, file));
        copy.RunUntil(copy.World.Date.AddMonths(1));
        Assert.NotEmpty(All(copy.World));
    }

    [Fact]
    public void MapMenuNamesTheGovernor()
    {
        var world = New();
        var region = Big(world);
        All(world)[region].Wish = new GovernorWish("visit", world.Date, world.Date.AddMonths(6));
        var menu = MapMenu.ForCountry(TestData.Game, WorldSnapshot.Capture(world, 1, true, 0), Home, region);
        var row = menu.Items.First(i => i.Text.StartsWith("Губернатор", StringComparison.Ordinal));
        Assert.Contains("просит приехать", row.Note);
    }
}
