using Politeconomy.Sim.Data;
using Politeconomy.Sim.Diplomacy;
using Politeconomy.Sim.Government;
using Politeconomy.Sim.Laws;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Companies;

/// <summary>
/// Что будет, если заключить сделку: Money — деньги бюджета, долл. (меньше нуля — заплатит), Buyer — страна покупателя (продажа за
/// границу), WhyNot — почему нельзя (null — можно). Classes — настроение классов, Groups — одобрение групп интересов, Relations —
/// отношения со странами, For и Against — партии (id), Breaks — разорвёт ли договор о защите инвестиций.
/// </summary>
public sealed record CompanyDeal(string Action, double Money, string? Buyer, string? WhyNot, IReadOnlyList<double> Classes,
    IReadOnlyDictionary<string, double> Groups, IReadOnlyDictionary<string, double> Relations,
    IReadOnlyList<string> For, IReadOnlyList<string> Against, double Fear, bool Breaks);

/// <summary>
/// Национализация (выкуп или изъятие) и продажа компаний. Последствия считаются заранее (<see cref="Plan"/>), и игрок видит их до
/// сделки. MODEL.md, «Государственные компании».
/// </summary>
public static class CompanyDeals
{
    /// <summary>Насколько громкая сделка с этой компанией: корень из её доли в ВВП к обычной, не больше reaction_max.</summary>
    public static double Loudness(World world, Country country, Company x)
    {
        var b = world.Data.CompaniesBalance;
        var e = world.Economy![country.Id];
        var share = x.Share * e.Output[CompanyModel.Index(world.Data, x.Industry)] / Math.Max(1e-9, e.RealGdp);
        return Math.Min(b.ReactionMax, Math.Sqrt(share / b.ReactionShare));
    }

    /// <summary>Цена компании, долл.: несколько годовых прибылей, но не меньше доли продаж. Решения игрока о ценах и найме её не меняют.</summary>
    public static double Value(World world, Country country, Company x, double taxRate)
    {
        var b = world.Data.CompaniesBalance;
        var a = CompanyModel.Accounts(world, country, x, taxRate, usual: true);
        return Math.Max(b.ValueProfit * a.Profit, b.ValueSales * a.Sales);
    }

    static double Money(World world, Company x, double value, string action)
    {
        var b = world.Data.CompaniesBalance;
        var fresh = x is { Taken: true, Nationalized: { } since } && since.AddYears(b.TakenYears) > world.Date;
        return action switch
        {
            CompanyControl.Buy => -value * b.BuyPremium,
            CompanyControl.SellHome => value * b.SellHome * (fresh ? b.TakenDiscount : 1),
            CompanyControl.SellAbroad => value * b.SellAbroad * (fresh ? b.TakenDiscount : 1),
            _ => 0,
        };
    }

    public static CompanyDeal Plan(World world, Country country, Company x, string action, double taxRate)
    {
        var data = world.Data;
        var b = data.CompaniesBalance;
        var record = b.Deals[action];
        var nationalize = action is CompanyControl.Buy or CompanyControl.Take;
        var law = world.Laws?.Countries.GetValueOrDefault(country.Id)?.Current.GetValueOrDefault(CompanyControl.OwnershipLaw);
        var loud = Loudness(world, country, x) * (nationalize && law != null ? b.LawPush.GetValueOrDefault(law, 1) : 1);
        var money = Money(world, x, Value(world, country, x, taxRate), action);
        var partner = action == CompanyControl.SellAbroad ? Buyer(world, country, x) : nationalize && x.Ownership == Company.Foreign ? x.Holder : null;

        var groups = new SortedDictionary<string, double>(StringComparer.Ordinal);
        foreach (var (id, value) in record.Groups)
            groups[id] = value * loud;
        foreach (var g in data.InterestGroups.Groups.Where(g => g.Industries?.Contains(x.Industry) == true))
            groups[g.Id] = groups.GetValueOrDefault(g.Id) + record.OwnGroup * loud;

        var relations = new SortedDictionary<string, double>(StringComparer.Ordinal);
        if (record.Investors != 0)
            foreach (var other in world.Companies![country.Id].List.Where(o => o.Ownership == Company.Foreign).Select(o => o.Holder).Distinct())
                relations[other] = record.Investors * loud;
        if (partner != null)
            relations[partner] = record.Owner * loud;

        var parties = world.Politics?.Countries.GetValueOrDefault(country.Id)?.Parties ?? [];
        return new CompanyDeal(action, money, action == CompanyControl.SellAbroad ? partner : null, WhyNot(world, country, x, action, money, partner),
            data.Classes.Classes.Select(c => record.Classes.GetValueOrDefault(c.Id) * loud).ToArray(), groups, relations,
            parties.Where(p => Support(record, p) > 0.15).Select(p => p.Id).ToList(), parties.Where(p => Support(record, p) < -0.15).Select(p => p.Id).ToList(),
            record.Fear * loud, action == CompanyControl.Take && partner != null && DiplomacyModel.HasTreaty(world, country.Id, partner, DiplomacyModel.Investment));
    }

    /// <summary>Нравится ли сделка партии, −1…1: национализация — левым, продажа — сторонникам рынка.</summary>
    static double Support(CompanyDealRecord record, Politics.Party p) => -record.Left * p.Position[0] / 100;

    /// <summary>Кто за границей готов купить: один и тот же весь год.</summary>
    static string? Buyer(World world, Country country, Company x) =>
        CompanyFactory.Investor(world, country.Id, CompanyModel.Rng(world, country.Id, "buyer:" + x.Id, world.Date.Year));

    static string? WhyNot(World world, Country country, Company x, string action, double money, string? partner)
    {
        var b = world.Data.CompaniesBalance;
        var c = world.Companies![country.Id];
        if (c.DealYear == world.Date.Year && c.Deals >= b.DealsPerYear)
            return $"в этом году уже было {Fmt.Plural(c.Deals, "сделка", "сделки", "сделок")}, больше ведомство не успеет";
        if (action == CompanyControl.Buy && -money > b.BuyLimit * world.Economy![country.Id].GdpUsd)
            return $"слишком дорого: за раз казна не потянет больше {Fmt.Number(b.BuyLimit * 100, 0)}% ВВП";
        if (action != CompanyControl.SellAbroad)
            return null;
        if (b.HomeOnly.Contains(x.Industry))
            return "оборонные предприятия иностранцам не продают";
        if (world.Laws?.Countries.GetValueOrDefault(country.Id)?.Current.GetValueOrDefault("foreign_investment") == "closed")
            return "закон запрещает иностранцам покупать предприятия";
        return partner == null ? "за границей нет покупателя" : null;
    }

    /// <summary>Игрок (или ИИ в свой ход) заключает сделку. Действует сразу; деньги идут через госдолг.</summary>
    public static bool Make(World world, string countryId, int id, string action)
    {
        if (!DiplomacyModel.Acts(world, countryId) || !CompanyControl.Actions.Contains(action)
            || world.Companies?.Countries.GetValueOrDefault(countryId) is not { } c || c.List.FirstOrDefault(o => o.Id == id) is not { } x)
            return false;
        var nationalize = action is CompanyControl.Buy or CompanyControl.Take;
        if (nationalize == (x.Ownership == Company.State))
            return false;
        var country = world[countryId];
        var plan = Plan(world, country, x, action, CompanyModel.TaxRate(world, country));
        if (plan.WhyNot != null)
            return false;

        var owner = x.Ownership == Company.Foreign ? x.Holder : null;
        x.Origin ??= x.Ownership;
        (x.Director, x.DirectorChanged, x.Price, x.Hiring, x.Invest, x.LossYears) = (null, null, 0, 0, 0, 0);
        if (nationalize)
            (x.Ownership, x.Holder, x.Nationalized, x.Taken) = (Company.State, "", world.Date, action == CompanyControl.Take);
        else
        {
            (x.Nationalized, x.Taken) = (null, false);
            var r = CompanyModel.Rng(world, countryId, "sale:" + id);
            (x.Ownership, x.Holder) = action == CompanyControl.SellAbroad ? (Company.Foreign, plan.Buyer!)
                : r.Chance(world.Data.CompaniesBalance.Family) ? (Company.Family, CharacterFactory.RandomName(world.Data, countryId, r.Chance(0.15), r))
                : (Company.Public, "");
        }
        var e = world.Economy![countryId];
        e.Debt = Math.Max(0, e.Debt - plan.Money * e.ExchangeRate);
        (c.Deals, c.DealYear) = (c.DealYear == world.Date.Year ? c.Deals + 1 : 1, world.Date.Year);
        c.Fear += plan.Fear;
        CompanyControl.React(c, plan.Classes);
        MoveGroups(world, countryId, plan.Groups, 1);
        if (world.Politics?.Countries.GetValueOrDefault(countryId) is { } p)
        {
            // Избиратели правящих партий сверяют сделку с тем, что партия обещала.
            foreach (var party in p.Parties.Where(q => q.Ruling))
                party.Momentum += world.Data.CompaniesBalance.PartyMomentum * Loudness(world, country, x) * Support(world.Data.CompaniesBalance.Deals[action], party);
            p.Version++;
        }
        DiplomacyModel.Announce(world, countryId, "nationalization", Text(world, x, action, owner, plan), world.PlayerCountry == countryId ? null : "nationalization_abroad");
        if (owner != null && owner == world.PlayerCountry)
            world.Log(owner, "diplomacy", $"Страна {Fmt.Quote(country.Name)} {(action == CompanyControl.Take ? "забрала без выплаты" : "выкупила")} компанию {Fmt.Quote(x.Name)}, которой владели наши инвесторы.", News.NewsModel.None);
        DiplomacyModel.CompanyDeal(world, countryId, plan.Relations.Select(r => (r.Key, r.Value)), plan.Breaks ? owner : null);
        CompanyControl.Changed(world, country);
        return true;
    }

    internal static void MoveGroups(World world, string country, IReadOnlyDictionary<string, double>? shifts, double scale)
    {
        if (shifts == null || world.Politics?.Countries.GetValueOrDefault(country) is not { } p)
            return;
        foreach (var g in p.Groups)
            g.Memory += shifts.GetValueOrDefault(g.Id) * scale;
    }

    static string Text(World world, Company x, string action, string? owner, CompanyDeal plan)
    {
        var name = $"{Fmt.Quote(x.Name)} ({world.Data.Companies.Branch(x.Industry, x.Branch).Name})";
        var money = Fmt.MoneyBig(Math.Abs(plan.Money));
        var from = owner == null ? "" : $" Прежний владелец — из страны {Fmt.Quote(world[owner].Name)}.";
        return action switch
        {
            CompanyControl.Buy => $"Государство выкупило компанию {name} за {money}.{from}",
            CompanyControl.Take => $"Государство забрало компанию {name} без выплаты.{from}",
            CompanyControl.SellHome => $"Государство продало компанию {name} за {money}. Новый владелец — {(x.Holder.Length > 0 ? x.Holder : "акционеры")}.",
            _ => $"Государство продало компанию {name} за {money}. Покупатель — из страны {Fmt.Quote(world[x.Holder].Name)}.",
        };
    }
}
