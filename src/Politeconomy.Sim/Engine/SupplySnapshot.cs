using Politeconomy.Sim.Industry;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Engine;

/// <summary>
/// Договор в снимке: Money — сколько товара по нему идёт, долл. в год; Share — какая это доля потребности покупателя; Price и Market —
/// твёрдая цена и нынешняя рыночная (1 — начало партии); Gain — сколько выигрывает покупатель за год по сравнению с рынком, долл. (меньше нуля — теряет).
/// </summary>
public sealed record SupplyDealSnapshot(string Seller, string Buyer, string Good, double Money, double Share, double Price, double Market, double Gain,
    DateOnly Since, DateOnly Until, double Delivered);

/// <summary>С кем можно подписать договор о товаре: отношения и предложения трёх размеров (в долларах — Money).</summary>
public sealed record SupplyPartnerSnapshot(string Id, double Relations, IReadOnlyList<SupplyOffer> Offers, IReadOnlyList<double> Money);

/// <summary>Товар для страны игрока: сколько потребности ввозят без договоров, сколько закрыто ими, сколько есть лишнего (доля своего выпуска), у кого купить и кому продать.</summary>
public sealed record SupplyGoodSnapshot(string Good, double Open, double Covered, double Spare, IReadOnlyList<SupplyPartnerSnapshot> Sellers, IReadOnlyList<SupplyPartnerSnapshot> Buyers);

/// <summary>Договоры о поставках: все в мире и — если есть страна игрока — её рынок по товарам (порядок goods из chains.json).</summary>
public sealed record SupplySnapshot(IReadOnlyList<SupplyDealSnapshot> Deals, IReadOnlyList<SupplyGoodSnapshot> Goods)
{
    const int Partners = 8;

    public static SupplySnapshot? Capture(World world)
    {
        if (world.Industry is not { } w || world.Economy is not { } found || world.Diplomacy is not { } d)
            return null;
        // Рынок меняется раз в месяц и после решений, а снимок мира делается каждый день.
        var key = (world.PlayerCountry, world.Date.Year * 12 + world.Date.Month, d.Version, w.Deals.Count);
        if (w.Snapshot is { } ready && ready.Key == key)
            return ready.Value;
        Economy.WorldEconomy economy = found;
        double Usd(string country) => economy[country].Price / economy[country].ExchangeRate;
        var goods = world.Data.Chains.Goods;
        var deals = w.Deals.Select(x =>
        {
            var g = SupplyDeals.Good(world.Data, x.Good);
            var (volume, market) = (x.Volume * x.Delivered, w[x.Seller].PriceGoods[g]);
            return new SupplyDealSnapshot(x.Seller, x.Buyer, x.Good, volume * Usd(x.Buyer), volume / Math.Max(1e-9, w[x.Buyer].DemandGoods[g]),
                x.Price, market, volume * (market - x.Price) * Usd(x.Buyer), x.Since, x.Until, x.Delivered);
        }).ToList();
        var list = new List<SupplyGoodSnapshot>();
        if (world.PlayerCountry is { } me && w.Countries.ContainsKey(me))
            for (var g = 0; g < goods.Count; g++)
            {
                var good = goods[g].Industry;
                var spare = SupplyDeals.Spare(world, me, g);
                var open = SupplyDeals.Open(world, me, g);
                SupplyPartnerSnapshot Partner(string other, bool buy)
                {
                    var offers = Enumerable.Range(0, world.Data.SupplyDealsBalance.Sizes.Count)
                        .Select(size => buy ? SupplyDeals.Offer(world, other, me, good, size) : SupplyDeals.Offer(world, me, other, good, size)).ToList();
                    return new SupplyPartnerSnapshot(other, Diplomacy.DiplomacyModel.Relations(world, me, other), offers, offers.Select(o => o.Volume * Usd(o.Buyer)).ToList());
                }
                // Сначала те, кто готов подписать, среди них — покупателю ближе друзья, продавцу — крупные заказчики.
                IReadOnlyList<SupplyPartnerSnapshot> Best(IEnumerable<string> ids, bool buy) => ids.Select(id => Partner(id, buy))
                    .OrderByDescending(p => p.Offers.Count(o => o.WhyNot == null)).ThenByDescending(p => buy ? p.Relations : p.Offers[0].Volume)
                    .ThenBy(p => p.Id, StringComparer.Ordinal).Take(Partners).ToList();
                var min = world.Data.SupplyDealsBalance.MinShare;
                var others = world.Countries.Where(c => c.Id != me).Select(c => c.Id).ToList();
                var made = economy[me].Output[Companies.CompanyModel.Index(world.Data, good)];
                list.Add(new SupplyGoodSnapshot(good, open, Math.Max(0, 1 - w[me].OwnGoods[g] - open), made > 0 ? spare / made : 0,
                    open < min ? [] : Best(others.Where(id => SupplyDeals.Spare(world, id, g) >= min * w[me].DemandGoods[g]), true),
                    spare <= 0 ? [] : Best(others.Where(id => SupplyDeals.Open(world, id, g) >= min && spare >= min * w[id].DemandGoods[g]), false)));
            }
        var value = new SupplySnapshot(deals, list);
        w.Snapshot = (key, value);
        return value;
    }
}
