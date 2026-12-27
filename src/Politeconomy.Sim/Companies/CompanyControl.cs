using Politeconomy.Sim.Economy;
using Politeconomy.Sim.Economy.Systems;
using Politeconomy.Sim.Government;
using Politeconomy.Sim.Laws;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Society;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Companies;

/// <summary>
/// Управление государственными компаниями: директор, цены, наём, вложения — и что всё это меняет в стране: доходы бюджета, выпуск
/// отраслей, безработицу, настроение. Считается только в разнице с тем, как было бы без решений игрока, поэтому пока он ничего
/// не решал, мир такой же, как без компаний. Сделки — <see cref="CompanyDeals"/>. MODEL.md, «Государственные компании».
/// </summary>
public static class CompanyControl
{
    public const string Buy = "buy", Take = "take", SellHome = "sell_home", SellAbroad = "sell_abroad";
    public static readonly string[] Actions = [Buy, Take, SellHome, SellAbroad];
    /// <summary>Закон о государственной собственности (laws.json).</summary>
    public const string OwnershipLaw = "state_ownership";

    // --- Каждый месяц

    /// <summary>Месяц: решения понемногу срабатывают, реакция забывается, вложения становятся мощностями.</summary>
    public static void Update(World world, Country country, CountryCompanies c, double taxRate)
    {
        if (!c.Managed)
            return;
        var b = world.Data.CompaniesBalance;
        c.Fear *= b.FearDecay;
        for (var k = 0; k < c.Reaction.Length; k++)
            c.Reaction[k] *= b.ReactionDecay;
        if (world.Date.Month == 1)
            Scandals(world, country, c);
        foreach (var x in c.List)
        {
            x.Skill += (SkillTarget(world, x) - x.Skill) / b.DirectorMonths;
            x.Output += (OutputTarget(world, country, x) - x.Output) / b.OutputMonths;
            if (x.Ownership == Company.State && x.Invest > 0)
                Build(world, country, c, x, taxRate);
        }
        Recompute(world, country, c, taxRate);
    }

    /// <summary>Насколько директор снижает затраты: умение помогает, нечестность мешает.</summary>
    static double SkillTarget(World world, Company x) => x.Director is { } d
        ? world.Data.CompaniesBalance.DirectorSkill * (d.Competence - 50) / 50 - world.Data.CompaniesBalance.DirectorTheft * d.Corruption / 100
        : 0;

    /// <summary>Как решения меняют выпуск компании: смена хозяина (государство управляет хуже), директор, дешёвые товары, лишние руки.</summary>
    static double OutputTarget(World world, Country country, Company x)
    {
        var b = world.Data.CompaniesBalance;
        var (now, before) = (x.Ownership == Company.State, (x.Origin ?? x.Ownership) == Company.State);
        var owner = now == before ? 0 : (now ? 1 : -1) * CompanyFactory.StateEfficiency(world, country);
        return owner + x.Skill - b.PriceOutput * x.Price + b.HireOutput * x.Hiring;
    }

    /// <summary>Вложения года на одной ступени, долл.: доля продаж.</summary>
    public static double Investment(World world, Company x, CompanyAccounts a) =>
        x.Ownership == Company.State ? world.Data.CompaniesBalance.InvestRates[x.Invest] * a.Sales : 0;

    /// <summary>Новые цеха: капитал отрасли растёт, и весь прирост — у этой компании, поэтому её доля больше, а у остальных меньше.</summary>
    static void Build(World world, Country country, CountryCompanies c, Company x, double taxRate)
    {
        var e = world.Economy![country.Id];
        var i = CompanyModel.Index(world.Data, x.Industry);
        var yield = world.Data.CompaniesBalance.InvestReturn * (1 - world.Data.IndustryBalance.SupportCorruption * CompanyFactory.Corruption(country));
        var money = Investment(world, x, CompanyModel.Accounts(world, country, x, taxRate)) / 12;
        var added = money * e.ExchangeRate / e.Price * yield;
        var before = e.Capital[i];
        if (before <= 0 || added <= 0)
            return;
        e.Capital[i] += added;
        foreach (var other in c.List.Where(o => o.Industry == x.Industry))
            other.Share *= before / e.Capital[i];
        x.Share += added / e.Capital[i];
    }

    /// <summary>Раз в год нечестный директор может попасться на взятках: его увольняют, люди возмущены.</summary>
    static void Scandals(World world, Country country, CountryCompanies c)
    {
        var b = world.Data.CompaniesBalance;
        foreach (var x in c.List)
        {
            if (x.Director is not { } d)
                continue;
            var kind = world.Data.Companies.Directors.FirstOrDefault(k => k.Id == d.Kind);
            if (!CompanyModel.Rng(world, country.Id, "scandal:" + x.Id).Chance(b.ScandalChance * d.Corruption / 100 * (kind?.Scandal ?? 1)))
                continue;
            x.Director = null;
            x.DirectorChanged = null;
            var loud = CompanyDeals.Loudness(world, country, x);
            React(c, Enumerable.Range(0, ClassIds.Count).Select(_ => -b.ScandalMood * loud).ToArray());
            Diplomacy.DiplomacyModel.Announce(world, country.Id, "company",
                $"Директор государственной компании {Fmt.Quote(x.Name)} попался на взятках и уволен. Люди возмущены. Нужен новый директор.");
        }
    }

    /// <summary>Добавить настроение классов, которое потом тает.</summary>
    internal static void React(CountryCompanies c, IReadOnlyList<double> moods)
    {
        if (c.Reaction.Length != ClassIds.Count)
            c.Reaction = new double[ClassIds.Count];
        for (var k = 0; k < c.Reaction.Length; k++)
            c.Reaction[k] += moods[k];
    }

    // --- Что меняется в стране

    /// <summary>
    /// Что компания меняет в бюджете, долл. в год: прибыль, которая приходит в казну, и убыток, который казна покрывает, — в разнице с
    /// тем, что было бы без игрока. Прибыль компаний, которые и до него были государственными, уже сидит в доходах бюджета; у
    /// проданных она потеряна.
    /// </summary>
    public static (double Income, double Loss) Budget(World world, Country country, Company x, double taxRate)
    {
        double income = 0, loss = 0;
        if (x.Ownership == Company.State)
        {
            var a = CompanyModel.Accounts(world, country, x, taxRate);
            var net = a.Profit - Investment(world, x, a);
            (income, loss) = (Math.Max(0, net), Math.Max(0, -net));
        }
        if ((x.Origin ?? x.Ownership) == Company.State)
        {
            var usual = CompanyModel.Accounts(world, country, x, taxRate, usual: true).Profit;
            income -= Math.Max(0, usual);
            loss -= Math.Max(0, -usual);
        }
        return (income, loss);
    }

    /// <summary>Пересчитать всё, что компании меняют в стране: после каждого решения и раз в месяц.</summary>
    internal static void Recompute(World world, Country country, CountryCompanies c, double taxRate)
    {
        var data = world.Data;
        var b = data.CompaniesBalance;
        var e = world.Economy![country.Id];
        var n = data.Industries.Industries.Count;
        var output = Enumerable.Repeat(1.0, n).ToArray();
        var price = Enumerable.Repeat(1.0, n).ToArray();
        var mood = c.Reaction.Length == ClassIds.Count ? (double[])c.Reaction.Clone() : new double[ClassIds.Count];
        double income = 0, loss = 0, jobs = 0, everyone = 0, workers = 0;
        foreach (var x in c.List)
        {
            var i = CompanyModel.Index(data, x.Industry);
            output[i] += x.Share * x.Output;
            if (x.Ownership == Company.State || x.Origin == Company.State)
            {
                var budget = Budget(world, country, x, taxRate);
                income += budget.Income;
                loss += budget.Loss;
            }
            if (x.Ownership != Company.State || (x.Price == 0 && x.Hiring == 0))
                continue;
            price[i] += x.Share * b.PriceStep * x.Price;
            var a = CompanyModel.Accounts(world, country, x, taxRate);
            var hired = a.Workers - a.Workers / (1 + b.HireStep * x.Hiring);
            jobs += hired;
            everyone -= b.PriceMood * x.Price * a.Sales / Math.Max(1, e.GdpUsd);
            workers += b.HireMood * x.Hiring * a.Workers / Math.Max(1, e.LaborForce);
        }
        for (var k = 0; k < mood.Length; k++)
            mood[k] = Math.Clamp(mood[k] + (k == ClassIds.Capitalists ? 0 : everyone)
                                 + (k is ClassIds.Skilled or ClassIds.Unskilled or ClassIds.Unemployed ? workers : 0), -2 * b.MoodMax, b.MoodMax);
        (c.OutputFactor, c.PriceFactor, c.Mood) = (output, price, mood);

        var other = LawModel.Effect(world, country.Id, "revenue.soe") - c.Effects.GetValueOrDefault("revenue.soe");
        c.Effects.Clear();
        c.Dividends = Money(world, country, c, income, loss, other);
        Set(c, "natural_unemployment", -100 * b.JobEffect * jobs / Math.Max(1, e.LaborForce));
        Set(c, "spread", b.FearSpread * c.Fear);
        Set(c, "potential_growth", -b.FearGrowth * c.Fear);
        Set(c, "index.rule_of_law", -b.FearRuleOfLaw * c.Fear);
        c.Snapshot = null;
    }

    /// <summary>
    /// Деньги компаний в бюджете: прибыль — в доходы госпредприятий, убыток — в расходы на промышленную политику. Продажа, дешёвые цены
    /// и вложения уменьшают доходы госпредприятий, но не ниже десятой части. Возвращает итог, долл. в год.
    /// </summary>
    static double Money(World world, Country country, CountryCompanies c, double income, double loss, double other)
    {
        var e = world.Economy![country.Id];
        // Сколько долларов в год дают все госпредприятия по обычной ставке.
        var usual = UsualRevenue(world, e, "soe") / e.ExchangeRate;
        if (usual <= 0)
            return 0;
        income = Math.Max(income, -0.9 * Math.Max(0, 1 + other) * usual);
        Set(c, "revenue.soe", income / usual);
        Set(c, "spending.industry", loss * e.ExchangeRate / Math.Max(1, e.StructuralGdp) * 100);
        return income - loss;
    }

    /// <summary>Сколько даёт бюджету вид доходов без поправок законов и решений, в валюте страны за год.</summary>
    internal static double UsualRevenue(World world, CountryEconomy e, string id)
    {
        var revenues = world.Data.Budget.Revenues;
        var k = 0;
        while (k < revenues.Count - 1 && revenues[k].Id != id)
            k++;
        return e.RevenueRate[k] * BudgetSystem.Policy(e, k) * EconomyCalibration.RevenueBase(revenues[k], e, e.Gap);
    }

    static void Set(CountryCompanies c, string key, double value)
    {
        if (Math.Abs(value) > 1e-9)
            c.Effects[key] = value;
    }

    // --- Решения игрока и ИИ

    /// <summary>Государственная компания страны, которая сейчас решает (игрок или ИИ в свой ход), или null.</summary>
    static Company? Own(World world, string country, int id) =>
        Diplomacy.DiplomacyModel.Acts(world, country) && world.Companies?.Countries.GetValueOrDefault(country)?.List.FirstOrDefault(x => x.Id == id)
            is { Ownership: Company.State } x ? x : null;

    internal static void Changed(World world, Country country)
    {
        var c = world.Companies![country.Id];
        c.Managed = true;
        Recompute(world, country, c, CompanyModel.TaxRate(world, country));
    }

    /// <summary>Цены: −1 ниже обычных, 0 обычные, 1 выше.</summary>
    public static bool SetPrice(World world, string country, int id, int level) => Policy(world, country, id, level, x => x.Price, (x, v) => x.Price = v,
        ["цены ниже обычных", "цены обычные", "цены выше обычных"], -1);

    /// <summary>Наём: −1 сократить лишних, 0 обычный, 1 взять больше людей.</summary>
    public static bool SetHiring(World world, string country, int id, int level) => Policy(world, country, id, level, x => x.Hiring, (x, v) => x.Hiring = v,
        ["часть работников сократят", "работников столько, сколько нужно", "наймут больше людей"], -1);

    /// <summary>Вложения в новые мощности: ступень invest_rates.</summary>
    public static bool SetInvest(World world, string country, int id, int level)
    {
        var rates = world.Data.CompaniesBalance.InvestRates;
        return Policy(world, country, id, level, x => x.Invest, (x, v) => x.Invest = v,
            rates.Select(r => r == 0 ? "новых мощностей не строят" : $"на новые мощности идёт {Fmt.Number(r * 100, 0)}% продаж").ToList(), 0);
    }

    static bool Policy(World world, string country, int id, int level, Func<Company, int> get, Action<Company, int> set, IReadOnlyList<string> words, int first)
    {
        if (level < first || level >= first + words.Count || Own(world, country, id) is not { } x || get(x) == level)
            return false;
        set(x, level);
        Changed(world, world[country]);
        Diplomacy.DiplomacyModel.Announce(world, country, "company", $"Государственная компания {Fmt.Quote(x.Name)}: {words[level - first]}.", News.NewsModel.None);
        return true;
    }

    /// <summary>Три кандидата в директора, по одному каждого вида; одни и те же весь год.</summary>
    public static IReadOnlyList<Director> Candidates(World world, Country country, Company x)
    {
        var r = CompanyModel.Rng(world, country.Id, "director:" + x.Id, world.Date.Year);
        return world.Data.Companies.Directors.Select(k => new Director(CharacterFactory.RandomName(world.Data, country.Id, r.Chance(0.3), r), k.Id,
            Math.Round(k.Competence[0] + (k.Competence[1] - k.Competence[0]) * r.NextDouble()),
            Math.Round(k.Corruption[0] + (k.Corruption[1] - k.Corruption[0]) * r.NextDouble()), world.Date)).ToList();
    }

    /// <summary>С какого дня директора можно сменить (null — уже можно).</summary>
    public static DateOnly? DirectorFrom(World world, Company x) =>
        x is { Director: not null, DirectorChanged: { } changed } && changed.AddMonths(world.Data.CompaniesBalance.DirectorWait) is var from && from > world.Date ? from : null;

    /// <summary>Назначить директора. Имя сверяется: если за это время начался новый год и кандидаты сменились, назначения не будет.</summary>
    public static bool Appoint(World world, string country, int id, string name)
    {
        if (Own(world, country, id) is not { } x || DirectorFrom(world, x) != null
            || Candidates(world, world[country], x).FirstOrDefault(d => d.Name == name) is not { } director || x.Director?.Name == name)
            return false;
        var kind = world.Data.Companies.Directors.First(k => k.Id == director.Kind);
        (x.Director, x.DirectorChanged) = (director, world.Date);
        CompanyDeals.MoveGroups(world, country, kind.Groups, CompanyDeals.Loudness(world, world[country], x));
        Changed(world, world[country]);
        Diplomacy.DiplomacyModel.Announce(world, country, "company", $"Новый директор государственной компании {Fmt.Quote(x.Name)} — {director.Name} ({kind.Name.ToLowerInvariant()}).",
            world.PlayerCountry == country ? null : News.NewsModel.None);
        return true;
    }
}
