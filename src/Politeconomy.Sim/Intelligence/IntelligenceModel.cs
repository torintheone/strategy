using Politeconomy.Sim.Data;
using Politeconomy.Sim.Diplomacy;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Intelligence;

/// <summary>
/// Разведка: у каждой страны есть служба (сила = деньги × технологии × талант директора), контрразведка и агентурные
/// сети в приоритетных странах. Сети растут месяцами, чужая контрразведка их раскрывает. Случайность — от своего
/// генератора по стране, цели и дате: общий генератор мира не трогается, и мир, где игрок разведкой не занимается, живёт
/// как без неё. Операции игрока — <see cref="IntelligenceOps"/>, тайные операции всех стран — <see cref="CovertOps"/>. MODEL.md, «Разведка».
/// </summary>
public static class IntelligenceModel
{
    public const string Agents = "agents", Balanced = "balanced", Counter = "counter";
    public static readonly IReadOnlyList<string> Focuses = [Agents, Balanced, Counter];
    public const string DirectorPost = "intelligence";
    /// <summary>Показатель «наша сеть в стране» — для карты и досье.</summary>
    public const string NetworkStat = "spy_network";

    public static IReadOnlyList<ISimSystem> Systems() => [new Systems.IntelligenceSystem()];

    public static void Setup(World world)
    {
        world.Intelligence = new WorldIntelligence();
        Ensure(world);
    }

    /// <summary>Создать разведку стран, у которых её нет (новая партия, старое сохранение): сила, приоритеты и сети, выросшие до старта.</summary>
    public static void Ensure(World world)
    {
        var w = world.Intelligence ??= new WorldIntelligence();
        var fresh = world.Countries.Where(c => !w.Countries.ContainsKey(c.Id)).ToList();
        if (fresh.Count == 0)
            return;
        var b = world.Data.IntelligenceBalance;
        foreach (var country in fresh)
        {
            var c = new CountryIntelligence();
            w.Countries[country.Id] = c;
            c.Service = Service(world, country, c);
            c.Counter = CounterTarget(world, country, c);
        }
        var borders = Borders(world);
        foreach (var country in fresh)
        {
            var c = w[country.Id];
            c.Targets = Priorities(world, country, c, borders);
            foreach (var target in c.Targets)
            {
                var start = b.Start * c.Service / 50 * (0.6 + 0.8 * Rng(world, country.Id, target, "start").NextDouble())
                            * (1 - b.CounterSlow * w[target].Counter / 100);
                c.Networks[target] = Math.Clamp(start, 1, 60);
            }
        }
        Publish(world);
    }

    /// <summary>Свой генератор на каждое решение: seed, дата, страна, цель и вид броска.</summary>
    public static DeterministicRandom Rng(World world, string country, string target, string kind)
    {
        var h = 14695981039346656037UL;
        foreach (var ch in $"{country}:{target}:{kind}:{world.Date.DayNumber}")
            h = (h ^ ch) * 1099511628211UL;
        return new DeterministicRandom(world.Seed ^ h);
    }

    static double Stat(Country country, string id, double fallback) => country.Stat(id) is var v && double.IsFinite(v) ? v : fallback;

    /// <summary>Бюджет службы, долл. в год.</summary>
    public static double Budget(World world, Country country, CountryIntelligence c)
    {
        var b = world.Data.IntelligenceBalance;
        return Math.Max(0, Stat(country, "gdp_usd", 0)) * b.BudgetShare / 100 * b.Funding[c.Funding];
    }

    /// <summary>Сила службы 0–100: деньги (по логарифму), технологии, талант директора.</summary>
    public static double Service(World world, Country country, CountryIntelligence c)
    {
        var b = world.Data.IntelligenceBalance;
        var money = Math.Clamp(Math.Log(Math.Max(1, Budget(world, country, c)) / b.BudgetLow) / Math.Log(b.BudgetHigh / b.BudgetLow), 0, 1);
        var tech = Math.Clamp(Stat(country, "technology_level_pct", 50) / 100, 0, 1);
        var director = world.Government?.Countries.GetValueOrDefault(country.Id)?.Minister(DirectorPost)?.Competence ?? 50;
        return Math.Clamp(100 * money * (b.TechBase + (1 - b.TechBase) * tech) * (1 + b.Director * (director - 50) / 50), 3, 100);
    }

    static double CounterTarget(World world, Country country, CountryIntelligence c)
    {
        var b = world.Data.IntelligenceBalance;
        return Math.Clamp(c.Service * b.FocusCounter[FocusIndex(c)]
                   + country.Regime switch { Regime.Authoritarian => b.CounterAuthoritarian, Regime.Hybrid => b.CounterHybrid, _ => 0 }
                          + Laws.LawModel.Effect(world, country.Id, "counterintelligence"), 3, 100);
    }

    static int FocusIndex(CountryIntelligence c) => c.Focus switch { Agents => 0, Counter => 2, _ => 1 };

    /// <summary>Сколько приоритетных стран тянет служба: одна и ещё по одной с каждого порога силы.</summary>
    public static int Slots(World world, CountryIntelligence c) => 1 + world.Data.IntelligenceBalance.SlotService.Count(s => c.Service >= s);

    /// <summary>Пары стран, чьи земли соприкасаются (по нынешнему контролю).</summary>
    public static HashSet<(string, string)> Borders(World world)
    {
        var pairs = new HashSet<(string, string)>();
        if (world.War is not { } w)
            return pairs;
        foreach (var r in world.Regions)
            foreach (var (n, _) in w.Map.Neighbors(r.Id))
                if (world.RegionById(n)?.Controller is { } other && other != r.Controller)
                    pairs.Add((r.Controller, other));
        return pairs;
    }

    /// <summary>Приоритеты ИИ: недруги, державы и соседи (слабая служба — только соседи и недруги); союзники и друзья сами опускаются вниз хорошими отношениями.</summary>
    static List<string> Priorities(World world, Country country, CountryIntelligence c, HashSet<(string, string)> borders)
    {
        var b = world.Data.IntelligenceBalance;
        return world.Countries.Where(o => o.Id != country.Id)
            .Select(o => (o.Id, Relations: DiplomacyModel.Relations(world, country.Id, o.Id), Border: borders.Contains((country.Id, o.Id)), Power: Stat(o, "power_index", 0)))
            .Where(x => x.Border || x.Relations < -b.AiHostile || c.Service >= b.AiGlobal)
            .Select(x => (x.Id, Value: -x.Relations + b.AiPower * x.Power + (x.Border ? b.AiBorder : 0)))
            .Where(x => x.Value >= b.AiMin)
            .OrderByDescending(x => x.Value).ThenBy(x => x.Id, StringComparer.Ordinal)
            .Take(Slots(world, c)).Select(x => x.Id).ToList();
    }

    /// <summary>На сколько сеть в стране target вырастет за месяц, если она в приоритете.</summary>
    public static double Growth(World world, string country, string target, bool border)
    {
        var b = world.Data.IntelligenceBalance;
        var c = world.Intelligence![country];
        var t = world[target];
        var near = border ? b.Border : t.Info.Subregion == world[country].Info.Subregion ? b.Subregion : 1;
        var open = b.OpenBase + b.OpenScale * Math.Clamp(Stat(t, "democracy_index", 50) / 100, 0, 1);
        var priorities = Math.Max(1, c.Targets.Contains(target) ? c.Targets.Count : c.Targets.Count + 1);
        return b.Grow * c.Service / 50 * Math.Sqrt(b.Funding[c.Funding]) * b.FocusNetworks[FocusIndex(c)] * 2 / (1 + priorities)
               * open * near * (1 - b.CounterSlow * world.Intelligence[target].Counter / 100) * (1 - c.Network(target) / 100);
    }

    public static void Month(World world)
    {
        Ensure(world);
        var w = world.Intelligence!;
        var b = world.Data.IntelligenceBalance;
        var borders = Borders(world);
        foreach (var country in world.Countries)
        {
            var c = w[country.Id];
            if (country.Id != world.PlayerCountry)
            {
                // Правительство ИИ ведёт службу как обычно; решения прежнего игрока не остаются навсегда.
                (c.Funding, c.Focus) = (1, Balanced);
                c.Operations.RemoveAll(o => !CovertOps.IsCovert(o));
                CovertAi.Consider(world, country.Id);
            }
            c.Service = Service(world, country, c);
            c.Counter += (CounterTarget(world, country, c) - c.Counter) * b.CounterSpeed;
            if (country.Id != world.PlayerCountry && world.Date.Month == 1)
                c.Targets = Priorities(world, country, c, borders);
            else if (c.Targets.Count > Slots(world, c))
                c.Targets.RemoveRange(Slots(world, c), c.Targets.Count - Slots(world, c));
            Apply(world, country.Id);
        }
        foreach (var country in world.Countries)
            Networks(world, country.Id, borders);
        ReportCaught(world);
        IntelligenceOps.Month(world);
        CovertEffects.Month(world);
        Publish(world);
    }

    /// <summary>Сети страны: в приоритетных растут, в остальных тают; контрразведка цели может раскрыть часть агентов.</summary>
    static void Networks(World world, string country, HashSet<(string, string)> borders)
    {
        var w = world.Intelligence!;
        var b = world.Data.IntelligenceBalance;
        var c = w[country];
        foreach (var target in c.Networks.Keys.Union(c.Targets).Order(StringComparer.Ordinal).ToList())
        {
            var size = c.Network(target);
            size += c.Targets.Contains(target) ? Growth(world, country, target, borders.Contains((country, target))) : -b.Decay * size;
            if (size >= b.CatchMin && Rng(world, country, target, "catch").Chance(b.Catch * w[target].Counter / 100 * (0.3 + size / 100)))
            {
                size *= 1 - b.CatchLoss;
                w[target].Caught.Add(new CaughtSpies(world.Date, country));
                if (country == world.PlayerCountry)
                    world.Log(country, "intelligence", $"Контрразведка страны «{world[target].Name}» раскрыла часть наших агентов: сеть там теперь {Text.Fmt.Number(size, 0)} из 100.",
                        News.NewsModel.None);
            }
            if (size < 1 && !c.Targets.Contains(target))
                c.Networks.Remove(target);
            else
                c.Networks[target] = Math.Clamp(size, 0, 100);
        }
    }

    /// <summary>Игроку — одна запись в месяц о раскрытых у него агентах; старые записи (больше двух лет) забываются.</summary>
    static void ReportCaught(World world)
    {
        foreach (var (id, c) in world.Intelligence!.Countries)
        {
            c.Caught.RemoveAll(x => x.Date.AddYears(2) <= world.Date);
            if (id != world.PlayerCountry)
                continue;
            var now = c.Caught.Where(x => x.Date == world.Date).Select(x => world[x.Country].Name).ToList();
            if (now.Count > 0)
                world.Log(id, "intelligence", $"Контрразведка раскрыла чужих агентов: {string.Join(", ", now)}.", "spy_caught");
        }
    }

    /// <summary>Поправки к модели: деньги сверх обычного бюджета службы (или экономия) — в статье «Полиция и безопасность».</summary>
    public static void Apply(World world, string country)
    {
        var b = world.Data.IntelligenceBalance;
        var c = world.Intelligence![country];
        c.Effects.Clear();
        if (c.Funding != 1)
            c.Effects["spending.police"] = b.BudgetShare * (b.Funding[c.Funding] - 1);
    }

    /// <summary>Показатель «наша агентурная сеть» у каждой страны — для карты и досье; без игрока его нет.</summary>
    public static void Publish(World world)
    {
        var mine = world.PlayerCountry is { } me ? world.Intelligence?.Countries.GetValueOrDefault(me) : null;
        foreach (var country in world.Countries)
            if (mine == null || country.Id == world.PlayerCountry)
                country.Stats.Remove(NetworkStat);
            else
                country.Stats[NetworkStat] = new StatValue(mine.Network(country.Id), world.Date.Year, StatSources.Model);
    }

    /// <summary>Сколько чужих агентов работает у нас, 0–100: сети всех стран вместе, каждая следующая добавляет всё меньше.</summary>
    public static double ForeignAgents(World world, string country) =>
        100 * (1 - world.Intelligence!.Countries.Where(x => x.Key != country).Aggregate(1.0, (rest, x) => rest * (1 - x.Value.Network(country) / 200)));

    // --- Решения игрока ---

    static CountryIntelligence? Mine(World world, string country) =>
        world.PlayerCountry == country ? world.Intelligence?.Countries.GetValueOrDefault(country) : null;

    public static bool SetFunding(World world, string country, int level)
    {
        if (Mine(world, country) is not { } c || level < 0 || level >= world.Data.IntelligenceBalance.Funding.Count)
            return false;
        c.Funding = level;
        Apply(world, country);
        c.Service = Service(world, world[country], c);
        return true;
    }

    public static bool SetFocus(World world, string country, string focus)
    {
        if (Mine(world, country) is not { } c || !Focuses.Contains(focus))
            return false;
        c.Focus = focus;
        return true;
    }

    /// <summary>Сделать страну приоритетной (служба начнёт растить там сеть) или снять приоритет.</summary>
    public static bool SetPriority(World world, string country, string target, bool on)
    {
        if (Mine(world, country) is not { } c || target == country || world.ById(target) is null || c.Targets.Contains(target) == on)
            return false;
        if (!on)
            return c.Targets.Remove(target);
        if (c.Targets.Count >= Slots(world, c))
            return false;
        c.Targets.Add(target);
        return true;
    }
}
