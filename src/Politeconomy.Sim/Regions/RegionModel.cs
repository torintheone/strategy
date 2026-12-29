using Politeconomy.Sim.Data;
using Politeconomy.Sim.Economy;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Infrastructure;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Society;

namespace Politeconomy.Sim.Regions;

/// <summary>
/// Регионы: свой доход, безработица и настроение. Экономика по-прежнему считается по стране, а здесь раскладывается по регионам: у каждого
/// свой набор отраслей, поэтому спад в металлургии виден там, где стоят комбинаты. Среднее по регионам всегда равно числу страны.
/// На страну влияют только решения игрока (<see cref="RegionActions"/>): без них мир идёт так же, как без регионов.
/// MODEL.md, «Регионы: доход, работа, настроение».
/// </summary>
public static class RegionModel
{
    public static IReadOnlyList<ISimSystem> Systems() => [new Systems.RegionSystem()];

    public static void Setup(World world)
    {
        world.RegionLife = new WorldRegions();
        foreach (var country in world.Countries)
            world.RegionLife.Countries[country.Id] = new CountryRegions { Slow = Shares(world.Economy![country.Id].Output) };
    }

    /// <summary>
    /// Сохранение прежней версии: регионы начинают жить с этого дня. Губернаторы появятся в начале месяца: загрузка не должна менять
    /// будущее партии.
    /// </summary>
    public static void Ensure(World world)
    {
        if (world.RegionLife == null)
            Setup(world);
    }

    /// <summary>Регионы, которыми управляет страна, — от самого населённого.</summary>
    public static IReadOnlyList<RegionLife> Of(World world, string country)
    {
        var life = world.RegionLife!.Life;
        if (!life.TryGetValue(country, out var list))
            life[country] = list = Compute(world, world[country]);
        return list;
    }

    /// <summary>Все регионы мира по id — для карты.</summary>
    public static IReadOnlyDictionary<string, RegionLife> All(World world) => world.RegionLife!.All ??=
        world.Countries.SelectMany(c => Of(world, c.Id)).ToDictionary(r => r.Id, StringComparer.Ordinal);

    public static RegionLife? Find(World world, string region) =>
        world.RegionById(region) is { } r ? Of(world, r.Controller).FirstOrDefault(x => x.Id == region) : null;

    internal static void Forget(World world, string? country = null)
    {
        var r = world.RegionLife!;
        r.All = null;
        if (country == null)
        {
            r.Life.Clear();
            r.Held = null;
        }
        else
            r.Life.Remove(country);
    }

    internal static void Month(World world)
    {
        var b = world.Data.RegionsBalance;
        var regions = world.RegionLife ?? throw new InvalidOperationException("Регионы не созданы: вызовите RegionModel.Setup");
        foreach (var country in world.Countries)
        {
            var slow = regions.Countries[country.Id].Slow;
            var now = Shares(world.Economy![country.Id].Output);
            for (var i = 0; i < slow.Length; i++)
                slow[i] += (now[i] - slow[i]) / b.TrendMonths;
        }
        Forget(world);
        if (world.Date.Month == 1)
            regions.Luck.Clear();
        GovernorModel.Month(world);
        ClosureModel.Month(world);
        RegionActions.Month(world);
        if (world.PlayerCountry is not { } me || world.ById(me) == null)
            return;
        RegionActions.Alert(world, me);
        if (world.Date.Month != 1)
            return;
        foreach (var r in Of(world, me))
        {
            if (!regions.History.TryGetValue(r.Id, out var years))
                regions.History[r.Id] = years = [];
            years.RemoveAll(y => y.Year == world.Date.Year);
            years.Add(new RegionYear(world.Date.Year, Math.Round(r.IncomePpp, 1), Math.Round(r.Unemployment, 2), Math.Round(r.Mood, 1)));
            if (years.Count > b.HistoryYears)
                years.RemoveAt(0);
        }
    }

    static double[] Shares(double[] output)
    {
        var sum = output.Sum();
        return sum > 0 ? output.Select(x => x / sum).ToArray() : new double[output.Length];
    }

    // --- Постоянное: доход и отрасли региона на старте

    static Dictionary<string, RegionBase> Bases(World world) => world.RegionLife!.Base ??= BuildBases(world);

    static Dictionary<string, RegionBase> BuildBases(World world)
    {
        var data = world.Data;
        var b = data.RegionsBalance;
        var file = data.RegionEconomy;
        var industries = data.Industries.Industries;
        var places = industries.Select(i => file.Industries.First(x => x.Id == i.Id)).ToArray();
        var profiles = file.Regions.ToDictionary(r => r.Id, StringComparer.Ordinal);
        var capitals = Capitals(data);
        var result = new Dictionary<string, RegionBase>(StringComparer.Ordinal);
        foreach (var group in data.Regions.Regions.GroupBy(r => r.Country))
        {
            if (world.Economy!.Countries.GetValueOrDefault(group.Key) is not { } e)
                continue;
            var regions = group.OrderBy(r => r.Id, StringComparer.Ordinal).ToList();
            var people = Math.Max(1, regions.Sum(r => (double)r.Population));
            static double Density(RegionRecord r) => Math.Log(Math.Max(0.1, r.Population / Math.Max(1.0, r.AreaKm2)));
            var mean = regions.Sum(r => Density(r) * r.Population) / people;
            var shares = Shares(e.BaseOutput);
            var known = regions.Any(r => profiles.ContainsKey(r.Id));
            var draft = new List<(RegionRecord Region, double Income, double[] Structure, double[] Quotient)>();
            foreach (var r in regions)
            {
                var urban = Math.Clamp((Density(r) - mean) / b.DensityScale, -2, 2);
                var capital = capitals.GetValueOrDefault(group.Key) == r.Id;
                var profile = profiles.GetValueOrDefault(r.Id);
                var quotient = new double[industries.Count];
                for (var i = 0; i < quotient.Length; i++)
                {
                    var place = places[i];
                    var main = profile == null ? -1 : profile.Main.ToList().IndexOf(place.Id);
                    var mining = place.Id is "oil_gas" or "coal_ores";
                    // Торговля и транспорт есть везде, поэтому даже там, где они главные, их больше не во столько же раз, сколько нефти.
                    // У известного региона случайного мало: чем он живёт, уже записано.
                    var spread = place.Spread * (profile == null ? 1 : 0.25);
                    quotient[i] = Math.Exp(place.Urban * urban + spread * Noise(r.Id, place.Id)) * (capital ? place.Capital : 1)
                                  * (main >= 0 ? Math.Pow(b.Main[Math.Min(main, b.Main.Count - 1)], Math.Min(1, place.Spread + b.MainEverywhere))
                                      // Богатые месторождения — у богатых регионов: в Тюмени нефти на жителя больше, чем в Самаре.
                                      * (mining ? Math.Pow(profile!.Income, b.MiningIncome) : 1) : known && mining ? b.NoDeposit : 1);
                }
                draft.Add((r, 0, shares, quotient));
            }
            // Средний по жителям коэффициент каждой отрасли — 1: в сумме регионы дают отрасль страны.
            for (var i = 0; i < industries.Count; i++)
            {
                var average = draft.Sum(d => d.Quotient[i] * d.Region.Population) / people;
                foreach (var d in draft)
                    d.Quotient[i] = average > 0 ? d.Quotient[i] / average : 1;
            }
            for (var k = 0; k < draft.Count; k++)
            {
                var d = draft[k];
                var structure = d.Quotient.Select((q, i) => q * shares[i]).ToArray();
                var total = structure.Sum();
                structure = total > 0 ? structure.Select(x => x / total).ToArray() : shares;
                double income;
                if (profiles.GetValueOrDefault(d.Region.Id) is { } profile)
                    income = profile.Income;
                else
                {
                    var mining = industries.Select((x, i) => x.Id is "oil_gas" or "coal_ores" ? structure[i] - shares[i] : 0).Sum();
                    income = Math.Exp(b.IncomeDensity * Math.Clamp((Density(d.Region) - mean) / b.DensityScale, -2, 2)
                        + (capitals.GetValueOrDefault(group.Key) == d.Region.Id ? b.IncomeCapital : 0)
                        + b.IncomeResource * mining + b.IncomeSpread * Noise(d.Region.Id, "income"));
                }
                draft[k] = (d.Region, income, structure, structure.Select((x, i) => shares[i] > 0 ? x / shares[i] : 1).ToArray());
            }
            var level = draft.Sum(d => d.Income * d.Region.Population) / people;
            var perHead = e.RealGdp0 / Math.Max(1, e.Population0);
            foreach (var d in draft)
                result[d.Region.Id] = new RegionBase(d.Income / level * perHead, d.Structure, d.Quotient, Noise(d.Region.Id, "jobs"),
                    profiles.GetValueOrDefault(d.Region.Id)?.Main.Select(m => industries.ToList().FindIndex(i => i.Id == m)).ToList());
        }
        return result;
    }

    static Dictionary<string, string> Capitals(GameData data)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var city in data.Cities.Cities.Where(c => c.Capital))
            map.TryAdd(city.Country, city.Region);
        return map;
    }

    /// <summary>Постоянное «нормальное» случайное число по названию: не трогает генератор партии, поэтому не меняет ход истории.</summary>
    static double Noise(string region, string what)
    {
        var sum = 0.0;
        for (var j = 0; j < 4; j++)
        {
            var h = 2166136261u;
            foreach (var ch in $"{region}|{what}|{j}")
                h = (h ^ ch) * 16777619u;
            h ^= h >> 15;
            h *= 2246822519u;
            h ^= h >> 13;
            sum += h / (double)uint.MaxValue - 0.5;
        }
        return sum * Math.Sqrt(3);
    }

    /// <summary>
    /// Насколько дела региона сейчас лучше или хуже, чем на старте (доля выпуска): от года к году плавно меняется, на старте — 0. Считается
    /// по номеру партии, региону и году, поэтому не хранится и не трогает генератор партии.
    /// </summary>
    static double Luck(World world, string region, DateOnly date)
    {
        var start = world.Data.Scenario.StartDate;
        var years = Math.Max(0, (date.DayNumber - start.DayNumber) / 365.25);
        var year = (int)years;
        var known = world.RegionLife!.Luck;
        double At(int y)
        {
            if (y == 0)
                return 0;
            if (!known.TryGetValue((region, y), out var value))
                known[(region, y)] = value = Noise(region, $"{world.Seed}/{y}");
            return value;
        }
        return world.Data.RegionsBalance.LocalSwing * (At(year) + (At(year + 1) - At(year)) * (years - year));
    }

    // --- Сейчас

    static IReadOnlyList<RegionLife> Compute(World world, Country country)
    {
        var data = world.Data;
        var b = data.RegionsBalance;
        var bases = Bases(world);
        var state = world.RegionLife!.Countries[country.Id];
        var held = world.RegionLife!.Held ??= world.Regions.ToLookup(r => r.Controller, StringComparer.Ordinal);
        var regions = held[country.Id].Where(r => r.Info.Population > 0 && bases.ContainsKey(r.Id)).ToList();
        if (regions.Count == 0)
            return [];
        var e = world.Economy![country.Id];
        var n = regions.Count;
        var people = regions.Sum(r => (double)r.Info.Population);
        var share = regions.Select(r => r.Info.Population / people).ToArray();
        var total = world.Demography![country.Id].Total;
        double Mean(double[] x) => x.Select((v, k) => v * share[k]).Sum();

        // Выпуск: с начала игры каждая отрасль выросла по-своему, и регион вырос вместе со своими.
        var shares = Shares(e.Output);
        var industries = new double[n][];
        double[] output = new double[n], growth = new double[n], trend = new double[n], sites = new double[n];
        var projects = world.Infrastructure?.Countries.GetValueOrDefault(country.Id)?.Projects.Where(p => p is { Done: true, Region: not null }).ToList() ?? [];
        for (var k = 0; k < n; k++)
        {
            var x = bases[regions[k].Id];
            var now = new double[shares.Length];
            var before = 0.0;
            for (var i = 0; i < now.Length; i++)
            {
                now[i] = e.BaseOutput[i] > 0 ? x.Structure[i] * e.Output[i] / e.BaseOutput[i] : 0;
                before += e.BaseOutput[i] > 0 && shares[i] > 0 ? now[i] * state.Slow[i] / shares[i] : 0;
            }
            var sum = Math.Max(1e-9, now.Sum());
            growth[k] = sum;
            trend[k] = before > 0 ? sum / before : 1;
            industries[k] = now.Select(v => v / sum).ToArray();
            // Местные удачи и неудачи: у каждого региона свои хорошие и плохие годы.
            var luck = Luck(world, regions[k].Id, world.Date);
            growth[k] *= Math.Exp(luck);
            trend[k] *= Math.Exp(luck - Luck(world, regions[k].Id, world.Date.AddYears(-1)));
            sites[k] = projects.Where(p => p.Region == regions[k].Id).Sum(p => p.Jobs) / Math.Max(1, share[k] * e.LaborForce);
            output[k] = x.Level * growth[k] * (1 + sites[k]) * (1 + RegionActions.IncomeGain(world, regions[k].Id));
        }
        var level = Mean(output);
        var averageGrowth = Mean(growth);
        var averageTrend = Mean(trend);
        for (var k = 0; k < n; k++)
        {
            output[k] /= level;
            growth[k] = Math.Log(growth[k] / averageGrowth);
            trend[k] = trend[k] / averageTrend - 1;
        }

        // Доход людей ровнее выпуска: пенсии, зарплаты бюджетников и помощь бедным регионам.
        var income = Incomes(output, share, RegionActions.Support(world, country.Id).Equal);
        var average = world.Society!.Countries[country.Id] is { } s ? s.Average(s.Income) : 0;

        // Безработица: бедные регионы страдают сильнее; дальше — дела местных отраслей, свои заводы и помощь.
        var u = e.Unemployment * 100;
        var jobs = income.Select((x, k) => Math.Pow(x, -b.JobsPoverty) * Math.Exp(b.JobsSpread * bases[regions[k].Id].Jobs)).ToArray();
        var scale = Mean(jobs);
        var shift = new double[n];
        for (var k = 0; k < n; k++)
            shift[k] = -b.JobsTrend * trend[k] - b.JobsGrowth * growth[k] - Math.Min(b.SiteMax, data.InfrastructureBalance.SiteJobs * 100 * sites[k])
                       - RegionActions.JobsGain(world, regions[k].Id);
        var averageShift = Mean(shift);
        for (var k = 0; k < n; k++)
            jobs[k] = Math.Clamp(u * jobs[k] / scale + shift[k] - averageShift, u * b.JobsMin, Math.Min(90, u * b.JobsMax));
        var fix = u / Math.Max(1e-9, Mean(jobs));
        for (var k = 0; k < n; k++)
            jobs[k] *= fix;

        // Настроение: причины складываются, а их среднее по стране вычитается, чтобы регионы в среднем давали настроение страны.
        var politics = world.Politics?.Countries.GetValueOrDefault(country.Id);
        var ruling = politics?.Parties.Where(p => p.Ruling).Select(p => p.Id).ToHashSet(StringComparer.Ordinal) ?? [];
        var votes = politics?.Elections.LastOrDefault()?.Regions;
        var causes = new (string Label, double[] Value)[]
        {
            ("Доход, если сравнить со страной", new double[n]), ("Работа", new double[n]), ("Дела местных предприятий", new double[n]),
            ("Грязные и опасные объекты рядом", new double[n]), ("Помощь и внимание власти", new double[n]), ("Партия, за которую здесь голосовали", new double[n]),
            ("Рядом идёт война", new double[n]), ("Губернатор", new double[n]),
            ("Закрылся завод", new double[n]), ("Протесты на улицах", new double[n]),
        };
        double Limit(double x) => Math.Clamp(x, -b.MoodMax, b.MoodMax);
        for (var k = 0; k < n; k++)
        {
            var id = regions[k].Id;
            causes[0].Value[k] = Limit(b.MoodIncome * Math.Log(income[k]));
            causes[1].Value[k] = Limit(-b.MoodJobs * (jobs[k] - u));
            causes[2].Value[k] = Limit(b.MoodTrend * trend[k]);
            causes[3].Value[k] = -Math.Min(b.MoodMax, b.MoodHarm * projects.Where(p => p.Region == id).Sum(p => SiteModel.HarmOf(world, p)));
            causes[4].Value[k] = RegionActions.Goodwill(world, id);
            causes[5].Value[k] = votes != null && ruling.Count > 0 && votes.TryGetValue(id, out var winner) ? ruling.Contains(winner) ? b.MoodVote : -b.MoodVote : 0;
            causes[6].Value[k] = world.War?.Wars.Any(w => w.Front.GetValueOrDefault(id) > 0) == true ? -b.MoodWar : 0;
            causes[7].Value[k] = GovernorModel.Mood(world, id);
            causes[8].Value[k] = RegionActions.Closed(world, id);
            causes[9].Value[k] = Limit(Politics.ProtestPlaces.Mood(world, country.Id, id));
        }
        var national = country.Stat("satisfaction") is var m && double.IsFinite(m) ? m : 50;
        var common = national - causes.Sum(c => Mean(c.Value));

        var result = new List<RegionLife>(n);
        for (var k = 0; k < n; k++)
        {
            var x = bases[regions[k].Id];
            var factors = new List<StatFactor>(causes.Length + 1) { new("Настроение по всей стране", common, "number0") };
            foreach (var (label, value) in causes)
                if (Math.Abs(value[k]) >= 0.5)
                    factors.Add(new StatFactor(label, value[k], "number1_signed"));
            var mix = industries[k];
            var knownFor = x.Main?.Take(3).ToList() ?? Enumerable.Range(0, mix.Length).Where(i => mix[i] >= 0.025 && x.Quotient[i] >= 1.3)
                .OrderByDescending(i => mix[i] * Math.Min(5, x.Quotient[i])).Take(3).ToList();
            result.Add(new RegionLife(regions[k].Id, country.Id, share[k] * total, share[k], output[k], income[k], average * income[k], jobs[k],
                Math.Clamp(common + causes.Sum(c => c.Value[k]), 0, 100), trend[k], mix, knownFor, factors));
        }
        return result.OrderByDescending(r => r.Share).ThenBy(r => r.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>Доход людей по регионам: выпуск на жителя в степени equal, среднее по стране — 1.</summary>
    internal static double[] Incomes(IReadOnlyList<double> output, IReadOnlyList<double> share, double equal)
    {
        var raw = output.Select(x => Math.Pow(Math.Max(1e-6, x), equal)).ToArray();
        var mean = raw.Select((x, k) => x * share[k]).Sum();
        return raw.Select(x => x / mean).ToArray();
    }
}
