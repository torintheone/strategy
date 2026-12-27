namespace Politeconomy.Sim.Data;

public static partial class DataValidator
{
    /// <summary>Разделы supply_deals и ai_economy в balance.json.</summary>
    static void ValidateSupply(GameData data, Action<string, string> add)
    {
        const string file = "balance.json";
        var s = data.SupplyDealsBalance;
        if (s.Years < 1 || s.Limit < 1 || s.Sizes.Count != 3 || s.Sizes.Any(x => x is <= 0 or > 1) || !s.Sizes.Order().SequenceEqual(s.Sizes))
            add(file, "supply_deals: years и limit ≥ 1, sizes — три доли по возрастанию");
        if (s.MinShare is <= 0 or >= 1 || s.BudgetShare is < 0 or > 1 || s.BreakLoss is < 0 or > 1 || s.PriceRelations is < 0 or > 0.5 || s.SellerInvest is < 0 or > 0.1)
            add(file, "supply_deals: min_share, budget_share и break_loss — доли, price_relations не больше 0,5, seller_invest не больше 0,1");
        if (s.SignRelations < 0 || s.CancelRelations < s.SignRelations)
            add(file, "supply_deals: разрыв должен портить отношения не меньше, чем подписание их улучшает");
        var a = data.AiEconomyBalance;
        if (a.SupplyMonths < 1 || a.CompanyMonths < 1 || a.SiteMonths < 1 || a.SupplyMax > s.Limit || a.SiteMax < 0 || a.Managed < 0)
            add(file, "ai_economy: сроки *_months ≥ 1, supply_max не больше supply_deals.limit");
        if (a.DealChance is < 0 or > 1 || a.CrisisSale is < 0 or > 1 || a.Lean is < 0 or > 1 || a.TakeLean < a.Lean
            || a.SiteCost <= 0 || a.SiteCost > data.InfrastructureBalance.SiteMaxCost || a.BuyMax <= 0 || a.BuyMax > data.CompaniesBalance.BuyLimit)
            add(file, "ai_economy: вероятности — доли, take_lean ≥ lean, site_cost и buy_max — не больше пределов игрока");
    }
}
