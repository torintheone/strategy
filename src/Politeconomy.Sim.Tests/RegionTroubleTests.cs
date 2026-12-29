using Politeconomy.Sim.Companies;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Regions;
using Politeconomy.Sim.Save;
using Politeconomy.Sim.Society;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Tests;

/// <summary>Где начинается беда: протесты по регионам, закрытие заводов и помощь, которую страны под управлением ИИ дают своим регионам.</summary>
public class RegionTroubleTests
{
    const string Home = "BRA";

    static Simulation New()
    {
        var sim = GameSetup.NewGame(TestData.Game, 5).Simulation;
        PoliticsActions.PlayAs(sim.World, Home);
        return sim;
    }

    static PlantClosure Threat(World world, string industry = "machinery") =>
        ClosureModel.Announce(world, Home, world.Companies![Home].List.First(x => x.Industry == industry && x.Ownership != Company.State))!;

    static double Jobless(World world, string region) => RegionModel.Find(world, region)!.Unemployment;

    static void Months(Simulation sim, int months) => sim.RunUntil(sim.World.Date.AddMonths(months));

    static World Reload(World world)
    {
        using var file = new MemoryStream();
        SaveGame.Write(world, file);
        file.Position = 0;
        return SaveGame.Read(TestData.Game, file);
    }

    [Fact]
    public void ProtestStartsInOneRegionAndSpreadsWithItsStage()
    {
        var world = New().World;
        var (country, p) = (world[Home], world.Politics![Home]);
        var protest = ProtestModel.Start(world, country, p, ClassIds.Skilled, "mood", 0);
        var start = Assert.Single(protest.Regions);
        Assert.Contains(world.RegionById(start)!.Name, world.Journal[^1].Text);

        protest.Stage = 3;
        for (var i = 0; i < 12; i++)
            ProtestPlaces.Month(world, country, p);
        double Covered() => RegionModel.Of(world, Home).Where(r => protest.Regions.Contains(r.Id)).Sum(r => r.Share);
        var wide = Covered();
        Assert.True(wide >= world.Data.RegionTroubleBalance.Reach[3], $"охвачено {wide:P0}");
        Assert.Equal(protest.Regions.Count, protest.Regions.Distinct().Count());

        protest.Stage = 0;
        ProtestPlaces.Month(world, country, p);
        Assert.Equal([start], protest.Regions);
    }

    [Fact]
    public void ProtestsStartWhereLifeIsWorse()
    {
        var world = New().World;
        var life = RegionModel.Of(world, Home).ToDictionary(r => r.Id);
        var average = life.Values.Sum(r => r.Share * r.Mood);
        var moods = new List<double>();
        for (var i = 0; i < 40; i++)
        {
            var protest = new Protest { Id = 1000 + i, Class = ClassIds.Unskilled };
            ProtestPlaces.Begin(world, world[Home], protest, null);
            moods.Add(life[protest.Regions[0]].Mood);
        }
        Assert.True(moods.Average() < average - 1, $"настроение там {moods.Average():F1}, по стране {average:F1}");
        Assert.True(moods.Distinct().Count() > 5, "протесты начинаются в одних и тех же местах");
    }

    [Fact]
    public void HelpWhereItStartedCalmsTheProtest()
    {
        var world = New().World;
        var p = world.Politics![Home];
        var regions = RegionModel.Of(world, Home);
        var protest = ProtestModel.Start(world, world[Home], p, ClassIds.Skilled, "closure", 1, region: regions[3].Id);
        protest.Regions.Add(regions[4].Id);
        Assert.True(RegionActions.Help(world, Home, regions[4].Id, "jobs"));
        Assert.Equal(0, protest.Calm);
        Assert.True(RegionActions.Help(world, Home, regions[3].Id, "jobs"));
        Assert.Equal(world.Data.RegionTroubleBalance.HelpCalm, protest.Calm, 9);
        Assert.Contains(RegionModel.Find(world, regions[3].Id)!.Factors, f => f.Label == "Протесты на улицах" && f.Value < 0);
    }

    [Fact]
    public void ClosingAPlantCostsJobsAndMoodThere()
    {
        var world = New().World;
        var x = Threat(world);
        var (jobs, mood) = (Jobless(world, x.Region), RegionModel.Find(world, x.Region)!.Mood);
        Assert.True(ClosureModel.Answer(world, Home, x.Id, ClosureModel.Ignore));
        Assert.Empty(world.RegionLife!.Countries[Home].Closures);
        Assert.True(Jobless(world, x.Region) > jobs + x.Points * 0.5, $"{jobs:F2} → {Jobless(world, x.Region):F2}, ждали +{x.Points:F2}");
        Assert.True(RegionModel.Find(world, x.Region)!.Mood < mood - 3);
        Assert.True(world.RegionLife.Countries[Home].Effects["natural_unemployment"] > 0);
    }

    [Fact]
    public void MoneyKeepsThePlantAndCostsTheBudget()
    {
        var sim = New();
        var world = sim.World;
        var x = Threat(world);
        var jobs = Jobless(world, x.Region);
        Assert.True(ClosureModel.Answer(world, Home, x.Id, "support"));
        Assert.Equal(jobs, Jobless(world, x.Region), 6);
        Assert.Equal(x.Wages * 0.7, world.RegionLife!.Countries[Home].Effects["spending.industry"], 9);
        Assert.False(ClosureModel.Answer(world, Home, x.Id, "close"));
        // Через два года деньги кончаются: завод либо встал на ноги, либо просит снова.
        Months(sim, 25);
        Assert.DoesNotContain(world.RegionLife.Countries[Home].Closures, o => o.Id == x.Id && o.Decision != null);
    }

    [Fact]
    public void BuyingTheCompanySavesThePlant()
    {
        var world = New().World;
        var x = Threat(world);
        Assert.Null(ClosureModel.WhyNot(world, Home, x, ClosureModel.Buy));
        Assert.True(ClosureModel.Price(world, Home, x) > 0);
        Assert.True(ClosureModel.Answer(world, Home, x.Id, ClosureModel.Buy));
        Assert.Equal(Company.State, world.Companies![Home].List.First(c => c.Id == x.Company).Ownership);
        Assert.Empty(world.RegionLife!.Countries[Home].Closures);
    }

    [Fact]
    public void SilenceMeansTheOwnerCloses()
    {
        var sim = New();
        var world = sim.World;
        var x = Threat(world);
        Months(sim, world.Data.RegionTroubleBalance.AnswerMonths + 1);
        Assert.DoesNotContain(world.RegionLife!.Countries[Home].Closures, o => o.Id == x.Id);
        Assert.True(world.RegionLife.Memory[x.Region].Jobs < 0);
        Assert.True(world.RegionLife.Memory[x.Region].Closed > 0);
    }

    [Fact]
    public void ProtestAfterAClosureStartsInTheSameRegion()
    {
        // Вероятность меньше единицы: из многих закрытий протест вызовет часть, и каждый — на своём месте.
        var started = 0;
        var world = New().World;
        foreach (var company in world.Companies![Home].List.Where(c => c.Ownership != Company.State && c.Industry is "machinery" or "food" or "metallurgy" or "chemicals").Take(12).ToList())
        {
            if (company.Ownership == Company.State)
                continue;
            world.Politics![Home].Protests.Clear();
            var x = ClosureModel.Announce(world, Home, company)!;
            Assert.True(ClosureModel.Answer(world, Home, x.Id, ClosureModel.Ignore));
            if (world.Politics[Home].Protests.SingleOrDefault() is not { } protest)
                continue;
            started++;
            Assert.Equal("closure", protest.Cause);
            Assert.Equal([x.Region], protest.Regions);
        }
        Assert.InRange(started, 2, 11);
    }

    [Fact]
    public void ThreatsAreSavedAndTheFutureIsTheSame()
    {
        var sim = New();
        var world = sim.World;
        ClosureModel.Answer(world, Home, Threat(world).Id, "support");
        Threat(world, "food");
        ProtestModel.Start(world, world[Home], world.Politics![Home], ClassIds.Skilled, "mood", 2);
        Months(sim, 1);
        var copy = GameSetup.Resume(Reload(world));
        Months(sim, 5);
        Months(copy, 5);
        string Trouble(World w) => string.Join('\n', w.RegionLife!.Countries[Home].Closures.Select(x => $"{x.Id} {x.Region} {x.Decision} {x.Until} {x.Deadline}"))
            + string.Join('\n', w.Countries.SelectMany(c => w.Politics![c.Id].Protests.Select(p => $"{c.Id} {p.Class} {p.Stage} {string.Join(',', p.Regions)}")))
            + string.Join('\n', w.RegionLife.Countries.SelectMany(c => c.Value.Programs.Select(p => $"{p.Region} {p.Program} {p.Cost:R}")));
        Assert.Equal(Trouble(world), Trouble(copy.World));
        Assert.Equal(world.Economy![Home].RealGdp, copy.World.Economy![Home].RealGdp);
    }

    [Fact]
    public void OtherCountriesHelpTheirOwnRegions()
    {
        var sim = New();
        var world = sim.World;
        Months(sim, 24);
        var decisions = world.Ai!.Countries.SelectMany(a => a.Value.Decisions.Where(d => d.Kind == "region").Select(d => (Country: a.Key, Decision: d))).ToList();
        Assert.InRange(decisions.Count, 20, 190);
        Assert.All(decisions, d => Assert.False(string.IsNullOrWhiteSpace(d.Decision.Why)));
        Assert.DoesNotContain(decisions, d => d.Country == Home);
        var b = world.Data.AiEconomyBalance;
        foreach (var (id, c) in world.RegionLife!.Countries.Where(c => c.Key != Home))
        {
            Assert.True(c.Programs.Count <= b.RegionMax, id);
            Assert.All(c.Programs, p => Assert.True(p.Cost <= b.RegionCost && world.RegionById(p.Region)!.Controller == id));
            // Заводы закрываются только у игрока: чужие компании ведут себя как прежде.
            Assert.Empty(c.Closures);
        }
    }

    [Fact]
    public void SnapshotAndMenuKnowAboutTheTrouble()
    {
        var world = New().World;
        var x = Threat(world);
        ProtestModel.Start(world, world[Home], world.Politics![Home], ClassIds.Skilled, "closure", 2, region: x.Region);
        var snapshot = WorldSnapshot.Capture(world, 1, true, 0);
        var closure = Assert.Single(snapshot.Regions!.Closures);
        Assert.Equal(world.Data.RegionEconomy.Closures.Choices.Count, closure.WhyNot.Count);
        var protest = Assert.Single(snapshot.Countries[Home].Politics!.Protests!, p => p.Cause == "closure");
        Assert.Contains(TroubleText.Name(world.Data, x.Region), TroubleText.Where(world.Data, snapshot, protest));
        var menu = MapMenu.ForCountry(world.Data, snapshot, Home, x.Region);
        Assert.Contains(menu.Items, i => i.Command == $"closure:{x.Id}");
        Assert.Contains(menu.Items, i => i.Command == $"protest:{protest.Id}");
    }
}
