using Politeconomy.Sim.Data;
using Politeconomy.Sim.Diplomacy;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Society;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Regions;

/// <summary>
/// Решения игрока (и правительства страны под управлением ИИ в его ход) о регионах: поездка, помощь на срок (рабочие места, дороги, школы, выплаты) и правило, сколько богатые регионы
/// отдают бедным. Помощь стоит денег бюджета и действует на страну в меру того, сколько людей живёт в регионе.
/// </summary>
public static class RegionActions
{
    public const string UsualSupport = "usual";

    public static RegionSupportRecord Support(World world, string country)
    {
        var id = world.RegionLife!.Countries[country].Support ?? UsualSupport;
        return world.Data.RegionEconomy.Support.First(s => s.Id == id);
    }

    static RegionProgramRecord Record(World world, RegionProgram p) => world.Data.RegionEconomy.Programs.First(x => x.Id == p.Program);

    static IEnumerable<(RegionProgram Program, RegionProgramRecord Record)> Running(World world, string region) =>
        world.RegionById(region) is { } r
            ? world.RegionLife!.Countries[r.Controller].Programs.Where(p => p.Region == region).Select(p => (p, Record(world, p)))
            : [];

    internal static double IncomeGain(World world, string region) =>
        (world.RegionLife!.Memory.GetValueOrDefault(region)?.Income ?? 0) + Running(world, region).Sum(p => p.Record.Income * p.Program.Weight * p.Program.Progress(world.Date)) * GovernorModel.Quality(world, region);

    internal static double JobsGain(World world, string region) =>
        (world.RegionLife!.Memory.GetValueOrDefault(region)?.Jobs ?? 0) + Running(world, region).Sum(p => p.Record.Unemployment * p.Program.Progress(world.Date)) * GovernorModel.Quality(world, region);

    internal static double Goodwill(World world, string region) => Math.Min(world.Data.RegionsBalance.GoodwillMax,
        (world.RegionLife!.Memory.GetValueOrDefault(region)?.Goodwill ?? 0) + Running(world, region).Sum(p => p.Record.Mood));

    internal static double Closed(World world, string region) =>
        -Math.Min(world.Data.RegionsBalance.MoodMax, world.RegionLife!.Memory.GetValueOrDefault(region)?.Closed ?? 0);

    internal static RegionMemory Memory(World world, string region)
    {
        var all = world.RegionLife!.Memory;
        return all.TryGetValue(region, out var m) ? m : all[region] = new RegionMemory();
    }

    // --- Что можно

    /// <summary>Цена помощи: % ВВП страны в год.</summary>
    public static double Cost(RegionLife region, RegionProgramRecord program) => program.Cost * region.Share * region.Output * 100;

    /// <summary>Почему помощь сейчас начать нельзя; null — можно.</summary>
    public static string? WhyNoProgram(World world, string country, string region, string program) =>
        WhyNoProgram(world.Data, world.RegionLife!.Countries[country].Programs, region, program) ?? Free(world, country, region);

    internal static string? WhyNoProgram(GameData data, IReadOnlyList<RegionProgram> programs, string region, string program)
    {
        if (programs.FirstOrDefault(p => p.Region == region && p.Program == program) is { } same)
            return $"Уже идёт до {Fmt.Date(same.Ends)}.";
        return programs.Count >= data.RegionsBalance.ProgramLimit
            ? $"Уже идёт {Fmt.Plural(programs.Count, "программа", "программы", "программ")}: больше чиновникам не по силам." : null;
    }

    public static string? WhyNoVisit(World world, string country, string? region)
    {
        var next = world.RegionLife!.Countries[country].Visited?.AddMonths(world.Data.RegionsBalance.VisitMonths);
        return next > world.Date ? $"Следующая поездка — с {Fmt.Date(next.Value)}." : region == null ? null : Free(world, country, region);
    }

    public static string? WhyNoSupport(World world, string country)
    {
        var next = world.RegionLife!.Countries[country].SupportChanged?.AddMonths(world.Data.RegionsBalance.SupportMonths);
        return next > world.Date ? $"Правила меняют не чаще раза в год: можно с {Fmt.Date(next.Value)}." : null;
    }

    static string? Free(World world, string country, string region) =>
        world.RegionById(region) is { } r && r.Owner == country && r.Controller == country ? null : "Этот регион вам не подчиняется.";

    // --- Решения

    public static bool Visit(World world, string country, string region)
    {
        if (world.PlayerCountry != country || world.RegionLife == null || WhyNoVisit(world, country, region) != null)
            return false;
        world.RegionLife.Countries[country].Visited = world.Date;
        var memory = Memory(world, region);
        memory.Goodwill = Math.Min(world.Data.RegionsBalance.GoodwillMax, memory.Goodwill + world.Data.RegionsBalance.VisitMood);
        ProtestPlaces.Ease(world, country, region, world.Data.RegionTroubleBalance.VisitCalm);
        GovernorModel.Visited(world, country, region);
        world.Log(country, "region", $"Поездка в регион: {world.RegionById(region)!.Name}. Вы выслушали жителей, настроение там стало лучше.", News.NewsModel.None);
        Changed(world, country);
        return true;
    }

    public static bool Help(World world, string country, string region, string program)
    {
        if (!DiplomacyModel.Acts(world, country) || world.RegionLife == null || world.Data.RegionEconomy.Programs.FirstOrDefault(p => p.Id == program) is not { } record
            || WhyNoProgram(world, country, region, program) != null || RegionModel.Find(world, region) is not { } life)
            return false;
        var b = world.Data.RegionsBalance;
        var weight = Math.Clamp(1 - (world.RegionLife.Memory.GetValueOrDefault(region)?.Income ?? 0) / b.IncomeMax, 0, 1);
        var cost = Cost(life, record);
        world.RegionLife.Countries[country].Programs.Add(new RegionProgram(region, program, world.Date, world.Date.AddMonths(record.Months), cost, weight));
        DiplomacyModel.Announce(world, country, "region", $"{world.RegionById(region)!.Name}: началась программа {Fmt.Quote(record.Name)} на {Fmt.Plural(record.Months, "месяц", "месяца", "месяцев")}, {Fmt.Number(cost, 3)}% ВВП в год.", News.NewsModel.None);
        ProtestPlaces.Ease(world, country, region, world.Data.RegionTroubleBalance.HelpCalm);
        GovernorModel.Helped(world, country, region, program);
        Changed(world, country);
        return true;
    }

    /// <summary>Свернуть помощь раньше срока: деньги возвращаются в бюджет, сделанное остаётся, а жители обижаются.</summary>
    public static bool Stop(World world, string country, string region, string program)
    {
        if (world.PlayerCountry != country || world.RegionLife?.Countries[country] is not { } c || c.Programs.FirstOrDefault(p => p.Region == region && p.Program == program) is not { } running)
            return false;
        Finish(world, c, running);
        Memory(world, region).Goodwill -= Record(world, running).Mood;
        GovernorModel.Stopped(world, country, region);
        world.Log(country, "region", $"{world.RegionById(region)!.Name}: программа {Fmt.Quote(Record(world, running).Name)} свёрнута раньше срока. Жители недовольны.", News.NewsModel.None);
        Changed(world, country);
        return true;
    }

    public static bool SetSupport(World world, string country, string support)
    {
        if (world.PlayerCountry != country || world.RegionLife?.Countries[country] is not { } c || world.Data.RegionEconomy.Support.FirstOrDefault(s => s.Id == support) is not { } record
            || (c.Support ?? UsualSupport) == support || WhyNoSupport(world, country) != null)
            return false;
        (c.Support, c.SupportChanged) = (support, world.Date);
        world.Log(country, "region", $"Новое правило для регионов: {Fmt.Quote(record.Name)}. {record.Text}.", News.NewsModel.None);
        Changed(world, country);
        return true;
    }

    // --- Каждый месяц

    internal static void Month(World world)
    {
        var b = world.Data.RegionsBalance;
        var regions = world.RegionLife!;
        foreach (var m in regions.Memory.Values)
        {
            m.Goodwill = Math.Abs(m.Goodwill * b.GoodwillDecay) < 0.05 ? 0 : m.Goodwill * b.GoodwillDecay;
            m.Closed = m.Closed * b.GoodwillDecay < 0.05 ? 0 : m.Closed * b.GoodwillDecay;
            m.Jobs = Math.Abs(m.Jobs * b.JobsDecay) < 0.005 ? 0 : m.Jobs * b.JobsDecay;
        }
        var touched = regions.Memory.Keys.Select(r => world.RegionById(r)?.Controller).ToHashSet();
        foreach (var (country, c) in regions.Countries)
        {
            if (c.Programs.Count == 0 && c.Support == null && c.Effects.Count == 0 && c.Governors.Count == 0 && c.Closures.Count == 0 && !touched.Contains(country))
                continue;
            foreach (var p in c.Programs.ToList())
            {
                if (world.RegionById(p.Region) is not { } r || r.Controller != country)
                    c.Programs.Remove(p);
                else if (world.Date >= p.Ends)
                {
                    Finish(world, c, p);
                    if (world.PlayerCountry == country)
                        world.Log(country, "region", $"{r.Name}: программа {Fmt.Quote(Record(world, p).Name)} закончилась.", News.NewsModel.None);
                }
            }
            Effects(world, country, c);
        }
    }

    static void Finish(World world, CountryRegions c, RegionProgram p)
    {
        var record = Record(world, p);
        var part = p.Progress(world.Date) * record.Keep * GovernorModel.Quality(world, p.Region);
        var memory = Memory(world, p.Region);
        memory.Income = Math.Min(world.Data.RegionsBalance.IncomeMax, memory.Income + record.Income * p.Weight * part);
        memory.Jobs += record.Unemployment * part;
        memory.Goodwill += record.Mood * part;
        c.Programs.Remove(p);
    }

    internal static void Changed(World world, string country)
    {
        RegionModel.Forget(world, country);
        Effects(world, country, world.RegionLife!.Countries[country]);
    }

    /// <summary>Поправки к модели страны: цена, рабочие места, рост и настроение — по доле жителей или выпуска региона.</summary>
    static void Effects(World world, string country, CountryRegions c)
    {
        var data = world.Data;
        var b = data.RegionsBalance;
        var fx = c.Effects;
        fx.Clear();
        void Add(string key, double value)
        {
            if (value != 0)
                fx[key] = fx.GetValueOrDefault(key) + value;
        }
        var list = RegionModel.Of(world, country);
        foreach (var p in c.Programs)
        {
            var record = Record(world, p);
            Add("spending." + record.Item, p.Cost);
            if (list.FirstOrDefault(r => r.Id == p.Region) is { } region)
                Add("potential_growth", b.GrowthShare * region.Share * region.Output * record.Income * p.Weight * GovernorModel.Quality(world, p.Region) * 100 * 12 / record.Months);
        }
        foreach (var x in c.Closures)
            Add("spending.industry", x.Cost);
        var support = Support(world, country);
        Add("spending.social", support.Cost);
        Add("potential_growth", support.Growth);
        Add("natural_unemployment", -list.Sum(r => r.Share * JobsGain(world, r.Id)));

        // Чем ровнее доходы регионов, тем спокойнее страна: бедные радуются прибавке сильнее, чем богатые жалеют о потере.
        double Level(double equal)
        {
            var incomes = RegionModel.Incomes(list.Select(r => r.Output).ToList(), list.Select(r => r.Share).ToList(), equal);
            return list.Select((r, k) => r.Share * b.MoodIncome * Math.Log(incomes[k])).Sum();
        }
        var usual = data.RegionEconomy.Support.First(s => s.Id == UsualSupport);
        var mood = list.Sum(r => r.Share * (Goodwill(world, r.Id) + Closed(world, r.Id))) + (support.Id == UsualSupport ? 0 : Level(support.Equal) - Level(usual.Equal))
                   + GovernorModel.NationalShift(world, country, list);
        c.Mood = mood == 0 ? [] : Enumerable.Repeat(mood, ClassIds.Count).ToArray();
    }

    /// <summary>Предупредить о регионе, где настроение упало ниже опасного; не больше одного в месяц, о каждом — один раз, пока не станет лучше.</summary>
    internal static void Alert(World world, string country)
    {
        var b = world.Data.RegionsBalance;
        var memory = world.RegionLife!.Memory;
        var list = RegionModel.Of(world, country);
        foreach (var r in list.Where(r => r.Mood > b.AlertReset))
            if (memory.GetValueOrDefault(r.Id) is { Alerted: true } m)
                m.Alerted = false;
        if (list.Count < 2 || list.Where(r => r.Mood < b.AlertBelow && memory.GetValueOrDefault(r.Id)?.Alerted != true).MinBy(r => r.Mood) is not { } worst)
            return;
        Memory(world, worst.Id).Alerted = true;
        var why = worst.Factors.Skip(1).Where(f => f.Value < 0).MinBy(f => f.Value);
        world.Log(country, "region", $"{world.RegionById(worst.Id)!.Name}: люди злы на власть.{(why == null ? "" : $" Главная причина — {char.ToLowerInvariant(why.Label[0])}{why.Label[1..]}.")}", News.NewsModel.None);
    }
}
