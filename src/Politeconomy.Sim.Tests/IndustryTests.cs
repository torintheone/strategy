using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Industry;
using Politeconomy.Sim.Save;

namespace Politeconomy.Sim.Tests;

public class IndustryTests
{
    static int Industry(string id) => TestData.Game.Industries.Industries.ToList().FindIndex(i => i.Id == id);
    static int Good(string id) => TestData.Game.Chains.Goods.ToList().FindIndex(g => g.Industry == id);

    [Fact]
    public void WorldMakesWhatItBuysAndNothingIsMissingAtStart()
    {
        var world = TestData.WithoutAi(3).World;
        var w = world.Industry!;
        for (var g = 0; g < w.Final.Length; g++)
        {
            var made = world.Countries.Sum(c => world.Economy![c.Id].Output[Industry(TestData.Game.Chains.Goods[g].Industry)]);
            var needed = world.Countries.Sum(c => w[c.Id].DemandGoods[g]);
            Assert.Equal(1, made / needed, 6);
        }
        Assert.All(w.Countries.Values, c => Assert.All(c.Cut, x => Assert.Equal(0, x)));
        // Саудовская Аравия продаёт нефть, Япония её ввозит.
        Assert.Equal(1, w["SAU"].OwnGoods[Good("oil_gas")]);
        Assert.True(w["JPN"].OwnGoods[Good("oil_gas")] < 0.2);
    }

    [Fact]
    public void CalmWorldHasAlmostNoShortages()
    {
        var sim = TestData.WithoutAi(3);
        sim.RunUntil(sim.World.Date.AddYears(3));
        var cuts = sim.World.Industry!.Countries.Values.Select(c => c.Cut.Max()).Order().ToList();
        Assert.True(cuts[cuts.Count / 2] < 0.002, $"медиана {cuts[cuts.Count / 2]:P2}");
        Assert.True(cuts[cuts.Count * 9 / 10] < 0.03, $"девятая десятая {cuts[cuts.Count * 9 / 10]:P2}");
    }

    [Fact]
    public void FactoriesStopWithoutImportedOreAndMetal()
    {
        var world = TestData.WithoutAi(3).World;
        const string id = "RUS";
        // Россия сама добывает руду, но пятую часть металла и машин ввозит; Венгрия ввозит почти всю руду.
        var (rus, hun) = (world.Industry![id], world.Industry["HUN"]);
        Assert.True(rus.OwnGoods[Good("metallurgy")] < 0.95);
        Assert.True(hun.OwnGoods[Good("coal_ores")] < 0.2);
        foreach (var c in new[] { id, "HUN" })
            world.Diplomacy!.Countries[c].TradeFactor = 0.3;
        IndustryModel.Update(world);
        Assert.True(rus.Cut[Industry("machinery")] > 0.02, $"{rus.Cut[Industry("machinery")]:P1}");
        Assert.True(rus.Cut[Industry("machinery")] > rus.Cut[Industry("finance")] * 3, "банкам металл не нужен");
        Assert.True(hun.Cut[Industry("metallurgy")] > 0.2, $"{hun.Cut[Industry("metallurgy")]:P1}");
        Assert.True(hun.Cut[Industry("metallurgy")] > rus.Cut[Industry("metallurgy")]);
        Assert.True(hun.PriceGoods[Good("coal_ores")] > 1.3);
    }

    [Fact]
    public void LostOutputIsReplacedByImportOverTime()
    {
        var world = TestData.WithoutAi(3).World;
        var c = world.Industry!["DEU"];
        var i = Industry("metallurgy");
        world.Economy!["DEU"].Output[i] *= 0.4;
        IndustryModel.Update(world);
        var first = c.MissingGoods[Good("metallurgy")];
        Assert.True(first > 0.1, $"{first:P1}");
        for (var month = 0; month < 24; month++)
            IndustryModel.Update(world);
        Assert.True(c.MissingGoods[Good("metallurgy")] < first / 4);
    }

    [Fact]
    public void SupportCostsMoneyAndGrowsTheIndustry()
    {
        var with = TestData.WithoutAi(3);
        var without = TestData.WithoutAi(3);
        const string id = "BRA";
        with.World.PlayerCountry = without.World.PlayerCountry = id;
        Assert.True(IndustryModel.SetSupport(with.World, id, "machinery", 3));
        Assert.False(IndustryModel.SetSupport(with.World, id, "machinery", 3), "уже стоит");
        Assert.False(IndustryModel.SetSupport(with.World, id, "education", 1), "бюджетная отрасль");
        Assert.True(IndustryModel.SetSupport(with.World, id, "electronics", 1));
        Assert.True(IndustryModel.SetSupport(with.World, id, "agriculture", 1));
        Assert.False(IndustryModel.SetSupport(with.World, id, "food", 1), "мест только три");
        Assert.True(IndustryModel.SetSupport(with.World, id, "agriculture", 0));
        Assert.True(with.World.Industry![id].Effects["spending.industry"] > 0);
        Assert.False(with.World.Industry![id].Effects.ContainsKey("spending.agriculture"));
        with.RunUntil(with.World.Date.AddYears(4));
        without.RunUntil(without.World.Date.AddYears(4));
        var i = Industry("machinery");
        var (a, b) = (with.World.Economy![id], without.World.Economy![id]);
        Assert.InRange(a.Potential[i] / b.Potential[i], 1.03, 1.25);
        var k = TestData.Game.Budget.Spending.ToList().FindIndex(s => s.Id == "industry");
        Assert.True(a.Spending[k] / a.NominalGdp > b.Spending[k] / b.NominalGdp + 0.001);
    }

    [Fact]
    public void SaveKeepsSupportAndOldSavesGetChains()
    {
        var world = TestData.WithoutAi(3).World;
        world.PlayerCountry = "BRA";
        IndustryModel.SetSupport(world, "BRA", "machinery", 2);
        using var stream = new MemoryStream();
        SaveGame.Write(world, stream);
        stream.Position = 0;
        var loaded = SaveGame.Read(TestData.Game, stream);
        Assert.Equal(SaveGame.Hash(world), SaveGame.Hash(loaded));
        Assert.Equal(2, loaded.Industry!["BRA"].Support["machinery"]);
        loaded.Industry = null;
        GameSetup.Resume(loaded);
        Assert.All(loaded.Industry!.Countries.Values, c => Assert.All(c.Cut, x => Assert.Equal(0, x)));
    }
}
