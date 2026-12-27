using Politeconomy.Sim.Companies;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Diplomacy;
using Politeconomy.Sim.Economy;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Industry;

/// <summary>
/// Возможный договор: сколько в год (в ценах старта), какая это доля потребности покупателя, цена и нынешняя рыночная (1 — цена на
/// старте), WhyNot — почему нельзя (null — можно).
/// </summary>
public sealed record SupplyOffer(string Seller, string Buyer, string Good, int Size, double Volume, double Share, double Price, double Market, string? WhyNot);

/// <summary>
/// Договоры о поставках: одна страна несколько лет продаёт другой сырьё или детали по твёрдой цене. Покупатель защищён от мировой
/// нехватки и санкций третьих стран, продавец — от падения цен и вкладывает в мощности. Санкции между сторонами и война рвут договор, и
/// покупатель какое-то время остаётся без товара. MODEL.md, «Договоры о поставках».
/// </summary>
public static class SupplyDeals
{
    public static int Good(GameData data, string good)
    {
        var goods = data.Chains.Goods;
        for (var g = 0; g < goods.Count; g++)
            if (goods[g].Industry == good)
                return g;
        return -1;
    }

    /// <summary>Сколько страна делает сверх своей потребности и ещё не обещала другим, в год.</summary>
    public static double Spare(World world, string seller, int g)
    {
        var good = world.Data.Chains.Goods[g].Industry;
        var made = world.Economy![seller].Output[CompanyModel.Index(world.Data, good)];
        var free = made - world.Industry![seller].DemandGoods[g];
        return free <= 0 ? 0 : Math.Max(0, free - world.Industry.Deals.Where(d => d.Seller == seller && d.Good == good).Sum(d => d.Volume));
    }

    /// <summary>Какую часть потребности страна ввозит без договоров.</summary>
    public static double Open(World world, string buyer, int g)
    {
        var c = world.Industry![buyer];
        var good = world.Data.Chains.Goods[g].Industry;
        var covered = c.DemandGoods[g] > 0 ? world.Industry.Deals.Where(d => d.Buyer == buyer && d.Good == good).Sum(d => d.Volume) / c.DemandGoods[g] : 0;
        return Math.Max(0, 1 - c.OwnGoods[g] - covered);
    }

    public static SupplyOffer Offer(World world, string seller, string buyer, string good, int size)
    {
        var b = world.Data.SupplyDealsBalance;
        var g = Good(world.Data, good);
        var open = Open(world, buyer, g);
        var demand = world.Industry![buyer].DemandGoods[g];
        var share = open * b.Sizes[size];
        var volume = share * demand;
        var market = world.Industry[seller].PriceGoods[g];
        var relations = DiplomacyModel.Relations(world, seller, buyer);
        var price = market * (1 + b.PriceRelations * (b.PriceNeutral - relations) / 100);
        return new SupplyOffer(seller, buyer, good, size, volume, share, price, market, WhyNot(world, seller, buyer, good, volume, share, open, Spare(world, seller, g), demand, relations));
    }

    static string? WhyNot(World world, string seller, string buyer, string good, double volume, double share, double open, double spare, double demand, double relations)
    {
        var b = world.Data.SupplyDealsBalance;
        var deals = world.Industry!.Deals;
        if (Blocked(world, seller, buyer) is { } blocked)
            return blocked;
        if (deals.Any(d => d.Seller == seller && d.Buyer == buyer && d.Good == good))
            return "такой договор уже действует";
        if (deals.Count(d => d.Buyer == buyer) >= b.Limit)
            return $"у покупателя уже {Fmt.Plural(b.Limit, "договор", "договора", "договоров")} о закупках, больше не нужно";
        if (open < b.MinShare)
            return "покупателю хватает своего и того, что уже обещано";
        if (spare < b.MinShare * demand)
            return "у продавца нет лишнего";
        if (share < b.MinShare)
            return "договор слишком мал";
        if (volume > spare)
            return $"столько у продавца нет: свободно {Fmt.Number(spare / demand * 100, 0)}% потребности покупателя";
        return relations < b.MinRelations ? $"отношения {Fmt.Signed(relations, 0)}, нужно не меньше {Fmt.Signed(b.MinRelations, 0)}" : null;
    }

    /// <summary>Что не даёт торговать этим двум странам: война или жёсткие санкции; null — ничего.</summary>
    static string? Blocked(World world, string a, string b)
    {
        if (world.War?.Wars.Any(w => w.Side(a) != 0 && w.Side(b) != 0 && w.Side(a) != w.Side(b)) == true)
            return "страны воюют";
        return DiplomacyModel.SanctionLevel(world, a, b) == "full" || DiplomacyModel.SanctionLevel(world, b, a) == "full" ? "торговлю запрещают санкции" : null;
    }

    /// <summary>Подписать договор: by — кто предложил (игрок или ИИ в свой ход), другая сторона соглашается, если ничто не мешает.</summary>
    public static bool Sign(World world, string by, string seller, string buyer, string good, int size)
    {
        if (by != seller && by != buyer || seller == buyer || !DiplomacyModel.Acts(world, by) || world.ById(seller) is null || world.ById(buyer) is null
            || world.Industry is not { } w || Good(world.Data, good) < 0 || size < 0 || size >= world.Data.SupplyDealsBalance.Sizes.Count)
            return false;
        var offer = Offer(world, seller, buyer, good, size);
        if (offer.WhyNot != null)
            return false;
        var b = world.Data.SupplyDealsBalance;
        w.Deals.Add(new SupplyDeal { Seller = seller, Buyer = buyer, Good = good, Volume = offer.Volume, Price = offer.Price, Since = world.Date, Until = world.Date.AddYears(b.Years) });
        Deliver(world);
        var other = by == seller ? buyer : seller;
        DiplomacyModel.SupplyRelations(world, seller, buyer, b.SignRelations);
        DiplomacyModel.Announce(world, by, "supply",
            $"Договор о поставках со страной {Fmt.Quote(world[other].Name)} на {Fmt.Plural(b.Years, "год", "года", "лет")}, {(by == buyer ? "покупаем" : "продаём")}: {Name(world, good)}, "
            + $"{Fmt.Number(offer.Share * 100, 0)}% потребности {(by == buyer ? "нашей страны" : "покупателя")}.",
            // Договоров между странами ИИ сотни: в новостях они заслонили бы остальное, они видны в решениях правительства.
            news: by == world.PlayerCountry ? null : News.NewsModel.None, partner: other,
            headline: $"{world[seller].Name} и {world[buyer].Name} подписали договор о поставках: {Name(world, good)}.");
        return true;
    }

    /// <summary>Разорвать договор раньше срока. Если рвёт продавец, покупатель сразу теряет большую часть этих поставок.</summary>
    public static bool Cancel(World world, string by, string seller, string buyer, string good)
    {
        if (by != seller && by != buyer || !DiplomacyModel.Acts(world, by) || world.Industry is not { } w
            || w.Deals.FirstOrDefault(d => d.Seller == seller && d.Buyer == buyer && d.Good == good) is not { } deal)
            return false;
        Remove(world, deal, lost: by == seller);
        Deliver(world);
        var other = by == seller ? buyer : seller;
        DiplomacyModel.SupplyRelations(world, seller, buyer, -world.Data.SupplyDealsBalance.CancelRelations);
        DiplomacyModel.Announce(world, by, "supply_break", $"Мы разорвали договор о поставках со страной {Fmt.Quote(world[other].Name)}: {Name(world, good)}.", partner: other,
            headline: $"{world[by].Name} разрывает договор о поставках со страной {Fmt.Quote(world[other].Name)}: {Name(world, good)}.");
        return true;
    }

    static void Remove(World world, SupplyDeal deal, bool lost)
    {
        world.Industry!.Deals.Remove(deal);
        var c = world.Industry[deal.Buyer];
        var g = Good(world.Data, deal.Good);
        if (lost && c.DemandGoods[g] > 0)
            c.LinkGoods[g] = Math.Max(0, c.LinkGoods[g] - world.Data.SupplyDealsBalance.BreakLoss * deal.Volume * deal.Delivered / c.DemandGoods[g]);
    }

    /// <summary>Название товара для середины фразы: «нефть и газ».</summary>
    public static string Name(World world, string good)
    {
        var name = world.Data.Chains.Goods[Good(world.Data, good)].Name;
        return char.ToLowerInvariant(name[0]) + name[1..];
    }

    // --- Каждый месяц

    /// <summary>Месяц договоров: закончились, разорваны войной или санкциями, сколько поставлено; продавцы вкладывают в мощности.</summary>
    internal static void Month(World world)
    {
        var w = world.Industry!;
        if (w.Deals.Count == 0 && w.Countries.Values.All(c => c.DealGoods.Length == 0))
            return;
        foreach (var deal in w.Deals.ToList())
        {
            var blocked = Blocked(world, deal.Seller, deal.Buyer);
            if (blocked == null && world.Date < deal.Until)
                continue;
            Remove(world, deal, lost: blocked != null);
            if (world.PlayerCountry is { } me && (me == deal.Seller || me == deal.Buyer))
            {
                var other = Fmt.Quote(world[me == deal.Seller ? deal.Buyer : deal.Seller].Name);
                world.Log(me, blocked != null ? "supply_break" : "supply", blocked != null
                    ? $"Договор о поставках со страной {other} сорван, {blocked}: {Name(world, deal.Good)}."
                    : $"Закончился срок договора о поставках со страной {other}: {Name(world, deal.Good)}. Его можно подписать заново.");
            }
        }
        Deliver(world);
        var b = world.Data.SupplyDealsBalance;
        foreach (var deal in w.Deals)
            world.Economy![deal.Seller].Capital[CompanyModel.Index(world.Data, deal.Good)] += b.SellerInvest * deal.Volume * deal.Delivered / 12;
    }

    /// <summary>
    /// Кто сколько получает по договорам. Если у продавца не хватает товара, всем поровну меньше. Покупателю засчитывается не больше,
    /// чем он ввозит. Разница между твёрдой ценой и рынком — выигрыш одной стороны и потеря другой; часть доходит до бюджета.
    /// </summary>
    internal static void Deliver(World world)
    {
        var w = world.Industry!;
        var data = world.Data;
        var m = data.Chains.Goods.Count;
        foreach (var c in w.Countries.Values.Where(c => c.DealGoods.Length > 0))
            (c.DealGoods, c.DealPrice, c.DealGain) = ([], [], 0);
        var gains = new SortedDictionary<string, double>(StringComparer.Ordinal);
        foreach (var group in w.Deals.GroupBy(d => (d.Seller, d.Good)))
        {
            var g = Good(data, group.Key.Good);
            var spare = Math.Max(0, world.Economy![group.Key.Seller].Output[CompanyModel.Index(data, group.Key.Good)] - w[group.Key.Seller].DemandGoods[g]);
            var delivered = Math.Min(1, spare / Math.Max(1e-9, group.Sum(d => d.Volume)));
            foreach (var d in group)
            {
                d.Delivered = delivered;
                var c = w[d.Buyer];
                if (c.DealGoods.Length != m)
                    (c.DealGoods, c.DealPrice) = (new double[m], new double[m]);
                var volume = d.Volume * delivered;
                var share = volume / Math.Max(1e-9, c.DemandGoods[g]);
                c.DealPrice[g] = share > 0 ? (c.DealPrice[g] * c.DealGoods[g] + d.Price * share) / (c.DealGoods[g] + share) : c.DealPrice[g];
                c.DealGoods[g] += share;
                var gain = volume * (w[d.Seller].PriceGoods[g] - d.Price);
                gains[d.Buyer] = gains.GetValueOrDefault(d.Buyer) + gain;
                gains[d.Seller] = gains.GetValueOrDefault(d.Seller) - gain;
            }
        }
        foreach (var country in world.Countries)
        {
            var c = w[country.Id];
            for (var g = 0; g < c.DealGoods.Length; g++)
                c.DealGoods[g] = Math.Min(c.DealGoods[g], 1 - c.OwnGoods[g]);
            var before = c.DealGain;
            c.DealGain = gains.TryGetValue(country.Id, out var sum) ? sum / Math.Max(1e-9, world.Economy![country.Id].RealGdp) * 100 : 0;
            if (c.DealGain != 0 || before != 0 || c.Effects.ContainsKey(Budget))
                IndustryModel.Recompute(world, country.Id);
        }
    }

    /// <summary>Почём страна на деле покупает товар: по договорам — твёрдая цена, остальное — рыночная.</summary>
    public static double Paid(CountryIndustry c, int g) =>
        c.DealGoods.Length > 0 && c.DealGoods[g] > 0 ? c.PriceGoods[g] + c.DealGoods[g] * (c.DealPrice[g] - c.PriceGoods[g]) : c.PriceGoods[g];

    const string Budget = "revenue.other";

    /// <summary>Выигрыш или потеря от договоров в бюджете: прибавка к прочим доходам, доля от обычных.</summary>
    internal static void AddEffect(World world, string country, CountryIndustry c)
    {
        var usual = CompanyControl.UsualRevenue(world, world.Economy![country], "other") / Math.Max(1, world.Economy[country].NominalGdp) * 100;
        if (c.DealGain != 0 && usual > 0)
            c.Effects[Budget] = Math.Clamp(world.Data.SupplyDealsBalance.BudgetShare * c.DealGain / usual, -0.9, 5);
    }
}
