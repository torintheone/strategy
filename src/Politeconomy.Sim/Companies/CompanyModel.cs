using Politeconomy.Sim.Data;
using Politeconomy.Sim.Economy;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Industry;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Companies;

/// <summary>Счета компании, долл. в год: продажи, затраты, налог, прибыль; рабочие; цены её товара и её закупок к началу партии (1).</summary>
public readonly record struct CompanyAccounts(
    double Sales, double Materials, double Power, double Wages, double Equipment, double Loans, double Tax, double Profit,
    double Workers, double Price, double InputPrice)
{
    public double Margin => Sales > 0 ? Profit / Sales : 0;
}

/// <summary>
/// Крупные компании отраслей. Выпуск отрасли считает экономика, компании делят его между собой: прибыльные теснят убыточных,
/// убыточные разоряются. Экономику страны компании меняют только после решений игрока (<see cref="CompanyControl"/>). MODEL.md, «Компании».
/// </summary>
public static class CompanyModel
{
    public static IReadOnlyList<ISimSystem> Systems() => [new Systems.CompanySystem()];

    public static void Setup(World world)
    {
        var w = new WorldCompanies();
        world.Companies = w;
        foreach (var country in world.Countries)
        {
            var c = new CountryCompanies();
            w.Countries[country.Id] = c;
            foreach (var record in world.Data.Companies.Industries)
                CompanyFactory.Fill(world, country, c, record);
        }
    }

    /// <summary>Сохранение, сделанное до появления компаний: они создаются при загрузке.</summary>
    public static void Ensure(World world)
    {
        if (world.Companies == null && world.Economy != null && world.Industry != null)
            Setup(world);
    }

    /// <summary>Свой генератор на каждое решение: общая случайность мира от компаний не сдвигается.</summary>
    public static DeterministicRandom Rng(World world, string country, string key) => Rng(world, country, key, world.Date.DayNumber);

    /// <summary>То же с меткой времени: год вместо дня — чтобы кандидаты и покупатели не менялись весь год.</summary>
    public static DeterministicRandom Rng(World world, string country, string key, int stamp)
    {
        var h = 14695981039346656037UL;
        foreach (var ch in $"company:{country}:{key}:{stamp}")
            h = (h ^ ch) * 1099511628211UL;
        return new DeterministicRandom(world.Seed ^ h);
    }

    public static int Index(GameData data, string industry)
    {
        var industries = data.Industries.Industries;
        for (var i = 0; i < industries.Count; i++)
            if (industries[i].Id == industry)
                return i;
        throw new KeyNotFoundException($"Нет отрасли «{industry}» в data/industries.json");
    }

    /// <summary>Выпуск отрасли (добавленная стоимость), долл. в год.</summary>
    public static double IndustryUsd(CountryEconomy e, int industry) => e.Output[industry] * e.Price / e.ExchangeRate;

    /// <summary>Направление по номерам: отрасль, нормы расхода по товарам, какой товар оно делает (−1 — никакой), электричество на единицу выпуска.</summary>
    sealed record Line(int Industry, double[] Needs, int[] Makers, int Good, double Electricity);

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<GameData, Dictionary<(string, string), Line>> Lines = new();

    static Dictionary<(string, string), Line> For(GameData data) => Lines.GetValue(data, d =>
    {
        var goods = d.Chains.Goods;
        var lines = new Dictionary<(string, string), Line>();
        foreach (var record in d.Companies.Industries)
        {
            var usual = d.Chains.Industries.First(x => x.Industry == record.Industry).Needs;
            var electricity = d.CompaniesBalance.Electricity * d.Energy.Intensity.GetValueOrDefault(record.Industry, 1);
            foreach (var branch in record.Branches)
                lines[(record.Industry, branch.Id)] = new Line(Index(d, record.Industry),
                    goods.Select(g => (branch.Needs ?? usual).GetValueOrDefault(g.Industry)).ToArray(),
                    goods.Select(g => Index(d, g.Industry)).ToArray(), goods.ToList().FindIndex(g => g.Industry == record.Industry), electricity * branch.Power);
        }
        return lines;
    });

    public static CompanyAccounts Accounts(World world, Country country, Company company) =>
        Accounts(world, country, company, TaxRate(world, country));

    /// <summary>
    /// То же с готовой ставкой налога (<see cref="TaxRate"/>): она одна на всю страну. usual — без директора, цен и найма,
    /// которые выбрал игрок: сколько компания зарабатывала бы сама.
    /// </summary>
    public static CompanyAccounts Accounts(World world, Country country, Company company, double taxRate, bool usual = false)
    {
        var data = world.Data;
        var b = data.CompaniesBalance;
        var e = world.Economy![country.Id];
        var c = world.Industry![country.Id];
        var line = For(data)[(company.Industry, company.Branch)];
        var (i, own, electricity) = (line.Industry, line.Good, line.Electricity);
        var industry = data.Industries.Industries[i];

        // Закупки на единицу выпуска: сколько стоили на старте и сколько стоят сейчас. Дешёвый государственный металл дешевле и автозаводу.
        var managed = world.Companies?.Countries.GetValueOrDefault(country.Id);
        double before = 0, materials = 0;
        for (var g = 0; g < line.Needs.Length; g++)
        {
            var need = line.Needs[g] * world.Industry.Scale[g];
            before += need;
            materials += need * SupplyDeals.Paid(c, g) * (managed is { PriceFactor.Length: > 0 } ? managed.PriceFactor[line.Makers[g]] : 1);
        }
        var power = electricity * (world.Energy?.Countries.GetValueOrDefault(country.Id)?.CostRatio ?? 1);

        // Цена товара: у сырья — мировая, у остального — часть подорожавших затрат; нехватка товара поднимает цену ещё.
        var full = 1 + before + electricity;
        var price = 1 + data.IndustryBalance.CostPass * (materials + power - before - electricity) / full;
        if (own >= 0)
            price = data.Chains.Goods[own].Price != null ? c.PriceGoods[own] : price * (1 + data.IndustryBalance.ShortagePrice * c.MissingGoods[own]);

        var hired = 1.0;
        if (!usual)
        {
            price *= 1 + b.PriceStep * company.Price;
            hired += b.HireStep * company.Hiring;
        }

        // Людей не увольняют сразу: когда выпуск ниже обычного, зарплаты сокращаются только частью.
        var output = Math.Max(1e-9, e.Output[i]);
        var normal = e.Potential[i] / Math.Max(0.2, Supply.Factor(world, country.Id, i));
        var idle = Math.Clamp(normal / output - 1, -0.5, 1.5);
        var wages = (1 - industry.Alpha) * (1 + b.StickyWages * idle) * hired;

        var capital = e.Capital[i] / output;
        var equipment = Math.Min(b.Equipment * industry.Depreciation * capital, b.EquipmentMax * industry.Alpha);
        var rate = Math.Clamp(e.PolicyRate + e.Spread - e.Expectations, b.RateMin, b.RateMax);
        var loans = Math.Min(b.Debt * capital * rate, b.EquipmentMax * industry.Alpha);

        var size = company.Share * IndustryUsd(e, i);
        var cost = 1 - company.Efficiency - (usual ? 0 : company.Skill);
        var gross = full * price - (materials + power + wages) * cost - equipment - loans;
        var tax = gross > 0 ? gross * taxRate : 0;
        var workers = e.LaborForce * (1 - e.Unemployment) * e.EmploymentShare[i] * company.Share * b.Labor * hired;
        return new CompanyAccounts(size * full * price, size * materials * cost, size * power * cost, size * wages * cost,
            size * equipment, size * loans, size * tax, size * (gross - tax), workers, price, before > 0 ? materials / before : 1);
    }

    /// <summary>Налог на прибыль: обычная ставка × налоговая политика игрока и законы (как в доходах бюджета).</summary>
    public static double TaxRate(World world, Country country)
    {
        var e = world.Economy![country.Id];
        var revenues = world.Data.Budget.Revenues;
        for (var k = 0; k < revenues.Count; k++)
            if (revenues[k].Id == "cit")
                return Math.Clamp(world.Data.CompaniesBalance.Tax * Economy.Systems.BudgetSystem.Policy(e, k)
                                  * (1 + Laws.LawModel.Effect(world, country.Id, "revenue.cit")), 0, 0.9);
        return world.Data.CompaniesBalance.Tax;
    }

    public static void Update(World world)
    {
        foreach (var country in world.Countries)
        {
            var c = world.Companies![country.Id];
            var tax = TaxRate(world, country);
            foreach (var company in c.List)
            {
                var a = Accounts(world, country, company, tax);
                company.YearSales += a.Sales / 12;
                company.YearProfit += a.Profit / 12;
            }
            if (world.Date.Month == 1)
                CloseYear(world, country, c);
            CompanyControl.Update(world, country, c, tax);
            c.Snapshot = null;
        }
    }

    /// <summary>Итоги года: прибыльные расширяются за счёт убыточных, управление меняется, безнадёжные разоряются.</summary>
    static void CloseYear(World world, Country country, CountryCompanies c)
    {
        var b = world.Data.CompaniesBalance;
        foreach (var record in world.Data.Companies.Industries)
        {
            var rivals = c.List.Where(x => x.Industry == record.Industry).ToList();
            if (rivals.Count == 0)
            {
                // Отрасль выросла с нуля — в ней появляются крупные компании.
                CompanyFactory.Fill(world, country, c, record);
                continue;
            }
            var average = rivals.Sum(x => x.YearProfit) / Math.Max(1, rivals.Sum(x => x.YearSales));
            var total = rivals.Sum(x => x.Share);
            var r = Rng(world, country.Id, record.Industry);
            foreach (var x in rivals)
            {
                var margin = x.YearProfit / Math.Max(1, x.YearSales);
                // Высокие цены дают прибыль сегодня, но покупатели уходят к соперникам; низкие — наоборот.
                var pull = margin - average - b.PriceRivals * b.PriceStep * x.Price;
                x.Share *= 1 + Math.Clamp(b.ShareSpeed * pull, -b.ShareMax, b.ShareMax);
                x.LossYears = margin < b.LossMargin ? x.LossYears + 1 : 0;
                x.Efficiency = CompanyFactory.Efficiency(world, country, x, r, b.EfficiencyMemory);
                (x.LastSales, x.LastProfit) = (Math.Round(x.YearSales), Math.Round(x.YearProfit));
                x.YearSales = x.YearProfit = 0;
            }
            var scale = total / rivals.Sum(x => x.Share);
            foreach (var x in rivals)
                x.Share *= scale;
            if (rivals.Where(x => x.LossYears >= b.LossYears && x.Ownership != Company.State).MaxBy(x => x.LossYears) is { } weak && r.Chance(b.BankruptChance))
                Bankrupt(world, country, c, record, weak);
        }
    }

    /// <summary>Компания разорилась: её заводы и рабочие переходят новой, выпуск отрасли не меняется.</summary>
    static void Bankrupt(World world, Country country, CountryCompanies c, CompanyIndustryRecord record, Company old)
    {
        c.List.Remove(old);
        var branch = world.Data.Companies.Branch(record.Industry, old.Branch);
        var fresh = CompanyFactory.Create(world, country, c, record, branch, old.Share, canBeState: false);
        // Бывшая государственная: бюджет по-прежнему недополучает её прибыль.
        fresh.Origin = old.Origin;
        if (world.PlayerCountry == country.Id)
            world.Log(country.Id, "company",
                $"Разорилась компания {Fmt.Quote(old.Name)} ({branch.Name}): {Fmt.Plural(old.LossYears, "год", "года", "лет")} подряд с убытком. Её предприятия и работников забрала новая компания {Fmt.Quote(fresh.Name)}.");
    }
}
