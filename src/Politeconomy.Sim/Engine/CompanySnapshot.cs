using Politeconomy.Sim.Companies;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Engine;

/// <summary>
/// Компания в снимке. Share — доля в выпуске отрасли; Accounts — счета в долларах за год по ценам этого месяца; LastSales и
/// LastProfit — за прошлый год (null — его ещё не было); Efficiency — качество управления вместе с директором (0 — обычное). Control — рычаги и сделки, только у страны игрока.
/// </summary>
public sealed record CompanySnapshot(
    int Id, string Name, string Industry, string Branch, string Ownership, string Holder, double Share,
    CompanyAccounts Accounts, double? LastSales, double? LastProfit, double Efficiency, int LossYears,
    CompanyControlSnapshot? Control = null)
{
    /// <summary>Компании страны, самые крупные по продажам — первыми.</summary>
    public static IReadOnlyList<CompanySnapshot> Capture(World world, Country country, CountryCompanies c)
    {
        // Снимок мог быть сделан до того, как игрок выбрал страну: тогда в нём нет рычагов.
        if (c.Snapshot is { } ready && (ready.Count == 0 || ready[0].Control != null == (world.PlayerCountry == country.Id)))
            return ready;
        var tax = CompanyModel.TaxRate(world, country);
        return c.Snapshot = c.List.Select(x => new CompanySnapshot(x.Id, x.Name, x.Industry, x.Branch, x.Ownership, x.Holder, x.Share,
                CompanyModel.Accounts(world, country, x, tax), x.LastSales, x.LastProfit, x.Efficiency + x.Skill, x.LossYears,
                world.PlayerCountry == country.Id ? CompanyControlSnapshot.Capture(world, country, x, tax) : null))
            .OrderByDescending(x => x.Accounts.Sales).ThenBy(x => x.Id).ToList();
    }
}

/// <summary>
/// Что игрок может сделать с компанией. Value — цена компании, долл.; Net — сколько государственная компания даёт бюджету в год
/// после вложений (меньше нуля — стоит); InvestCosts — цена ступеней вложений, долл. в год; DirectorFrom — с какого дня можно
/// сменить директора; Deals — возможные сделки с последствиями.
/// </summary>
public sealed record CompanyControlSnapshot(double Value, double Net, int Price, int Hiring, int Invest, IReadOnlyList<double> InvestCosts,
    Director? Director, DateOnly? DirectorFrom, IReadOnlyList<Director> Candidates, IReadOnlyList<CompanyDeal> Deals)
{
    public static CompanyControlSnapshot Capture(World world, Country country, Company x, double tax)
    {
        var a = CompanyModel.Accounts(world, country, x, tax);
        var state = x.Ownership == Company.State;
        return new CompanyControlSnapshot(CompanyDeals.Value(world, country, x, tax), a.Profit - CompanyControl.Investment(world, x, a), x.Price, x.Hiring, x.Invest,
            world.Data.CompaniesBalance.InvestRates.Select(r => r * a.Sales).ToArray(), x.Director, CompanyControl.DirectorFrom(world, x),
            state ? CompanyControl.Candidates(world, country, x) : [],
            (state ? new[] { CompanyControl.SellHome, CompanyControl.SellAbroad } : [CompanyControl.Buy, CompanyControl.Take])
                .Select(action => CompanyDeals.Plan(world, country, x, action, tax)).ToList());
    }
}
