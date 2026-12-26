using Politeconomy.Sim.Industry;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Engine;

/// <summary>
/// Отрасли страны в снимке. По отраслям (порядок industries.json): доля в ВВП, занятые (человек), рост за прошлый год,
/// потери из-за поставок, электричества и дорог (0–1). По товарам (порядок goods из chains.json): своя доля, нехватка,
/// цена к началу партии. Support — приоритетные отрасли и ступень; Offers — только у страны игрока.
/// </summary>
public sealed record IndustrySnapshot(
    IReadOnlyList<double> Share, IReadOnlyList<double> Workers, IReadOnlyList<double> Growth,
    IReadOnlyList<double> SupplyCut, IReadOnlyList<double> PowerCut, IReadOnlyList<double> RoadCut,
    IReadOnlyList<double> Own, IReadOnlyList<double> Missing, IReadOnlyList<double> Price,
    IReadOnlyDictionary<string, int> Support, IReadOnlyList<SupportOffer>? Offers)
{
    public static IndustrySnapshot Capture(World world, Country country, CountryIndustry c)
    {
        var e = world.Economy![country.Id];
        var n = e.Output.Length;
        var total = Math.Max(1e-9, e.RealGdp);
        var workers = e.LaborForce * (1 - e.Unemployment);
        var share = new double[n];
        var jobs = new double[n];
        for (var i = 0; i < n; i++)
        {
            share[i] = e.Output[i] / total;
            jobs[i] = workers * e.EmploymentShare[i];
        }
        List<SupportOffer>? offers = null;
        if (world.PlayerCountry == country.Id)
            offers = world.Data.Industries.Industries.Select(i => new SupportOffer(
                IndustryModel.WhyNot(world, country.Id, i.Id),
                Enumerable.Range(0, world.Data.IndustryBalance.SupportRates.Count).Select(l => IndustryModel.SupportCost(world, country.Id, i.Id, l)).ToList())).ToList();
        return new IndustrySnapshot(share, jobs, (double[])c.Growth.Clone(), (double[])c.Cut.Clone(),
            (double[]?)world.Energy?.Countries.GetValueOrDefault(country.Id)?.Cut.Clone() ?? new double[n],
            (double[]?)world.Infrastructure?.Countries.GetValueOrDefault(country.Id)?.Cut.Clone() ?? new double[n],
            (double[])c.OwnGoods.Clone(), (double[])c.MissingGoods.Clone(), (double[])c.PriceGoods.Clone(),
            new Dictionary<string, int>(c.Support, StringComparer.Ordinal), offers);
    }
}

/// <summary>Поддержка отрасли: почему нельзя (null — можно) и цена каждой ступени, % ВВП в год.</summary>
public sealed record SupportOffer(string? WhyNot, IReadOnlyList<double> Costs);
