using Politeconomy.Sim.Companies;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Save;

namespace Politeconomy.Sim.Tests;

public class CompanyTests
{
    static CompanyAccounts Accounts(World world, string country, string branch) =>
        CompanyModel.Accounts(world, world[country], world.Companies![country].List.First(c => c.Branch == branch));

    [Fact]
    public void EveryMarketIndustryHasItsOwnCompanies()
    {
        var world = TestData.WithoutAi(3).World;
        foreach (var country in new[] { "DEU", "BRA", "RUS", "USA" })
        {
            var list = world.Companies![country].List;
            foreach (var record in TestData.Game.Companies.Industries)
            {
                var e = world.Economy![country];
                var companies = list.Where(c => c.Industry == record.Industry).ToList();
                if (e.Output[CompanyModel.Index(TestData.Game, record.Industry)] / e.RealGdp < TestData.Game.CompaniesBalance.MinShare)
                {
                    // В Германии почти нет своей нефти.
                    Assert.Empty(companies);
                    continue;
                }
                Assert.Equal(record.Big, companies.Sum(c => c.Share), 6);
            }
            Assert.Contains(list, c => c.Branch == "cars");
            Assert.Contains(list, c => c.Branch == "tools");
            Assert.Equal(list.Count, list.Select(c => c.Name).Distinct().Count());
        }
        Assert.All(world.Companies!.Countries.Values, c => Assert.True(c.List.Count < 80));
    }

    [Fact]
    public void NamesAvoidRealFirmsAndOwnersAreKnown()
    {
        var world = TestData.WithoutAi(3).World;
        var file = TestData.Game.Companies;
        foreach (var c in world.Companies!.Countries.Values.SelectMany(c => c.List))
        {
            Assert.DoesNotContain(file.Branch(c.Industry, c.Branch).Words, w => file.Banned.Contains(c.Name.Replace(" " + w, "")));
            if (c.Ownership == Company.Family)
                Assert.Contains(' ', c.Holder);
            else if (c.Ownership == Company.Foreign)
                Assert.NotNull(world.ById(c.Holder));
            else
                Assert.Equal("", c.Holder);
        }
        double StateShare(string id) => world.Companies[id].List.Average(c => c.Ownership == Company.State ? 1.0 : 0);
        Assert.True(StateShare("CHN") > StateShare("USA"));
    }

    [Fact]
    public void MostCompaniesEarnMoneyAtStart()
    {
        var world = TestData.WithoutAi(3).World;
        var margins = world.Countries.SelectMany(c => world.Companies![c.Id].List.Select(x => CompanyModel.Accounts(world, c, x).Margin)).Order().ToList();
        Assert.InRange(margins[margins.Count / 2], 0.05, 0.2);
        Assert.True(margins.Count(m => m < 0) < margins.Count * 0.05);
    }

    [Fact]
    public void PricesOfGoodsChangeProfit()
    {
        var world = TestData.WithoutAi(3).World;
        const string id = "DEU";
        var goods = TestData.Game.Chains.Goods.ToList();
        var price = world.Industry![id].PriceGoods;
        var (cars, tools, bank, refining) = (Accounts(world, id, "cars"), Accounts(world, id, "tools"), Accounts(world, id, "bank"), Accounts(world, id, "refining"));
        price[goods.FindIndex(g => g.Industry == "chemicals")] = 1.5;
        // Пластик дорожает: автозаводу хуже, чем станкостроителю, банку почти всё равно.
        var (cars2, tools2) = (Accounts(world, id, "cars"), Accounts(world, id, "tools"));
        Assert.True(cars2.Margin < cars.Margin);
        Assert.True(cars.Margin - cars2.Margin > tools.Margin - tools2.Margin);
        Assert.Equal(bank.Margin, Accounts(world, id, "bank").Margin, 6);
        price[goods.FindIndex(g => g.Industry == "chemicals")] = 1;
        var oil = Accounts(world, "SAU", "oil_gas");
        price[goods.FindIndex(g => g.Industry == "oil_gas")] = world.Industry["SAU"].PriceGoods[goods.FindIndex(g => g.Industry == "oil_gas")] = 1.4;
        Assert.True(Accounts(world, id, "refining").Margin < refining.Margin);
        Assert.True(Accounts(world, "SAU", "oil_gas").Profit > oil.Profit * 1.2);
    }

    [Fact]
    public void WithoutPlayerDecisionsTheWorldEconomyDoesNotDependOnCompanies()
    {
        var with = TestData.WithoutAi(3);
        var without = TestData.WithoutAi(3);
        foreach (var c in without.World.Companies!.Countries.Values)
            c.List.Clear();
        with.RunUntil(with.World.Date.AddMonths(14));
        without.RunUntil(without.World.Date.AddMonths(14));
        with.World.Companies = without.World.Companies = null;
        Assert.Equal(SaveGame.Hash(without.World), SaveGame.Hash(with.World));
    }

    [Fact]
    public void LosingCompanyShrinksAndGoesBankrupt()
    {
        var world = TestData.WithoutAi(3).World;
        const string id = "FRA";
        world.PlayerCountry = id;
        var companies = world.Companies![id];
        var weak = companies.List.First(c => c.Branch == "retail" && c.Ownership != Company.State);
        var (share, name, total) = (weak.Share, weak.Name, companies.List.Where(c => c.Industry == "trade").Sum(c => c.Share));
        for (var year = 1; year <= 20 && companies.List.Contains(weak); year++)
        {
            world.Date = new DateOnly(2026 + year, 1, 1);
            weak.Efficiency = -1;
            CompanyModel.Update(world);
            if (year == 1)
                Assert.True(weak.Share < share);
        }
        Assert.DoesNotContain(weak, companies.List);
        Assert.Contains(world.Journal, j => j.Kind == "company" && j.Text.Contains(name));
        Assert.Equal(total, companies.List.Where(c => c.Industry == "trade").Sum(c => c.Share), 6);
    }

    [Fact]
    public void SaveKeepsCompaniesAndOldSavesGetThem()
    {
        var world = TestData.WithoutAi(3).World;
        using var stream = new MemoryStream();
        SaveGame.Write(world, stream);
        stream.Position = 0;
        var loaded = SaveGame.Read(TestData.Game, stream);
        Assert.Equal(SaveGame.Hash(world), SaveGame.Hash(loaded));
        loaded.Companies = null;
        GameSetup.Resume(loaded);
        Assert.Equal(world.Companies!["BRA"].List.Select(c => c.Name), loaded.Companies!["BRA"].List.Select(c => c.Name));
    }
}
