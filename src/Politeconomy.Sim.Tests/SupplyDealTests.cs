using Politeconomy.Sim.Companies;
using Politeconomy.Sim.Diplomacy;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Industry;
using Politeconomy.Sim.Laws;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Save;

namespace Politeconomy.Sim.Tests;

public class SupplyDealTests
{
    const string Me = "AUT", Oil = "oil_gas";

    static World Player(string country = Me)
    {
        var world = TestData.WithoutAi(3).World;
        world.PlayerCountry = country;
        return world;
    }

    static int Good(string id) => SupplyDeals.Good(TestData.Game, id);

    /// <summary>Подписать договор о ввозе нефти с первым, кто согласен.</summary>
    static SupplyDeal Buy(World world, int size = 2)
    {
        var seller = world.Countries.First(c => c.Id != Me && SupplyDeals.Offer(world, c.Id, Me, Oil, size).WhyNot == null).Id;
        Assert.True(SupplyDeals.Sign(world, Me, seller, Me, Oil, size));
        return world.Industry!.Deals[^1];
    }

    [Fact]
    public void ADealCoversImportsAtAFixedPrice()
    {
        var world = Player();
        var c = world.Industry![Me];
        var g = Good(Oil);
        var open = SupplyDeals.Open(world, Me, g);
        Assert.True(open > 0.5);
        var deal = Buy(world);
        Assert.Equal(open, c.DealGoods[g], 6);
        Assert.Equal(0, SupplyDeals.Open(world, Me, g), 6);
        Assert.False(SupplyDeals.Sign(world, Me, deal.Seller, Me, Oil, 0), "договор уже есть");
        Assert.Contains(world.Journal, j => j.Kind == "supply");
        Assert.Equal(world.Date.AddYears(TestData.Game.SupplyDealsBalance.Years), deal.Until);

        // Нефть подорожала вдвое: по договору цена прежняя, выигрыш покупателя — потеря продавца, часть видна в бюджете.
        world.Economy!.OilPrice = 2;
        IndustryModel.Update(world);
        IndustryModel.Update(world);
        Assert.True(SupplyDeals.Paid(c, g) < c.PriceGoods[g] * 0.7);
        Assert.True(c.DealGain > 0 && world.Industry[deal.Seller].DealGain < 0);
        Assert.True(LawModel.Effect(world, Me, "revenue.other") > 0 && LawModel.Effect(world, deal.Seller, "revenue.other") < 0);
    }

    [Fact]
    public void PromisedGoodsArriveDuringSanctionsAndShortage()
    {
        var (with, without) = (Player(), Player());
        Buy(with);
        foreach (var world in new[] { with, without })
        {
            world.Diplomacy!.Countries[Me].TradeFactor = 0.3;
            IndustryModel.Update(world);
        }
        var g = Good(Oil);
        Assert.True(without.Industry![Me].MissingGoods[g] > 0.2);
        Assert.True(with.Industry![Me].MissingGoods[g] < 0.02, $"{with.Industry[Me].MissingGoods[g]:P1}");
    }

    [Fact]
    public void BreakingADealLeavesTheBuyerShortForAWhile()
    {
        var world = Player("SAU");
        var buyer = world.Countries.First(c => SupplyDeals.Offer(world, "SAU", c.Id, Oil, 2) is { WhyNot: null, Share: > 0.5 }).Id;
        Assert.True(SupplyDeals.Sign(world, "SAU", "SAU", buyer, Oil, 2));
        IndustryModel.Update(world);
        var (c, g) = (world.Industry![buyer], Good(Oil));
        Assert.True(c.MissingGoods[g] < 0.02);
        var relations = DiplomacyModel.Relations(world, "SAU", buyer);
        Assert.False(SupplyDeals.Cancel(world, "RUS", "SAU", buyer, Oil), "чужой договор");
        Assert.True(SupplyDeals.Cancel(world, "SAU", "SAU", buyer, Oil));
        Assert.True(DiplomacyModel.Relations(world, "SAU", buyer) < relations);
        IndustryModel.Update(world);
        var first = c.MissingGoods[g];
        Assert.True(first > 0.2, $"{first:P1}");
        for (var month = 0; month < 24; month++)
            IndustryModel.Update(world);
        Assert.True(c.MissingGoods[g] < first / 4, "замену находят");
    }

    [Fact]
    public void SanctionsTearTheDealAndTheTermEndsIt()
    {
        var world = Player();
        var deal = Buy(world);
        Assert.True(DiplomacyModel.Impose(world, Me, deal.Seller, "full"));
        IndustryModel.Update(world);
        Assert.Empty(world.Industry!.Deals);
        Assert.Contains(world.Journal, j => j.Kind == "supply_break");
        Assert.NotNull(SupplyDeals.Offer(world, deal.Seller, Me, Oil, 0).WhyNot);

        world = Player();
        deal = Buy(world);
        deal.Until = world.Date;
        IndustryModel.Update(world);
        Assert.Empty(world.Industry!.Deals);
        Assert.True(world.Industry[Me].MissingGoods[Good(Oil)] < 0.02, "конец срока — не разрыв: товар покупают на рынке");
    }

    [Fact]
    public void ASellerCannotPromiseMoreThanItHas()
    {
        var world = Player();
        var deal = Buy(world);
        world.Economy![deal.Seller].Output[CompanyModel.Index(TestData.Game, Oil)] *= 0.01;
        IndustryModel.Update(world);
        Assert.True(deal.Delivered < 0.01);
        Assert.True(world.Industry![Me].DealGoods[Good(Oil)] < 0.01);
        Assert.NotNull(SupplyDeals.Offer(world, deal.Seller, "FRA", Oil, 0).WhyNot);
        // Свой товар чужим договором не закрыть, а без хода игрока или ИИ никто ничего не подписывает.
        Assert.False(SupplyDeals.Sign(world, "FRA", "NOR", "FRA", Oil, 0));
    }

    [Fact]
    public void SaveKeepsDeals()
    {
        var world = Player();
        Buy(world, 1);
        using var stream = new MemoryStream();
        SaveGame.Write(world, stream);
        stream.Position = 0;
        var loaded = SaveGame.Read(TestData.Game, stream);
        Assert.Equal(SaveGame.Hash(world), SaveGame.Hash(loaded));
        Assert.Equal(world.Industry!.Deals[0].Volume, loaded.Industry!.Deals[0].Volume);
        var (a, b) = (GameSetup.Resume(world), GameSetup.Resume(loaded));
        Parallel.Invoke(() => a.RunUntil(a.World.Date.AddMonths(2)), () => b.RunUntil(b.World.Date.AddMonths(2)));
        Assert.Equal(SaveGame.Hash(a.World), SaveGame.Hash(b.World));
    }

    [Fact]
    public void SnapshotShowsThePlayersMarket()
    {
        var world = Player();
        var deal = Buy(world, 0);
        var supply = SupplySnapshot.Capture(world)!;
        var oil = supply.Goods.First(x => x.Good == Oil);
        Assert.True(oil.Covered > 0.1 && oil.Sellers.Count > 0 && oil.Buyers.Count == 0);
        Assert.Contains(supply.Deals, d => d.Seller == deal.Seller && d.Buyer == Me && d.Money > 1e9);
        Assert.Contains(supply.Goods, x => x.Buyers.Any(p => p.Offers.Any(o => o.WhyNot == null)));
        Assert.Same(supply, SupplySnapshot.Capture(world));
    }
}
