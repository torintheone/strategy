using Politeconomy.Sim.Companies;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Infrastructure;

/// <summary>Что значит строить в этой области: во сколько раз меняется цена, почему и сколько людей страны живёт рядом (0–1).</summary>
public sealed record SitePlace(double Cost, IReadOnlyList<string> Notes);

/// <summary>
/// Заводы, шахты и электростанции, которые игрок строит в выбранной области. Стройка, деньги и сроки — общие с остальными стройками
/// (<see cref="InfrastructureModel"/>); здесь — что даёт завод, чем отличаются места, кому он достаётся и что с ним бывает, если
/// область потеряна. MODEL.md, «Заводы и электростанции в областях».
/// </summary>
public static class SiteModel
{
    /// <summary>Завод: сколько капитала получит отрасль (в её единицах), рабочие места, выпуск (долл. в год), электричество (ТВт·ч в год).</summary>
    public sealed record FactoryResult(double Capital, double Jobs, double Output, double Power, string? WhyNot);

    public static FactoryResult Factory(World world, Country country, ProjectRecord record, double scale)
    {
        var data = world.Data;
        var b = data.InfrastructureBalance;
        var e = world.Economy![country.Id];
        var i = CompanyModel.Index(data, record.Industry!);
        if (e.Tfp[i] <= 0 || e.Capital[i] <= 0 || e.Output[i] <= 0)
            return new FactoryResult(0, 0, 0, 0, "В стране нет такой отрасли: некому работать и управлять.");
        var capital = record.CostBn * 1e9 * scale * e.ExchangeRate / e.Price * b.SiteReturn;
        var growth = Math.Pow(1 + capital / e.Capital[i], data.Industries.Industries[i].Alpha) - 1;
        var jobs = e.LaborForce * (1 - e.Unemployment) * e.EmploymentShare[i] * growth * data.CompaniesBalance.Labor;
        var power = 0.0;
        if (world.Energy?.Countries.GetValueOrDefault(country.Id) is { } energy)
        {
            double Intensity(int k) => data.Energy.Intensity.GetValueOrDefault(data.Industries.Industries[k].Id, 1);
            var all = Enumerable.Range(0, e.Output.Length).Sum(k => Intensity(k) * e.Output[k]);
            power = energy.Demand * (1 - energy.Households) * Intensity(i) * e.Output[i] * growth / all;
        }
        string? why = null;
        if (record.Deposit && e.Output[i] < b.SiteDeposit * e.RealGdp)
            why = "Нет разведанных запасов сырья.";
        else if ((int)country.Income < record.MinIncome)
            why = "Стране пока не хватает технологий и специалистов.";
        return new FactoryResult(capital, jobs, CompanyModel.IndustryUsd(e, i) * growth, power, why);
    }

    /// <summary>Во сколько раз стройка дороже или дешевле, чем в начале партии: металл и машины меняются в цене.</summary>
    public static double Materials(World world, Country country)
    {
        if (world.Industry?.Countries.GetValueOrDefault(country.Id) is not { } c)
            return 1;
        var b = world.Data.InfrastructureBalance;
        var goods = world.Data.Chains.Goods;
        double Price(string industry) => c.PriceGoods[goods.ToList().FindIndex(g => g.Industry == industry)] - 1;
        return 1 + b.SiteMetal * Price("metallurgy") + b.SiteMachines * Price("machinery");
    }

    /// <summary>Почему сейчас нельзя: занятые строители, непосильная цена (cost — доля ВВП), чужая или занятая врагом область; null — можно.</summary>
    public static string? WhyNot(World world, Country country, double cost, string? region)
    {
        var b = world.Data.InfrastructureBalance;
        var running = world.Infrastructure![country.Id].Projects.Count(p => p is { Done: false, Region: not null });
        if (running >= b.SiteLimit)
            return $"Уже идёт {Fmt.Plural(running, "стройка", "стройки", "строек")}: строителей больше нет.";
        if (cost > b.SiteMaxCost)
            return $"Слишком дорого: {Fmt.Number(cost * 100, 1)}% ВВП, а стране по силам не больше {Fmt.Number(b.SiteMaxCost * 100, 0)}%.";
        if (region != null && (world.RegionById(region) is not { } r || r.Owner != country.Id || r.Controller != country.Id))
            return "Эта область вам не подчиняется.";
        return null;
    }

    /// <summary>Чем место отличается от обычного. Считается только по данным карты, поэтому подходит и модели, и интерфейсу.</summary>
    public static SitePlace At(GameData data, ProjectRecord record, string regionId, double jobs)
    {
        var b = data.InfrastructureBalance;
        var region = Regions(data)[regionId];
        var mountains = Math.Clamp(region.Mountains, 0, 1);
        var density = region.Info.Population / Math.Max(1.0, region.Info.AreaKm2);
        var notes = new List<string>();
        var extra = 0.0;
        void Add(double value, string text)
        {
            if (value < 0.005)
                return;
            extra += value;
            notes.Add($"{text}: дороже на {Fmt.Number(value * 100, 0)}%");
        }
        Add(b.SiteRemote * Math.Max(0, 1 - density / b.SiteRemoteDensity), "Безлюдные места, нужны дороги и посёлки");
        if (record.Plant == "hydro")
            Add(b.SiteHydroFlat * Math.Max(0, 1 - mountains / b.SiteHydroMountains), "Река равнинная, нужна длинная плотина");
        else
            Add(b.SiteMountains * mountains, "Горы");
        Add(b.SiteLabor * Math.Clamp(jobs / Math.Max(1, region.Info.Population) / b.SiteCrowd - 1, 0, 1), "Не хватает рабочих рук, людей придётся привозить");
        return new SitePlace(1 + extra, notes);
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<GameData, Dictionary<string, (RegionRecord Info, double Mountains)>> Places = new();

    static Dictionary<string, (RegionRecord Info, double Mountains)> Regions(GameData data) => Places.GetValue(data, d =>
    {
        var terrain = d.Terrain.Regions.ToDictionary(t => t.Id, t => t.Mountains, StringComparer.Ordinal);
        return d.Regions.Regions.ToDictionary(r => r.Id, r => (r, terrain.GetValueOrDefault(r.Id)), StringComparer.Ordinal);
    });

    /// <summary>«, Сан-Паулу» после названия стройки; у строек без места — пусто.</summary>
    public static string Where(World world, string? region) => region != null && world.RegionById(region) is { } r ? $", {r.Name}" : "";

    // --- Каждый месяц

    /// <summary>Потерянные области, стройки под чужим контролем (стоят) и ремонт готовых заводов: без него они бы понемногу исчезали.</summary>
    public static void Month(World world, Country country, CountryInfrastructure c)
    {
        if (!c.Projects.Any(p => p.Region != null))
            return;
        foreach (var p in c.Projects.Where(p => p.Region != null && world.RegionById(p.Region)?.Owner != country.Id).ToList())
        {
            c.Projects.Remove(p);
            Diplomacy.DiplomacyModel.Announce(world, country.Id, "project", $"Потеряно вместе с областью: «{p.Name}»{Where(world, p.Region)}.");
        }
        var e = world.Economy![country.Id];
        foreach (var p in c.Projects.Where(p => p.Region != null))
        {
            var free = world.RegionById(p.Region!)!.Controller == country.Id;
            if (!p.Done)
            {
                if (!free)
                    p.Ends = p.Ends.AddMonths(1);
            }
            else if (free && Record(world, p).Industry is { } industry)
            {
                var i = CompanyModel.Index(world.Data, industry);
                e.Capital[i] += world.Data.Industries.Industries[i].Depreciation * p.Amount / 12;
            }
        }
    }

    static ProjectRecord Record(World world, Project p) => world.Data.Infrastructure.Projects.First(x => x.Id == p.Template);

    /// <summary>Недовольство из-за грязных и опасных объектов: тем больше, чем больше людей живёт рядом.</summary>
    public static double Harm(World world, Country country, CountryInfrastructure c)
    {
        var b = world.Data.InfrastructureBalance;
        return c.Projects.Where(p => p is { Done: true, Region: not null })
            .Sum(p => b.SiteHarm * Record(world, p).Harm * b.SiteSizes[p.Size] * Nearby(world, country, p.Region!));
    }

    /// <summary>Насколько объект мешает соседям: вред вида × размер.</summary>
    internal static double HarmOf(World world, Project p) => Record(world, p).Harm * world.Data.InfrastructureBalance.SiteSizes[p.Size];

    /// <summary>Какая доля жителей страны живёт в области.</summary>
    static double Nearby(World world, Country country, string region) =>
        Math.Clamp(Regions(world.Data)[region].Info.Population / Math.Max(1, world.Demography![country.Id].Total), 0, 1);

    /// <summary>На сколько процентных пунктов новые рабочие места снижают безработицу.</summary>
    public static double Jobs(World world, Country country, CountryInfrastructure c) => world.Data.InfrastructureBalance.SiteJobs * 100
        * c.Projects.Where(p => p is { Done: true, Region: not null }).Sum(p => p.Jobs) / Math.Max(1, world.Economy![country.Id].LaborForce);

    // --- Готовый завод

    /// <summary>
    /// Завод достроен: отрасль получает новые мощности, а завод — хозяина. Построенный государством (бюджет или кредит) достаётся
    /// государственной компании, построенный инвестором — частной. Возвращает фразу о хозяине для журнала.
    /// </summary>
    internal static string Complete(World world, Country country, Project p, ProjectRecord record)
    {
        var e = world.Economy![country.Id];
        var i = CompanyModel.Index(world.Data, record.Industry!);
        var before = e.Capital[i];
        e.Capital[i] += p.Amount;
        if (world.Companies?.Countries.GetValueOrDefault(country.Id) is not { } c
            || world.Data.Companies.Industries.FirstOrDefault(x => x.Industry == record.Industry) is not { } industry)
            return "";
        var share = p.Amount / e.Capital[i];
        foreach (var x in c.List.Where(x => x.Industry == record.Industry))
            x.Share *= before / e.Capital[i];

        var state = p.Financing != "ppp";
        // Государству — компания, которая уже перешла к нему по воле игрока: её прибыль и так целиком идёт в бюджет.
        var owner = c.List.Where(x => x.Industry == record.Industry && x.Branch == record.Branch
                && (x.Ownership == Company.State) == state && (!state || x.Origin is { } origin && origin != Company.State))
            .MaxBy(x => x.Share);
        var fresh = owner == null;
        if (owner == null)
        {
            owner = CompanyFactory.Create(world, country, c, industry, world.Data.Companies.Branch(record.Industry!, record.Branch!), 0, canBeState: false);
            if (state)
                CompanyFactory.MakeState(world, country, c, owner, Regions(world.Data)[p.Region!].Info);
        }
        owner.Share += share;
        p.Company = owner.Id;
        c.Snapshot = null;
        if (state)
            CompanyControl.Changed(world, country);
        return (state, fresh) switch
        {
            (true, true) => $" Им управляет новая государственная компания {Fmt.Quote(owner.Name)}.",
            (true, false) => $" Его получила государственная компания {Fmt.Quote(owner.Name)}.",
            _ => $" Хозяин — частная компания {Fmt.Quote(owner.Name)}.",
        };
    }
}
