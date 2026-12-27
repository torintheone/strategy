using Politeconomy.Sim.Companies;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Infrastructure;
using Politeconomy.Sim.Laws;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Save;

namespace Politeconomy.Sim.Tests;

public class SiteTests
{
    const string Home = "BRA";

    static (Engine.Simulation Sim, World World) Player(string country = Home)
    {
        var sim = TestData.WithoutAi(3);
        sim.World.PlayerCountry = country;
        return (sim, sim.World);
    }

    static ProjectRecord Record(string id) => TestData.Game.Infrastructure.Projects.First(p => p.Id == id);

    static string Largest(World world, string country = Home) => world.Regions.Where(r => r.Owner == country).MaxBy(r => r.Info.Population)!.Id;

    /// <summary>Достроить последнюю стройку сразу: ход мира здесь не важен.</summary>
    static Project Finish(World world, string country = Home)
    {
        var p = world.Infrastructure![country].Projects[^1];
        p.Ends = world.Date;
        InfrastructureModel.Update(world, world[country], world.Infrastructure[country]);
        return p;
    }

    [Fact]
    public void SitesNeedOwnRegionAndOtherProjectsDoNotTakeOne()
    {
        var (_, world) = Player();
        var region = Largest(world);
        Assert.False(InfrastructureModel.Start(world, Home, "car_plant", "budget"), "заводу нужна область");
        Assert.False(InfrastructureModel.Start(world, Home, "car_plant", "budget", region: Largest(world, "ARG")), "чужая область");
        Assert.False(InfrastructureModel.Start(world, Home, "car_plant", "budget", region: region, size: 3), "нет такого размера");
        Assert.False(InfrastructureModel.Start(world, Home, "highways", "budget", region: region), "дороги строят по всей стране");
        world.TransferControl(region, "ARG");
        Assert.False(InfrastructureModel.Start(world, Home, "car_plant", "budget", region: region), "область занята");
        world.TransferControl(region, Home);
        Assert.True(InfrastructureModel.Start(world, Home, "car_plant", "budget", region: region));
        Assert.Contains(world.Journal, j => j.Kind == "project" && j.Text.Contains(world.RegionById(region)!.Name));
        Assert.True(LawModel.Effect(world, Home, "spending.industry") > 0);
    }

    [Fact]
    public void StateFactoryAddsCapacityJobsAndAStateCompany()
    {
        var (_, world) = Player();
        var i = CompanyModel.Index(world.Data, "machinery");
        var e = world.Economy![Home];
        Assert.True(InfrastructureModel.Start(world, Home, "car_plant", "loan", "CHN", Largest(world), 2));
        var before = e.Capital[i];
        var p = Finish(world);
        Assert.True(p.Done && p.Jobs > 0);
        Assert.Equal(before + p.Amount, e.Capital[i], before * 1e-3);
        var company = world.Companies![Home].List.Single(x => x.Id == p.Company);
        Assert.Equal((Company.State, "cars"), (company.Ownership, company.Branch));
        Assert.Equal(p.Amount / (before + p.Amount), company.Share, 6);
        Assert.True(world.Companies[Home].List.Where(x => x.Industry == "machinery").Sum(x => x.Share) < 1);
        Assert.True(world.Companies[Home].Dividends > 0, "прибыль нового завода идёт в бюджет");
        Assert.True(LawModel.Effect(world, Home, "natural_unemployment") < 0);
        // Второй завод достаётся той же компании.
        Assert.True(InfrastructureModel.Start(world, Home, "car_plant", "budget", region: Largest(world)));
        Assert.Equal(company.Id, Finish(world).Company);
    }

    [Fact]
    public void InvestorBuildsForHimselfAndBudgetPaysAPart()
    {
        var (_, world) = Player("DEU");
        double Spending(string financing)
        {
            var (_, w) = Player("DEU");
            Assert.True(InfrastructureModel.Start(w, "DEU", "chip_plant", financing, region: Largest(w, "DEU")));
            return LawModel.Effect(w, "DEU", "spending.industry");
        }
        Assert.Equal(world.Data.InfrastructureBalance.SiteSubsidy, Spending("ppp") / Spending("budget"), 6);
        Assert.True(InfrastructureModel.Start(world, "DEU", "chip_plant", "ppp", region: Largest(world, "DEU")));
        var p = Finish(world, "DEU");
        Assert.Null(p.Concession);
        Assert.NotEqual(Company.State, world.Companies!["DEU"].List.Single(x => x.Id == p.Company).Ownership);
        Assert.False(world.Companies["DEU"].Managed);
    }

    [Fact]
    public void PlaceChangesThePrice()
    {
        var data = TestData.Game;
        double Cost(string site, string region, double jobs = 0) => SiteModel.At(data, Record(site), region, jobs).Cost;
        var regions = data.Regions.Regions;
        var mountains = data.Terrain.Regions.ToDictionary(t => t.Id, t => t.Mountains);
        var empty = regions.Where(r => r.Country == "RUS").MinBy(r => r.Population / r.AreaKm2)!.Id;
        var plain = regions.Where(r => r.Country == "DEU" && mountains[r.Id] == 0).MaxBy(r => r.Population)!.Id;
        var high = regions.Where(r => r.Country == "BRA").MaxBy(r => mountains[r.Id])!.Id;
        Assert.Equal(1, Cost("car_plant", plain), 6);
        Assert.True(Cost("car_plant", empty) > 1.2);
        Assert.True(Cost("car_plant", high) > 1.1);
        Assert.True(Cost("hydro_plant", plain) > Cost("hydro_plant", high));
        Assert.True(Cost("car_plant", plain, 1e6) > Cost("car_plant", plain, 1000));
    }

    [Fact]
    public void CountryCannotBuildWhatItCannotAffordOrTooMuchAtOnce()
    {
        var (_, small) = Player("BEN");
        Assert.NotNull(InfrastructureModel.Quote(small, small["BEN"], Record("refinery")).Unavailable);
        Assert.NotNull(InfrastructureModel.Quote(small, small["BEN"], Record("oil_field")).Unavailable);
        Assert.Null(InfrastructureModel.Quote(small, small["BEN"], Record("textile_plant")).Unavailable);
        var (_, world) = Player();
        for (var n = 0; n < world.Data.InfrastructureBalance.SiteLimit; n++)
            Assert.True(InfrastructureModel.Start(world, Home, "food_plant", "budget", region: Largest(world), size: 0));
        Assert.False(InfrastructureModel.Start(world, Home, "food_plant", "budget", region: Largest(world), size: 0));
        Assert.True(InfrastructureModel.Start(world, Home, "highways", "budget"), "обычным стройкам предел не мешает");
    }

    [Fact]
    public void OccupationStopsWorkAndLostRegionTakesTheSiteAway()
    {
        var (_, world) = Player();
        var region = Largest(world);
        var c = world.Infrastructure![Home];
        Assert.True(InfrastructureModel.Start(world, Home, "steel_mill", "budget", region: region));
        var ends = c.Projects[0].Ends;
        world.TransferControl(region, "ARG");
        InfrastructureModel.Update(world, world[Home], c);
        Assert.Equal(ends.AddMonths(1), c.Projects[0].Ends);
        world.TransferOwnership(region, "ARG");
        InfrastructureModel.Update(world, world[Home], c);
        Assert.Empty(c.Projects);
        Assert.Contains(world.Journal, j => j.Kind == "project" && j.Text.StartsWith("Потеряно", StringComparison.Ordinal));
        Assert.Equal(0, LawModel.Effect(world, Home, "spending.industry"), 9);
    }

    [Fact]
    public void DirtySitesAngerMoreWhereMorePeopleLive()
    {
        double Mood(Func<IEnumerable<Region>, Region> pick)
        {
            var (_, world) = Player();
            Assert.True(InfrastructureModel.Start(world, Home, "steel_mill", "budget", region: pick(world.Regions.Where(r => r.Owner == Home)).Id));
            Finish(world);
            return world.Infrastructure![Home].Mood[0];
        }
        var (crowded, empty) = (Mood(r => r.MaxBy(x => x.Info.Population)!), Mood(r => r.MinBy(x => x.Info.Population)!));
        Assert.True(crowded < empty && empty < 0);
    }

    [Fact]
    public void SitesSurviveSavingAndTheGameGoesOnTheSame()
    {
        var (sim, world) = Player();
        Assert.True(InfrastructureModel.Start(world, Home, "textile_plant", "budget", region: Largest(world)));
        world.Infrastructure![Home].Projects[0].Ends = world.Date.AddMonths(2);
        using var stream = new MemoryStream();
        SaveGame.Write(world, stream);
        stream.Position = 0;
        var loaded = new Engine.Simulation(GameSetup.Resume(SaveGame.Read(TestData.Game, stream)).World, TestData.QuietSystems());
        sim.RunUntil(world.Date.AddMonths(4));
        loaded.RunUntil(world.Date);
        Assert.True(world.Infrastructure[Home].Projects[0].Done);
        Assert.Equal(SaveGame.Hash(world), SaveGame.Hash(loaded.World));
    }
}
