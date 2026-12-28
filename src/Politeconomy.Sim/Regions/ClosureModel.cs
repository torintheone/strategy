using Politeconomy.Sim.Companies;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Society;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Regions;

/// <summary>
/// Закрытие завода в конкретном регионе страны игрока. Хозяин слабой компании предупреждает заранее, и до срока можно решить: дать денег,
/// выкупить компанию, переучить людей или не вмешиваться. Закрытый завод оставляет людей без работы, и протест может начаться прямо там.
/// Случайность своя: ход мира без игрока не меняется. MODEL.md, «Закрытие завода».
/// </summary>
public static class ClosureModel
{
    /// <summary>Решение, которое выкупает компанию целиком: цену и согласие считает <see cref="CompanyDeals"/>.</summary>
    public const string Buy = "buy";
    /// <summary>Что будет, если не ответить до срока.</summary>
    public const string Ignore = "close";

    public static ClosureChoiceRecord Choice(GameData data, string id) => data.RegionEconomy.Closures.Choices.First(c => c.Id == id);

    /// <summary>«металлургический завод», «шахта» — как назвать предприятие этой отрасли.</summary>
    public static string Kind(GameData data, string industry) => data.RegionEconomy.Closures.Plants.First(p => p.Industry == industry).Name;

    /// <summary>То же коротко и в винительном падеже: «закрывают шахту».</summary>
    public static string Object(GameData data, string industry) => data.RegionEconomy.Closures.Plants.First(p => p.Industry == industry).Object;

    internal static void Month(World world)
    {
        foreach (var (country, c) in world.RegionLife!.Countries)
            foreach (var x in c.Closures.ToList())
                Step(world, country, c, x);
        if (world.PlayerCountry is { } me && world.ById(me) != null && world.Companies != null)
            Threaten(world, me, world.RegionLife.Countries[me]);
    }

    static void Step(World world, string country, CountryRegions c, PlantClosure x)
    {
        if (world.RegionById(x.Region)?.Controller != country)
            c.Closures.Remove(x);
        else if (x.Decision == null)
        {
            if (world.Companies?.Countries.GetValueOrDefault(country)?.List.FirstOrDefault(o => o.Id == x.Company) is { Ownership: Company.State })
            {
                // Компанию национализировали на её странице: государство рабочих не увольняет.
                c.Closures.Remove(x);
                Log(world, country, x, "компания теперь государственная, предприятие продолжает работать.");
            }
            else if (world.Date >= x.Deadline)
                Decide(world, country, c, x, Ignore);
        }
        else if (world.Date >= x.Until)
        {
            var choice = Choice(world.Data, x.Decision);
            c.Closures.Remove(x);
            if (choice.Jobs > 0)
                Log(world, country, x, "переобучение закончилось, новых выплат не будет.");
            else if (Rng(world, country, "recover:" + x.Id).Chance(world.Data.RegionTroubleBalance.Recover))
                Log(world, country, x, "дела поправились, предприятие работает без вашей помощи.");
            else
            {
                (x.Decision, x.Until, x.Cost, x.Announced, x.Deadline) = (null, null, 0, world.Date, Deadline(world));
                c.Closures.Add(x);
                Log(world, country, x, $"деньги кончились, и хозяин снова хочет закрыть предприятие. Решить нужно до {Fmt.Date(x.Deadline)}.");
            }
        }
    }

    static DateOnly Deadline(World world) => world.Date.AddMonths(world.Data.RegionTroubleBalance.AnswerMonths);

    // --- Кто закрывается

    /// <summary>Насколько плохи дела компании: 0 — прибыль нормальная, больше 1 — убыток.</summary>
    static double Risk(RegionTroubleBalance b, Company x, CompanyAccounts a) =>
        Math.Clamp((b.SafeMargin - a.Margin) / b.SafeMargin, 0, 3) + x.LossYears * 0.5;

    static void Threaten(World world, string me, CountryRegions c)
    {
        var b = world.Data.RegionTroubleBalance;
        if (c.Closures.Any(x => x.Decision == null) || c.LastClosure?.AddMonths(b.PauseMonths) > world.Date)
            return;
        // Первые месяцы у власти — без закрытий.
        if (c.LastClosure == null)
        {
            c.LastClosure = world.Date.AddMonths(b.FirstMonths - b.PauseMonths);
            return;
        }
        var country = world[me];
        var plants = world.Data.RegionEconomy.Closures.Plants.Select(p => p.Industry).ToHashSet(StringComparer.Ordinal);
        var tax = CompanyModel.TaxRate(world, country);
        var list = world.Companies![me].List.Where(x => x.Ownership != Company.State && plants.Contains(x.Industry) && c.Closures.All(o => o.Company != x.Id)
                && !(c.Closers.TryGetValue(x.Id, out var year) && year + b.RepeatYears > world.Date.Year))
            .Select(x => (Company: x, Accounts: CompanyModel.Accounts(world, country, x, tax))).Select(x => (x.Company, x.Accounts, Risk: Risk(b, x.Company, x.Accounts)))
            .OrderByDescending(x => x.Risk).ThenBy(x => x.Company.Id).ToList();
        var rng = Rng(world, me, "closure");
        if (list.Count == 0 || !rng.Chance(Math.Min(b.ChanceMax, b.ChanceBase + b.ChanceRisk * list.Sum(x => x.Risk))))
            return;
        // Слабые закрывают заводы чаще, но и у крепких бывают лишние.
        var roll = rng.NextDouble() * list.Sum(x => x.Risk + b.StrongRisk);
        var (company, accounts, _) = list.FirstOrDefault(x => (roll -= x.Risk + b.StrongRisk) < 0, list[^1]);
        Announce(world, me, company, accounts, rng);
    }

    /// <summary>Объявить о закрытии завода этой компании сейчас, не дожидаясь случая.</summary>
    public static PlantClosure? Announce(World world, string country, Company company) =>
        Announce(world, country, company, CompanyModel.Accounts(world, world[country], company), Rng(world, country, "closure"));

    /// <summary>Хозяин объявил о закрытии: предприятие стоит там, где этой отрасли больше.</summary>
    internal static PlantClosure? Announce(World world, string me, Company company, CompanyAccounts accounts, DeterministicRandom rng)
    {
        var b = world.Data.RegionTroubleBalance;
        var c = world.RegionLife!.Countries[me];
        var regions = RegionModel.Of(world, me).Where(r => world.RegionById(r.Id)!.Owner == me).ToList();
        if (regions.Count == 0)
            return null;
        var industry = CompanyModel.Index(world.Data, company.Industry);
        var e = world.Economy![me];
        var usual = Math.Max(1e-6, e.Output[industry] / Math.Max(1e-9, e.Output.Sum()));
        // Металлурги — в краю металлургов: где отрасли больше обычного, там и большие заводы. Один регион дважды подряд страдает реже.
        var home = regions.Where(r => r.Industries[industry] >= usual * b.HomeShare).ToList();
        var region = ProtestPlaces.Pick(rng, home.Count > 0 ? home : regions, r => r.Share * r.Output * r.Industries[industry] * Math.Pow(Math.Min(5, r.Industries[industry] / usual), 2)
            / (1 - RegionActions.Closed(world, r.Id)));
        // Завод — часть компании, но не больше, чем может потерять один регион.
        var people = region.Share * e.LaborForce;
        var jobs = Math.Min(accounts.Workers * (b.PlantMin + (b.PlantMax - b.PlantMin) * rng.NextDouble()), Math.Min(b.JobsMax, people * b.PointsMax / 100));
        if (jobs < 1)
            return null;
        var gdp = Enumerable.Range(0, e.Output.Length).Sum(i => CompanyModel.IndustryUsd(e, i));
        var x = new PlantClosure
        {
            Id = c.NextClosure++, Region = region.Id, Company = company.Id, Name = company.Name, Industry = company.Industry, Jobs = Math.Round(jobs),
            Points = jobs / people * 100, Wages = accounts.Wages * jobs / Math.Max(1, accounts.Workers) / gdp * 100, Announced = world.Date, Deadline = Deadline(world),
        };
        c.Closures.Add(x);
        (c.LastClosure, c.Closers[company.Id]) = (world.Date, world.Date.Year);
        Log(world, me, x, $"хозяин хочет закрыть предприятие, без работы останутся {Fmt.People(x.Jobs)} человек вместе с поставщиками. Решить нужно до {Fmt.Date(x.Deadline)}.");
        return x;
    }

    // --- Решение

    /// <summary>Почему так решить нельзя; null — можно.</summary>
    public static string? WhyNot(World world, string country, PlantClosure x, string choice)
    {
        if (x.Decision != null)
            return "Уже решено.";
        if (choice != Buy)
            return null;
        return Owner(world, country, x) is not { } company ? "Компания уже разорилась."
            : CompanyDeals.Plan(world, world[country], company, CompanyControl.Buy, CompanyModel.TaxRate(world, world[country])).WhyNot is { } why ? $"Не получится: {why}." : null;
    }

    static Company? Owner(World world, string country, PlantClosure x) => world.Companies?.Countries.GetValueOrDefault(country)?.List.FirstOrDefault(o => o.Id == x.Company);

    /// <summary>Сколько стоит выкупить компанию, долл.; null — выкупать некого.</summary>
    public static double? Price(World world, string country, PlantClosure x) => Owner(world, country, x) is { } company
        ? -CompanyDeals.Plan(world, world[country], company, CompanyControl.Buy, CompanyModel.TaxRate(world, world[country])).Money : null;

    public static bool Answer(World world, string country, int id, string choice)
    {
        if (world.PlayerCountry != country || world.RegionLife?.Countries.GetValueOrDefault(country) is not { } c || c.Closures.FirstOrDefault(x => x.Id == id) is not { } x
            || world.Data.RegionEconomy.Closures.Choices.All(o => o.Id != choice) || WhyNot(world, country, x, choice) != null)
            return false;
        if (choice == Buy && !CompanyDeals.Make(world, country, x.Company, CompanyControl.Buy))
            return false;
        Decide(world, country, c, x, choice);
        RegionActions.Changed(world, country);
        return true;
    }

    static void Decide(World world, string country, CountryRegions c, PlantClosure x, string id)
    {
        var b = world.Data.RegionTroubleBalance;
        var choice = Choice(world.Data, id);
        var before = RegionModel.Find(world, x.Region)?.Mood ?? 50;
        var memory = RegionActions.Memory(world, x.Region);
        memory.Jobs -= x.Points * choice.Jobs;
        if (choice.Mood > 0)
            memory.Goodwill = Math.Min(world.Data.RegionsBalance.GoodwillMax, memory.Goodwill + choice.Mood);
        else
            // Большой завод жалеют сильнее маленького.
            memory.Closed += -choice.Mood * Math.Clamp(x.Points / b.PointsMax + 0.4, 0.4, 1);
        if (choice.Months > 0)
            (x.Decision, x.Until, x.Cost) = (id, world.Date.AddMonths(choice.Months), x.Wages * choice.Cost);
        else
            c.Closures.Remove(x);
        Log(world, country, x, choice.Done);
        if (choice.Protest <= 0 || world.Politics?.Countries.GetValueOrDefault(country) is not { } p)
            return;
        // Злой регион выходит на улицы охотнее спокойного.
        if (!Rng(world, country, "protest:" + x.Id).Chance(choice.Protest * (1.5 - before / 100)))
            return;
        var k = p.Protests.All(o => o.Class != ClassIds.Skilled) || p.Protests.Any(o => o.Class == ClassIds.Unskilled) ? ClassIds.Skilled : ClassIds.Unskilled;
        ProtestModel.Start(world, world[country], p, k, "closure", b.ProtestStage, region: x.Region);
    }

    static void Log(World world, string country, PlantClosure x, string text)
    {
        if (world.PlayerCountry == country)
            world.Log(country, "closure", $"{world.RegionById(x.Region)!.Name}, {Kind(world.Data, x.Industry)} компании {Fmt.Quote(x.Name)}: {text}");
    }

    static DeterministicRandom Rng(World world, string country, string key) => CompanyModel.Rng(world, country, key);
}
