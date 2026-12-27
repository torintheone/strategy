using Politeconomy.Sim.Companies;
using Politeconomy.Sim.Diplomacy;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Laws;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Save;
using Politeconomy.Sim.Society;

namespace Politeconomy.Sim.Tests;

public class CompanyControlTests
{
    const string Home = "BRA";

    static World Player(string country = Home)
    {
        var world = TestData.WithoutAi(3).World;
        world.PlayerCountry = country;
        return world;
    }

    static Company Find(World world, Func<Company, bool> filter, string country = Home) => world.Companies![country].List.Where(filter)
        .OrderByDescending(x => CompanyDeals.Loudness(world, world[country], x)).First();

    /// <summary>Крупнейшая компания отрасли с нужным хозяином: до решений игрока хозяина можно просто подставить.</summary>
    static Company Owned(World world, string industry, string ownership)
    {
        var x = Find(world, c => c.Industry == industry);
        (x.Ownership, x.Holder) = (ownership, ownership == Company.Foreign ? "DEU" : "");
        return x;
    }

    static CompanyDeal Plan(World world, Company x, string action, string country = Home) =>
        CompanyDeals.Plan(world, world[country], x, action, CompanyModel.TaxRate(world, world[country]));

    static double Effect(World world, string key) => LawModel.Effect(world, Home, key);

    [Fact]
    public void BuyingAForeignCompanyCostsMoneyAndBringsItsProfitToTheBudget()
    {
        var world = Player();
        var x = Owned(world, "machinery", Company.Foreign);
        var (owner, e) = (x.Holder, world.Economy![Home]);
        var plan = Plan(world, x, CompanyControl.Buy);
        var (debt, relations, soe) = (e.Debt, DiplomacyModel.Relations(world, Home, owner), Effect(world, "revenue.soe"));
        Assert.True(plan.Money < 0);
        Assert.True(CompanyDeals.Make(world, Home, x.Id, CompanyControl.Buy));
        Assert.Equal((Company.State, "", Company.Foreign), (x.Ownership, x.Holder, x.Origin));
        Assert.Equal(-plan.Money * e.ExchangeRate, e.Debt - debt, 0);
        Assert.True(Effect(world, "revenue.soe") > soe);
        // В бюджет идёт ровно прибыль компании.
        var profit = CompanyModel.Accounts(world, world[Home], x).Profit;
        Assert.Equal(profit, world.Companies![Home].Dividends, profit * 1e-6);
        Assert.True(DiplomacyModel.Relations(world, Home, owner) < relations);
        Assert.Contains(world.Journal, j => j.Kind == "nationalization" && j.Text.Contains(x.Name));
        Assert.False(CompanyDeals.Make(world, Home, x.Id, CompanyControl.Buy), "уже государственная");
    }

    [Fact]
    public void TakingWithoutPaymentIsFreeButFrightensInvestorsMore()
    {
        var (bought, taken) = (Player(), Player());
        foreach (var (world, action) in new[] { (bought, CompanyControl.Buy), (taken, CompanyControl.Take) })
        {
            var x = Owned(world, "machinery", Company.Foreign);
            world.Diplomacy!.Treaties.RemoveAll(t => t.Involves(Home) && t.Involves(x.Holder));
            world.Diplomacy.Treaties.Add(new Treaty(Home, x.Holder, DiplomacyModel.Investment, world.Date));
            var (debt, plan, owner) = (world.Economy![Home].Debt, Plan(world, x, action), x.Holder);
            Assert.True(CompanyDeals.Make(world, Home, x.Id, action), plan.WhyNot);
            Assert.Equal(action == CompanyControl.Take, plan.Breaks);
            Assert.Equal(action == CompanyControl.Buy, DiplomacyModel.HasTreaty(world, Home, owner, DiplomacyModel.Investment));
            if (action == CompanyControl.Take)
                Assert.Equal(debt, world.Economy[Home].Debt);
        }
        Assert.True(taken.Companies![Home].Mood[ClassIds.Capitalists] < bought.Companies![Home].Mood[ClassIds.Capitalists]);
        Assert.True(taken.Companies[Home].Mood[ClassIds.Unskilled] > 0);
        Assert.True(Effect(taken, "spread") > Effect(bought, "spread") && Effect(taken, "index.rule_of_law") < Effect(bought, "index.rule_of_law"));
        Assert.True(taken.Politics![Home].Groups.First(g => g.Id == "financiers").Memory < bought.Politics![Home].Groups.First(g => g.Id == "financiers").Memory);
    }

    [Fact]
    public void SellingBringsMoneyOnceAndTakesTheProfitAway()
    {
        var world = Player();
        var x = Owned(world, "transport", Company.State);
        var e = world.Economy![Home];
        var debt = e.Debt;
        var plan = Plan(world, x, CompanyControl.SellAbroad);
        Assert.Null(plan.WhyNot);
        Assert.True(CompanyDeals.Make(world, Home, x.Id, CompanyControl.SellAbroad));
        Assert.Equal((Company.Foreign, plan.Buyer), (x.Ownership, x.Holder));
        Assert.True(e.Debt < debt && Effect(world, "revenue.soe") < 0 && world.Companies![Home].Dividends < 0);
        Assert.False(CompanyControl.SetPrice(world, Home, x.Id, 1), "чужой компанией не управляют");
        // Оборонные заводы — только своим.
        var arms = Owned(world, "defense", Company.State);
        Assert.NotNull(Plan(world, arms, CompanyControl.SellAbroad).WhyNot);
        Assert.Null(Plan(world, arms, CompanyControl.SellHome).WhyNot);
    }

    [Fact]
    public void BuyingAndSellingBackNeverPays()
    {
        var world = Player();
        var x = Owned(world, "metallurgy", Company.Public);
        var debt = world.Economy![Home].Debt;
        Assert.True(CompanyDeals.Make(world, Home, x.Id, CompanyControl.Buy));
        // Высокие цены и сокращения не поднимают цену компании.
        var value = Plan(world, x, CompanyControl.SellHome).Money;
        Assert.True(CompanyControl.SetPrice(world, Home, x.Id, 1) && CompanyControl.SetHiring(world, Home, x.Id, -1));
        Assert.Equal(value, Plan(world, x, CompanyControl.SellHome).Money, value * 1e-9);
        Assert.True(CompanyDeals.Make(world, Home, x.Id, CompanyControl.SellHome));
        Assert.True(world.Economy[Home].Debt > debt);
        // Компания снова частная, как была: бюджету она больше ничего не даёт и не стоит.
        Assert.Equal(0, world.Companies![Home].Dividends, 3);
    }

    [Fact]
    public void PricesAndHiringTradeProfitForMood()
    {
        var world = Player();
        var x = Owned(world, "transport", Company.State);
        CompanyAccounts Now() => CompanyModel.Accounts(world, world[Home], x);
        var usual = Now();
        Assert.True(CompanyControl.SetPrice(world, Home, x.Id, -1));
        Assert.True(Now().Profit < usual.Profit && Effect(world, "revenue.soe") < 0);
        Assert.True(world.Companies![Home].Mood[ClassIds.Pensioners] > 0);
        Assert.True(CompanyControl.SetPrice(world, Home, x.Id, 1));
        Assert.True(Now().Profit > usual.Profit && Effect(world, "revenue.soe") > 0);
        Assert.True(world.Companies[Home].Mood[ClassIds.Pensioners] < 0);
        Assert.True(CompanyControl.SetPrice(world, Home, x.Id, 0));
        Assert.Equal(0, Effect(world, "revenue.soe") - world.Laws![Home].Effect("revenue.soe"), 9);
        Assert.True(CompanyControl.SetHiring(world, Home, x.Id, 1));
        Assert.True(Now().Workers > usual.Workers && Now().Profit < usual.Profit);
        Assert.True(world.Companies[Home].Effects["natural_unemployment"] < 0 && world.Companies[Home].Mood[ClassIds.Skilled] > 0);
        Assert.False(CompanyControl.SetHiring(world, Home, x.Id, 2) || CompanyControl.SetPrice(world, Home, x.Id, -2) || CompanyControl.SetInvest(world, Home, x.Id, 9));
    }

    [Fact]
    public void CheapStateMetalHelpsCarMakers()
    {
        var world = Player();
        var steel = Find(world, c => c.Industry == "metallurgy");
        var cars = Find(world, c => c.Branch == "cars");
        if (steel.Ownership != Company.State)
            Assert.True(CompanyDeals.Make(world, Home, steel.Id, CompanyControl.Take));
        var before = CompanyModel.Accounts(world, world[Home], cars).Materials;
        Assert.True(CompanyControl.SetPrice(world, Home, steel.Id, -1));
        Assert.True(CompanyModel.Accounts(world, world[Home], cars).Materials < before);
    }

    [Fact]
    public void InvestmentBuildsCapacityAndTheCompanyGrows()
    {
        var (with, without) = (TestData.WithoutAi(3), TestData.WithoutAi(3));
        var id = 0;
        foreach (var sim in new[] { with, without })
        {
            sim.World.PlayerCountry = Home;
            id = Owned(sim.World, "transport", Company.State).Id;
        }
        Assert.True(CompanyControl.SetInvest(with.World, Home, id, 3));
        Assert.True(Effect(with.World, "revenue.soe") < Effect(without.World, "revenue.soe"), "вложения — из прибыли");
        with.RunUntil(with.World.Date.AddMonths(12));
        without.RunUntil(without.World.Date.AddMonths(12));
        Company Get(Simulation s) => s.World.Companies![Home].List.First(x => x.Id == id);
        Assert.True(Get(with).Share > Get(without).Share * 1.005);
        var i = CompanyModel.Index(TestData.Game, Get(with).Industry);
        Assert.True(with.World.Economy![Home].Capital[i] > without.World.Economy![Home].Capital[i]);
        Assert.All(TestData.Game.Companies.Industries, r => Assert.True(with.World.Companies![Home].List.Where(c => c.Industry == r.Industry).Sum(c => c.Share) < 1));
    }

    [Fact]
    public void GoodDirectorCutsCostsAndStaysAYear()
    {
        var world = Player();
        var country = world[Home];
        var x = Find(world, c => c.Ownership == Company.State);
        var candidates = CompanyControl.Candidates(world, country, x);
        Assert.Equal(TestData.Game.Companies.Directors.Count, candidates.Count);
        Assert.Equal(candidates, CompanyControl.Candidates(world, country, x));
        Assert.False(CompanyControl.Appoint(world, Home, x.Id, "Никто"));
        Assert.True(CompanyControl.Appoint(world, Home, x.Id, candidates[0].Name));
        Assert.False(CompanyControl.Appoint(world, Home, x.Id, candidates[1].Name), "сменить можно через год");
        x.Director = x.Director! with { Competence = 95, Corruption = 0 };
        var before = CompanyModel.Accounts(world, country, x).Profit;
        for (var month = 2; month <= 12; month++)
        {
            world.Date = new DateOnly(2026, month, 1);
            CompanyModel.Update(world);
        }
        Assert.True(x.Skill > 0.02 && CompanyModel.Accounts(world, country, x).Profit > before);
        world.Date = new DateOnly(2027, 2, 1);
        Assert.Null(CompanyControl.DirectorFrom(world, x));
    }

    [Fact]
    public void CorruptDirectorIsCaughtSoonerOrLater()
    {
        var world = Player();
        var x = Find(world, c => c.Ownership == Company.State);
        Assert.True(CompanyControl.Appoint(world, Home, x.Id, CompanyControl.Candidates(world, world[Home], x)[0].Name));
        x.Director = x.Director! with { Corruption = 100 };
        for (var year = 2027; year < 2050 && x.Director != null; year++)
        {
            world.Date = new DateOnly(year, 1, 1);
            CompanyModel.Update(world);
        }
        Assert.Null(x.Director);
        Assert.True(world.Companies![Home].Reaction[ClassIds.Clerks] < 0);
        Assert.Contains(world.Journal, j => j.Text.Contains("взятках"));
    }

    [Fact]
    public void HighPricesLoseTheMarketToRivals()
    {
        double Share(int price)
        {
            var world = Player();
            var x = Owned(world, "transport", Company.State);
            if (price != 0)
                Assert.True(CompanyControl.SetPrice(world, Home, x.Id, price));
            for (var month = 2; month <= 13; month++)
            {
                world.Date = new DateOnly(2026, 1, 1).AddMonths(month - 1);
                CompanyModel.Update(world);
            }
            return x.Share;
        }
        Assert.True(Share(1) < Share(0) && Share(0) < Share(-1));
    }

    [Fact]
    public void DealsAreLimitedAndOnlyForThePlayer()
    {
        var world = Player();
        var foreign = world.Companies!["ARG"].List.First(c => c.Ownership != Company.State);
        Assert.False(CompanyDeals.Make(world, "ARG", foreign.Id, CompanyControl.Take));
        var limit = TestData.Game.CompaniesBalance.DealsPerYear;
        var list = world.Companies[Home].List.Where(c => c.Ownership != Company.State).Take(limit + 1).ToList();
        foreach (var x in list.Take(limit))
            Assert.True(CompanyDeals.Make(world, Home, x.Id, CompanyControl.Take));
        Assert.False(CompanyDeals.Make(world, Home, list[limit].Id, CompanyControl.Take));
        world.Date = new DateOnly(2027, 1, 2);
        Assert.True(CompanyDeals.Make(world, Home, list[limit].Id, CompanyControl.Take));
    }

    [Fact]
    public void PartiesTakeSides()
    {
        var world = Player();
        var x = Find(world, c => c.Ownership == Company.Public);
        var parties = world.Politics![Home].Parties;
        var plan = Plan(world, x, CompanyControl.Take);
        Assert.All(plan.For, id => Assert.True(parties.First(p => p.Id == id).Position[0] < 0));
        Assert.All(plan.Against, id => Assert.True(parties.First(p => p.Id == id).Position[0] > 0));
        Assert.NotEmpty(plan.For.Concat(plan.Against));
    }

    [Fact]
    public void SnapshotShowsControlsOnlyToThePlayer()
    {
        var world = TestData.WithoutAi(3).World;
        // Снимок до выбора страны не должен мешать: рычаги появляются сразу после выбора.
        Assert.All(CompanySnapshot.Capture(world, world[Home], world.Companies![Home]), c => Assert.Null(c.Control));
        world.PlayerCountry = Home;
        var list = CompanySnapshot.Capture(world, world[Home], world.Companies[Home]);
        Assert.All(list, c => Assert.Equal(2, c.Control!.Deals.Count));
        Assert.All(list, c => Assert.Equal(c.Ownership == Company.State ? 3 : 0, c.Control!.Candidates.Count));
        Assert.All(CompanySnapshot.Capture(world, world["ARG"], world.Companies["ARG"]), c => Assert.Null(c.Control));
    }

    [Fact]
    public void SaveKeepsDecisionsAndTheSameFuture()
    {
        var sim = TestData.WithoutAi(3);
        var world = sim.World;
        world.PlayerCountry = Home;
        var x = Find(world, c => c.Ownership == Company.Foreign);
        Assert.True(CompanyDeals.Make(world, Home, x.Id, CompanyControl.Take));
        Assert.True(CompanyControl.SetInvest(world, Home, x.Id, 2) && CompanyControl.SetPrice(world, Home, x.Id, -1));
        Assert.True(CompanyControl.Appoint(world, Home, x.Id, CompanyControl.Candidates(world, world[Home], x)[1].Name));
        using var stream = new MemoryStream();
        SaveGame.Write(world, stream);
        stream.Position = 0;
        var loaded = SaveGame.Read(TestData.Game, stream);
        Assert.Equal(SaveGame.Hash(world), SaveGame.Hash(loaded));
        GameSetup.Resume(loaded);
        var copy = new Simulation(loaded, TestData.QuietSystems());
        sim.RunUntil(world.Date.AddMonths(3));
        copy.RunUntil(loaded.Date.AddMonths(3));
        Assert.Equal(SaveGame.Hash(world), SaveGame.Hash(loaded));
    }
}
