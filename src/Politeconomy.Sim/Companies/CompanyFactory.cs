using Politeconomy.Sim.Data;
using Politeconomy.Sim.Diplomacy;
using Politeconomy.Sim.Government;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Companies;

/// <summary>Создание компаний: сколько их в отрасли, чем заняты, чьи и как называются. Все названия вымышлены. MODEL.md, «Компании».</summary>
public static class CompanyFactory
{
    /// <summary>Создать крупные компании отрасли; если отрасли в стране почти нет — ни одной.</summary>
    public static void Fill(World world, Country country, CountryCompanies c, CompanyIndustryRecord record)
    {
        var b = world.Data.CompaniesBalance;
        var e = world.Economy![country.Id];
        var i = CompanyModel.Index(world.Data, record.Industry);
        if (e.RealGdp <= 0 || e.Output[i] / e.RealGdp < b.MinShare)
            return;
        var size = CompanyModel.IndustryUsd(e, i);
        var branches = record.Branches.Where(x => size >= x.MinOutput).ToList();
        var count = Math.Max(branches.Count, 1 + b.SizeSteps.Count(s => size >= s));
        // В каждом направлении хотя бы одна компания; следующие — туда, где на компанию приходится больше выпуска.
        var taken = Enumerable.Repeat(1, branches.Count).ToArray();
        for (var k = branches.Count; k < count; k++)
        {
            var next = Enumerable.Range(0, branches.Count).MaxBy(x => branches[x].Weight / taken[x]);
            taken[next]++;
        }
        var total = branches.Sum(x => x.Weight);
        for (var n = 0; n < branches.Count; n++)
        {
            // Внутри направления первая компания крупнее следующих.
            var ranks = Enumerable.Range(1, taken[n]).Select(k => Math.Pow(k, -0.7)).ToList();
            foreach (var rank in ranks)
                Create(world, country, c, record, branches[n], record.Big * branches[n].Weight / total * rank / ranks.Sum(), canBeState: true);
        }
    }

    public static Company Create(World world, Country country, CountryCompanies c, CompanyIndustryRecord record, CompanyBranchRecord branch, double share, bool canBeState)
    {
        var id = c.NextId++;
        var r = CompanyModel.Rng(world, country.Id, id.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var company = new Company { Id = id, Industry = record.Industry, Branch = branch.Id, Share = share };
        SetOwner(world, country, company, record, canBeState, r);
        SetName(world, country, c, company, branch, r);
        company.Efficiency = Efficiency(world, country, company, r, 0);
        c.List.Add(company);
        return company;
    }

    /// <summary>Новая компания построенного государством завода: названа по главному городу области, вся прибыль — новая для бюджета.</summary>
    internal static void MakeState(World world, Country country, CountryCompanies c, Company company, RegionRecord region)
    {
        var word = world.Data.Companies.Branch(company.Industry, company.Branch).Words[0];
        var name = $"{(string.IsNullOrEmpty(region.Capital) ? region.Name : region.Capital)} {word}";
        (company.Ownership, company.Holder, company.Origin, company.Nationalized) = (Company.State, "", Company.Public, world.Date);
        company.Name = name;
        for (var n = 2; c.List.Any(x => x != company && x.Name == company.Name); n++)
            company.Name = $"{name} {n}";
        company.Efficiency = Efficiency(world, country, company, CompanyModel.Rng(world, country.Id, "built:" + company.Id), 0);
    }

    /// <summary>Качество управления: часть прошлогоднего плюс случайность; у государственных компаний в среднем хуже.</summary>
    public static double Efficiency(World world, Country country, Company company, DeterministicRandom r, double memory)
    {
        var b = world.Data.CompaniesBalance;
        var mean = company.Ownership == Company.State ? StateEfficiency(world, country) : 0;
        var noise = b.EfficiencySpread * Math.Sqrt(1 - memory * memory) * r.NextGaussian();
        return Math.Clamp(mean + memory * (company.Efficiency - mean) + noise, -b.EfficiencyMax, b.EfficiencyMax);
    }

    /// <summary>Насколько государственные компании в среднем управляются хуже частных (меньше нуля): тем сильнее, чем выше коррупция.</summary>
    public static double StateEfficiency(World world, Country country) =>
        world.Data.CompaniesBalance.StateEfficiency + world.Data.CompaniesBalance.CorruptionEfficiency * Corruption(country);

    /// <summary>Коррупция страны, 0–1.</summary>
    public static double Corruption(Country country) =>
        country.Stat("corruption_index") is var v && double.IsFinite(v) ? Math.Clamp(v / 100, 0, 1) : 0.5;

    static void SetOwner(World world, Country country, Company company, CompanyIndustryRecord record, bool canBeState, DeterministicRandom r)
    {
        var b = world.Data.CompaniesBalance;
        var communist = world.Data.Politics.Countries.FirstOrDefault(p => p.Id == country.Id)?.RulingFamily == "communist";
        var state = canBeState ? Math.Min(0.95, record.State * (communist ? b.CommunistState : b.RegimeState[(int)country.Regime])) : 0;
        var foreign = (1 - state) * Math.Min(0.8, record.Foreign * b.ForeignIncome[(int)country.Income]);
        var x = r.NextDouble();
        if (x < state)
            company.Ownership = Company.State;
        else if (x < state + foreign && Investor(world, country.Id, r) is { } investor)
            (company.Ownership, company.Holder) = (Company.Foreign, investor);
        else
            company.Ownership = r.Chance(b.Family) ? Company.Family : Company.Public;
    }

    /// <summary>Из какой страны иностранный хозяин: из богатых торговых партнёров, с которыми нет вражды и санкций.</summary>
    public static string? Investor(World world, string country, DeterministicRandom r)
    {
        var options = world.Countries
            .Where(p => p.Id != country && p.Income is IncomeGroup.High or IncomeGroup.UpperMiddle
                        && DiplomacyModel.Relations(world, country, p.Id) > -20
                        && DiplomacyModel.SanctionLevel(world, p.Id, country) == null && DiplomacyModel.SanctionLevel(world, country, p.Id) == null)
            .Select(p => (p.Id, Weight: DiplomacyModel.TradeShare(world, country, p.Id))).Where(p => p.Weight > 0.01).ToList();
        var x = r.NextDouble() * options.Sum(o => o.Weight);
        foreach (var (id, weight) in options)
            if ((x -= weight) < 0)
                return id;
        return null;
    }

    /// <summary>
    /// Название: «фамилия + слово направления», «город + слово» или «слово + направление». Фамилия — самого хозяина или
    /// основателя из страны владельца; фамилии известных фирм (banned) не берутся. В стране названия не повторяются.
    /// </summary>
    static void SetName(World world, Country country, CountryCompanies c, Company company, CompanyBranchRecord branch, DeterministicRandom r)
    {
        var data = world.Data;
        var file = data.Companies;
        var home = company.Ownership == Company.Foreign ? company.Holder : country.Id;
        var culture = CharacterFactory.CultureOf(data, home);
        var surnames = culture.Surnames.Where(s => !file.Banned.Contains(s)).ToList();
        var cities = data.Cities.Cities.Where(x => x.Country == home && x.Name.Length <= 12 && x.Name.All(char.IsLetter))
            .OrderByDescending(x => x.Population).ThenBy(x => x.Name, StringComparer.Ordinal).Take(20).Select(x => x.Name).ToList();
        var surname = Pick(surnames, r);
        for (var attempt = 0; attempt < 50; attempt++)
        {
            var word = Pick(branch.Words, r);
            var kind = r.NextDouble();
            var named = company.Ownership != Company.State && kind < (company.Ownership == Company.Family ? 0.7 : 0.35);
            company.Name = named ? $"{char.ToUpperInvariant(surname[0])}{surname[1..]} {word}"
                : cities.Count > 0 && kind < 0.75 ? $"{Pick(cities, r)}-{Pick(file.Names, r)}"
                : $"{Pick(file.Names, r)} {word}";
            if (c.List.All(x => x.Name != company.Name))
                break;
            surname = Pick(surnames, r);
        }
        if (company.Ownership != Company.Family)
            return;
        var female = r.Chance(0.15);
        var given = Pick(female ? culture.Female : culture.Male, r);
        var family = female ? CharacterFactory.Feminine(culture, surname) : surname;
        company.Holder = culture.Order == "family_given" ? $"{family} {given}" : $"{given} {family}";
    }

    static string Pick(IReadOnlyList<string> list, DeterministicRandom r) => list[r.Next(0, list.Count)];
}
