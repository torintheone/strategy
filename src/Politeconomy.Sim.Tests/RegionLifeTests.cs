using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Infrastructure;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Regions;
using Politeconomy.Sim.Save;
using Politeconomy.Sim.Text;
using Politeconomy.Sim.Views;

namespace Politeconomy.Sim.Tests;

/// <summary>Регионы: свой доход, безработица и настроение; поездки, помощь и правило для бедных регионов.</summary>
public class RegionLifeTests
{
    const string Home = "BRA";

    static Simulation New(string? player = Home)
    {
        var sim = GameSetup.NewGame(TestData.Game, 5).Simulation;
        if (player != null)
            Politics.PoliticsActions.PlayAs(sim.World, player);
        return sim;
    }

    /// <summary>Партия через 13 месяцев без решений: её тесты только читают.</summary>
    static readonly Lazy<Simulation> Year = new(() =>
    {
        var sim = New();
        sim.RunUntil(sim.World.Date.AddMonths(13));
        return sim;
    });

    /// <summary>Записать и прочитать снова, как это делает игра.</summary>
    static World Reload(SaveState state)
    {
        using var file = new MemoryStream();
        SaveGame.Write(SaveGame.Restore(TestData.Game, state), file);
        file.Position = 0;
        return GameSetup.Resume(SaveGame.Read(TestData.Game, file)).World;
    }

    static RegionLife Poor(World world) => RegionModel.Of(world, Home).Where(r => r.Share > 0.02).MinBy(r => r.Income)!;

    [Fact]
    public void RegionsAddUpToTheCountry()
    {
        var world = Year.Value.World;
        foreach (var country in world.Countries)
        {
            var list = RegionModel.Of(world, country.Id);
            Assert.True(list.Count > 0, country.Id + ": нет регионов");
            Assert.Equal(1, list.Sum(r => r.Share), 1e-9);
            Assert.Equal(1, list.Sum(r => r.Share * r.Income), 1e-9);
            Assert.Equal(world.Economy![country.Id].Unemployment * 100, list.Sum(r => r.Share * r.Unemployment), 1e-6);
            Assert.Equal(country.Stat("satisfaction"), list.Sum(r => r.Share * r.Mood), 1.0);
            foreach (var r in list)
            {
                Assert.InRange(r.Income, 0.05, 12);
                Assert.InRange(r.Mood, 0, 100);
                Assert.InRange(r.Unemployment, 0, 90);
                Assert.Equal(1, r.Industries.Sum(), 1e-6);
                if (r.Mood is > 0 and < 100)
                    Assert.Equal(r.Mood, r.Factors.Sum(f => f.Value), 3.0);
            }
        }
    }

    [Fact]
    public void KnownRegionsLookLikeThemselves()
    {
        var world = Year.Value.World;
        var names = TestData.Game.Regions.Regions.Where(r => r.Country == Home).ToDictionary(r => r.Name, r => r.Id);
        var paulo = RegionModel.Find(world, names["Сан-Паулу"])!;
        Assert.True(paulo.Income > 1.1, $"Сан-Паулу {paulo.Income}");
        Assert.True(paulo.Income > 1.5 * Poor(world).Income);
        var moods = RegionModel.Of(world, Home).Select(r => r.Mood).ToList();
        Assert.True(moods.Max() - moods.Min() > 5, "настроение регионов почти одинаковое");
    }

    [Fact]
    public void HistoryIsKeptForThePlayer()
    {
        var world = Year.Value.World;
        Assert.All(RegionModel.Of(world, Home), r => Assert.NotEmpty(world.RegionLife!.History[r.Id]));
        Assert.DoesNotContain(RegionModel.Of(world, "ARG"), r => world.RegionLife!.History.ContainsKey(r.Id));
        // Бюджет меняют только решения: своих мы не принимали, а ИИ каждое записывает.
        Assert.DoesNotContain(world.RegionLife!.Countries[Home].Effects.Keys, k => k.StartsWith("spending.", StringComparison.Ordinal));
        Assert.All(world.RegionLife.Countries.Where(c => c.Key != Home && world.Ai!.Countries.GetValueOrDefault(c.Key)?.Decisions.Any(d => d.Kind == "region") != true),
            c => Assert.Empty(c.Value.Effects));
    }

    [Fact]
    public void VisitCheersTheRegionOnceInAWhile()
    {
        var world = New().World;
        var before = Poor(world);
        Assert.False(RegionActions.Visit(world, "ARG", RegionModel.Of(world, "ARG")[0].Id), "чужой страной управлять нельзя");
        Assert.False(RegionActions.Visit(world, Home, RegionModel.Of(world, "ARG")[0].Id), "в чужой регион с поездкой нельзя");
        Assert.True(RegionActions.Visit(world, Home, before.Id));
        Assert.True(RegionModel.Find(world, before.Id)!.Mood > before.Mood + 3);
        Assert.NotNull(RegionActions.WhyNoVisit(world, Home, before.Id));
        Assert.False(RegionActions.Visit(world, Home, before.Id));
    }

    [Fact]
    public void HelpCostsMoneyAndChangesTheRegion()
    {
        var sim = New();
        var world = sim.World;
        var before = Poor(world);
        var place = before.Income;
        Assert.True(RegionActions.Help(world, Home, before.Id, "jobs"));
        Assert.True(RegionActions.Help(world, Home, before.Id, "roads"));
        Assert.False(RegionActions.Help(world, Home, before.Id, "roads"), "вторая такая же");
        var fx = world.RegionLife!.Countries[Home].Effects;
        Assert.True(fx.Where(x => x.Key.StartsWith("spending.", StringComparison.Ordinal)).Sum(x => x.Value) > 0);
        var twin = New().World;
        sim.RunUntil(world.Date.AddMonths(37));
        var other = new Simulation(twin, GameSetup.Systems());
        other.RunUntil(world.Date);
        var (helped, alone) = (RegionModel.Find(world, before.Id)!, RegionModel.Find(twin, before.Id)!);
        Assert.True(helped.Income > alone.Income * 1.02, $"доход {alone.Income} → {helped.Income} (на старте {place})");
        // Рабочие места закончились на 24-м месяце, но часть осталась.
        Assert.True(helped.Unemployment < alone.Unemployment - 0.5, $"безработица {alone.Unemployment} → {helped.Unemployment}");
        Assert.Empty(world.RegionLife.Countries[Home].Programs);
        Assert.DoesNotContain(world.RegionLife.Countries[Home].Effects.Keys, k => k.StartsWith("spending.", StringComparison.Ordinal));
    }

    [Fact]
    public void ProgramsAreLimitedAndStoppingUpsets()
    {
        var world = New().World;
        var limit = TestData.Game.RegionsBalance.ProgramLimit;
        var regions = RegionModel.Of(world, Home).Take(limit + 1).ToList();
        foreach (var r in regions.Take(limit))
            Assert.True(RegionActions.Help(world, Home, r.Id, "payments"));
        Assert.False(RegionActions.Help(world, Home, regions[limit].Id, "payments"));
        var first = regions[0];
        var happy = RegionModel.Find(world, first.Id)!.Mood;
        Assert.True(RegionActions.Stop(world, Home, first.Id, "payments"));
        Assert.True(RegionModel.Find(world, first.Id)!.Mood < Math.Min(happy, first.Mood));
        Assert.True(RegionActions.Help(world, Home, regions[limit].Id, "payments"));
    }

    [Fact]
    public void SupportNarrowsTheGap()
    {
        var world = New().World;
        double Gap() => RegionModel.Of(world, Home).Max(r => r.Income) / RegionModel.Of(world, Home).Min(r => r.Income);
        var before = Gap();
        Assert.True(RegionActions.SetSupport(world, Home, "strong"));
        Assert.True(Gap() < before);
        Assert.True(world.RegionLife!.Countries[Home].Effects["spending.social"] > 0);
        Assert.False(RegionActions.SetSupport(world, Home, "weak"), "чаще раза в год менять нельзя");
    }

    [Fact]
    public void OwnFactoryGivesWorkToItsRegion()
    {
        var sim = New();
        var world = sim.World;
        var region = Poor(world);
        var harm = RegionModel.Find(world, region.Id)!.Unemployment;
        Assert.True(InfrastructureModel.Start(world, Home, "car_plant", "budget", region: region.Id));
        var twin = New().World;
        var plant = world.Infrastructure![Home].Projects[^1];
        sim.RunUntil(world.Date.AddYears(4));
        new Simulation(twin, GameSetup.Systems()).RunUntil(world.Date);
        Assert.True(plant.Done);
        Assert.True(RegionModel.Find(world, region.Id)!.Unemployment < RegionModel.Find(twin, region.Id)!.Unemployment, $"на старте {harm}");
    }

    [Fact]
    public void SaveKeepsRegions()
    {
        var sim = New();
        var world = sim.World;
        var poor = Poor(world);
        RegionActions.Visit(world, Home, poor.Id);
        RegionActions.Help(world, Home, poor.Id, "roads");
        sim.RunUntil(world.Date.AddMonths(2));
        var copy = Reload(SaveGame.Capture(world));
        var (a, b) = (RegionModel.Find(world, poor.Id)!, RegionModel.Find(copy, poor.Id)!);
        Assert.Equal(a.Mood, b.Mood, 1e-9);
        Assert.Equal(a.Income, b.Income, 1e-9);
        Assert.Equal(world.RegionLife!.Countries[Home].Programs, copy.RegionLife!.Countries[Home].Programs);
    }

    [Fact]
    public void OldSaveGetsRegions()
    {
        var world = Reload(SaveGame.Capture(New().World) with { RegionLife = null });
        Assert.NotEmpty(RegionModel.Of(world, Home));
    }

    [Fact]
    public void OccupiedRegionBelongsToWhoControlsIt()
    {
        var world = New().World;
        var region = world.Regions.First(r => r.Controller == "BOL" && r.Info.Population > 0);
        // Карта уже посчитана: смена границ должна дойти до неё сразу, а не через месяц.
        Assert.Equal("BOL", RegionModel.All(world)[region.Id].Country);
        world.TransferControl(region.Id, Home);
        Assert.Equal(Home, RegionModel.All(world)[region.Id].Country);
        Assert.Contains(RegionModel.Of(world, Home), r => r.Id == region.Id);
        Assert.DoesNotContain(RegionModel.Of(world, "BOL"), r => r.Id == region.Id);
        Assert.Equal(1, RegionModel.Of(world, Home).Sum(r => r.Share), 1e-9);
        Assert.False(RegionActions.Help(world, Home, region.Id, "roads"), "занятому чужому региону помогать нельзя");
    }

    [Fact]
    public void MapAndMenuShowRegions()
    {
        var world = New().World;
        var shot = WorldSnapshot.Capture(world, 1, true, 0);
        var poor = Poor(world);
        var info = TestData.Game.Regions.Regions.First(r => r.Id == poor.Id);
        var menu = MapMenu.ForCountry(TestData.Game, shot, Home, poor.Id);
        Assert.Contains(menu.Items, i => i.Command == "region:" + poor.Id);
        var help = menu.Items.First(i => i.Text == "Помочь региону").Items!;
        Assert.Equal(TestData.Game.RegionEconomy.Programs.Count + 1, help.Count);
        Assert.All(help, i => Assert.True(i.Enabled, i.Text));
        var foreign = RegionModel.Of(world, "ARG")[0].Id;
        var other = MapMenu.ForCountry(TestData.Game, shot, "ARG", foreign);
        Assert.Contains(other.Items, i => i.Command == "region:" + foreign);
        Assert.DoesNotContain(other.Items, i => i.Text == "Помочь региону");
        Assert.Equal("в 2,5 раза ниже среднего", RegionText.Income(0.4).Replace(Fmt.Nbsp, ' '));
        Assert.Equal("как в среднем по стране", RegionText.Income(1.01));
        Assert.NotEmpty(info.Name);
    }
}
