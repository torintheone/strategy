using Politeconomy.Sim.Companies;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Engine;

/// <summary>
/// Компания в снимке. Share — доля в выпуске отрасли; Accounts — счета в долларах за год по ценам этого месяца; LastSales и
/// LastProfit — за прошлый год (null — его ещё не было); Efficiency — качество управления (0 — обычное).
/// </summary>
public sealed record CompanySnapshot(
    int Id, string Name, string Industry, string Branch, string Ownership, string Holder, double Share,
    CompanyAccounts Accounts, double? LastSales, double? LastProfit, double Efficiency, int LossYears)
{
    /// <summary>Компании страны, самые крупные по продажам — первыми.</summary>
    public static IReadOnlyList<CompanySnapshot> Capture(World world, Country country, CountryCompanies c)
    {
        if (c.Snapshot != null)
            return c.Snapshot;
        var tax = CompanyModel.TaxRate(world, country);
        return c.Snapshot = c.List.Select(x => new CompanySnapshot(x.Id, x.Name, x.Industry, x.Branch, x.Ownership, x.Holder, x.Share,
                CompanyModel.Accounts(world, country, x, tax), x.LastSales, x.LastProfit, x.Efficiency, x.LossYears))
            .OrderByDescending(x => x.Accounts.Sales).ThenBy(x => x.Id).ToList();
    }
}
