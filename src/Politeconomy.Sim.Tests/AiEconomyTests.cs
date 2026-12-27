using Politeconomy.Sim.Ai;
using Politeconomy.Sim.Companies;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Diplomacy;
using Politeconomy.Sim.Infrastructure;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Tests;

public class AiEconomyTests
{
    static readonly Lazy<World> ThreeYears = new(() =>
    {
        var sim = GameSetup.NewGame(TestData.Game, 5).Simulation;
        sim.World.PlayerCountry = "BRA";
        sim.RunUntil(sim.World.Date.AddYears(3));
        return sim.World;
    });

    [Fact]
    public void GovernmentsSignSupplyDealsWithinTheLimits()
    {
        var world = ThreeYears.Value;
        var b = TestData.Game.AiEconomyBalance;
        var deals = world.Industry!.Deals;
        Assert.InRange(deals.Count, 200, 198 * b.SupplyMax);
        Assert.All(deals.GroupBy(d => d.Buyer), g => Assert.True(g.Count() <= b.SupplyMax));
        Assert.DoesNotContain(deals, d => d.Buyer == "BRA" || d.Seller == "BRA");
        Assert.True(deals.Count(d => d.Delivered > 0.95) > deals.Count * 0.9);
    }

    [Fact]
    public void GovernmentsBuildInTheirOwnRegions()
    {
        var world = ThreeYears.Value;
        var built = world.Infrastructure!.Countries.SelectMany(c => c.Value.Projects.Where(p => p.Region != null).Select(p => (Country: c.Key, Project: p))).ToList();
        Assert.InRange(built.Count, 10, 300);
        Assert.DoesNotContain(built, x => x.Country == "BRA");
        Assert.All(built, x => Assert.True(x.Project.Cost <= TestData.Game.AiEconomyBalance.SiteCost * 1.8, "надбавка за место невелика"));
        Assert.All(built, x => Assert.Equal(x.Country, world.RegionById(x.Project.Region!)!.Owner));
    }

    [Fact]
    public void GovernmentsRunTheirCompaniesAndThePlayerDecidesAlone()
    {
        var world = ThreeYears.Value;
        Assert.True(world.Companies!.Countries.Count(c => c.Value.List.Any(x => x.Director != null)) > 100);
        Assert.All(world.Companies["BRA"].List, x => Assert.Null(x.Director));
        Assert.False(world.Companies["BRA"].Managed);
        Assert.Contains(world.Ai!.Countries.Values, a => a.Decisions.Any(d => d.Kind is "supply" or "company" && d.Why.Length > 0));
        // Чужие хозяйственные решения — в списках решений стран, а не в журнале игрока.
        Assert.DoesNotContain(world.Journal, j => j.Kind is "company" or "nationalization" or "supply" && j.Country != "BRA");
    }

    [Fact]
    public void LeftGovernmentsNationalizeAndMarketOnesSell()
    {
        (int Bought, int Sold) Run(double view)
        {
            var world = TestData.WithoutAi(3).World;
            var strict = new AiEconomyBalance { DealChance = 1, CompanyMonths = 1, SupplyMax = 0, SiteMax = 0 };
            foreach (var country in world.Countries.Take(40))
                if (Politics.PoliticsModel.HeadParty(world, country.Id) is { } party)
                    party.Position[0] = view;
            for (var month = 0; month < 12; month++)
            {
                foreach (var country in world.Countries.Take(40))
                {
                    var turn = new AiTurn(world, country, world.Ai![country.Id]);
                    DiplomacyModel.BeginTurn(world, country.Id, _ => { });
                    AiEconomy.Consider(turn, strict);
                    DiplomacyModel.EndTurn(world);
                }
                world.Date = world.Date.AddMonths(1);
            }
            var list = world.Countries.Take(40).SelectMany(c => world.Companies![c.Id].List).ToList();
            return (list.Count(x => x.Nationalized != null), list.Count(x => x.Origin == Company.State && x.Ownership != Company.State));
        }
        var (left, right) = (Run(-90), Run(90));
        Assert.True(left.Bought > 20 && left.Bought > left.Sold, $"левые: {left}");
        Assert.True(right.Sold > 20 && right.Bought == 0, $"правые: {right}");
    }

    [Fact]
    public void TakingACompanyOfThePlayersInvestorsIsReported()
    {
        var world = TestData.WithoutAi(3).World;
        world.PlayerCountry = "DEU";
        var x = world.Companies!["ARG"].List.First(c => c.Ownership != Company.State);
        (x.Ownership, x.Holder) = (Company.Foreign, "DEU");
        Assert.False(CompanyDeals.Make(world, "ARG", x.Id, CompanyControl.Take), "не ход Аргентины");
        var relations = DiplomacyModel.Relations(world, "DEU", "ARG");
        DiplomacyModel.BeginTurn(world, "ARG", _ => { });
        Assert.True(CompanyDeals.Make(world, "ARG", x.Id, CompanyControl.Take));
        DiplomacyModel.EndTurn(world);
        DiplomacyModel.Flush(world);
        Assert.True(DiplomacyModel.Relations(world, "DEU", "ARG") < relations);
        Assert.Contains(world.Journal, j => j.Country == "DEU" && j.Text.Contains(x.Name));
    }
}
