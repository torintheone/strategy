using Politeconomy.Sim.Data;
using Politeconomy.Sim.Government;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Regions;

/// <summary>
/// Губернаторы страны игрока: кто управляет регионом, насколько верен, чего просит. От способностей и честности зависит, сколько помощи
/// дойдёт до людей, от популярности — настроение региона; неверный выступает против вас. Случайность своя, генератор партии не трогается.
/// Решения игрока — <see cref="GovernorActions"/>. MODEL.md, «Губернаторы».
/// </summary>
public static class GovernorModel
{
    /// <summary>Номера персонажей-губернаторов начинаются отсюда: они не пересекаются с политиками и командующими.</summary>
    public const int IdBase = 2_000_000;

    public static Governor? Of(World world, string region) =>
        world.PlayerCountry is { } me && world.RegionLife?.Countries.GetValueOrDefault(me)?.Governors is { Count: > 0 } all ? all.GetValueOrDefault(region) : null;

    /// <summary>Выбирают ли губернаторов жители (закон «Местная власть»).</summary>
    public static bool Elected(World world, string country)
    {
        if (world.Laws?.Countries.GetValueOrDefault(country)?.Current.GetValueOrDefault("local_government") is { } variant)
            return variant != "appointed";
        return world.Data.Laws.Laws.FirstOrDefault(l => l.Id == "local_government") is { } law && Laws.LawModel.StartVariant(law, world[country]) != "appointed";
    }

    /// <summary>Своя случайность на каждый случай: seed, регион, день и повод.</summary>
    internal static DeterministicRandom Rng(World world, string region, string kind)
    {
        var h = 14695981039346656037UL;
        foreach (var ch in $"{region}:{kind}:{world.Date.DayNumber}")
            h = (h ^ ch) * 1099511628211UL;
        return new DeterministicRandom(world.Seed ^ h);
    }

    // --- Кто управляет

    /// <summary>У каждого своего региона страны игрока есть губернатор; у страны из одного региона их нет.</summary>
    public static void Ensure(World world)
    {
        if (world.PlayerCountry is not { } me || world.ById(me) == null || world.RegionLife?.Countries.GetValueOrDefault(me) is not { } c)
            return;
        var own = world.Regions.Where(r => r.Owner == me && r.Controller == me && r.Info.Population > 0).Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
        if (own.Count < 2)
            own.Clear();
        var fresh = c.Governors.Count == 0;
        foreach (var gone in c.Governors.Keys.Where(r => !own.Contains(r)).ToList())
            c.Governors.Remove(gone);
        foreach (var region in own.Order(StringComparer.Ordinal))
            if (!c.Governors.ContainsKey(region))
            {
                var g = new Governor { Person = Create(world, me, region, "start") };
                // На старте губернаторы на посту не первый день.
                g.Person.Since = world.Date.AddMonths(-Rng(world, region, "since").Next(2, world.Data.GovernorsBalance.TermMonths));
                c.Governors[region] = g;
            }
        SetTerms(world, me, c);
        RegionModel.Forget(world, me);
        if (fresh)
            c.GovernorBase = NationalMood(world, RegionModel.Of(world, me));
    }

    /// <summary>Закон сменился: у выборных появляется срок, у назначенных он исчезает.</summary>
    static void SetTerms(World world, string country, CountryRegions c)
    {
        var elected = Elected(world, country);
        foreach (var (region, g) in c.Governors)
            if (!elected)
                (g.Election, g.Backing) = (null, 0);
            else
                g.Election ??= world.Date.AddMonths(Rng(world, region, "term").Next(3, world.Data.GovernorsBalance.TermMonths + 1));
    }

    /// <summary>Новый человек для региона: из правящей партии, если назначает столица, или из победившей здесь, если выбирают жители.</summary>
    internal static Character Create(World world, string country, string region, string kind)
    {
        var b = world.Data.GovernorsBalance;
        var r = Rng(world, region, kind);
        var person = CharacterFactory.Create(world, world[country], null, leader: false, r, IdBase + world.RegionLife!.NextGovernor++);
        var politics = world.Politics?.Countries.GetValueOrDefault(country);
        if (politics is { Parties.Count: > 0 } && r.Chance(b.PartyChance))
        {
            var winner = Elected(world, country) ? politics.Party(politics.Elections.LastOrDefault()?.Regions.GetValueOrDefault(region)) : null;
            person.Party = (winner ?? PoliticsModel.HeadParty(world, country))?.Id;
        }
        person.Loyalty = Math.Clamp(Anchor(world, country, person) + r.NextGaussian() * b.LoyaltySpread, b.RebelReset, 95);
        return person;
    }

    /// <summary>К чему тянется верность: своя ли партия у власти и как люди относятся к вам.</summary>
    internal static double Anchor(World world, string country, Character person)
    {
        var b = world.Data.GovernorsBalance;
        var approval = world[country].Stat("approval_pct") is var a && double.IsFinite(a) ? a : 50;
        var party = world.Politics?.Countries.GetValueOrDefault(country)?.Party(person.Party);
        return Math.Clamp(b.LoyaltyBase + (party == null ? 0 : party.Ruling ? b.PartyRuling : b.PartyOther) + b.LoyaltyApproval * (approval - 50), 5, 95);
    }

    // --- На что влияет

    /// <summary>Какая часть помощи региону доходит до людей; 1 — обычная.</summary>
    public static double Quality(World world, string region) => Of(world, region) is { } g ? Quality(world.Data.GovernorsBalance, g.Person, g.Rebel) : 1;

    internal static double Quality(GovernorsBalance b, Character p, bool rebel) => Math.Clamp(
        (1 + b.QualitySkill * (p.Competence - 50) / 50 - b.QualityHonest * (p.Corruption - 50) / 50) * (rebel ? b.QualityRebel : 1), b.QualityMin, b.QualityMax);

    /// <summary>Настроение региона от губернатора, пункты.</summary>
    internal static double Mood(World world, string region)
    {
        var b = world.Data.GovernorsBalance;
        return Of(world, region) is { } g ? b.Mood * (g.Person.Popularity - 50) / 50 - (g.Rebel ? b.RebelMood : 0) : 0;
    }

    /// <summary>Сдвиг настроения страны: сколько губернаторы прибавили или убавили с начала вашего правления.</summary>
    internal static double NationalShift(World world, string country, IReadOnlyList<RegionLife> regions) =>
        world.PlayerCountry == country ? NationalMood(world, regions) - world.RegionLife!.Countries[country].GovernorBase : 0;

    static double NationalMood(World world, IReadOnlyList<RegionLife> regions) =>
        regions.Sum(r => r.Share * Mood(world, r.Id));

    // --- Каждый месяц

    internal static void Month(World world)
    {
        if (world.PlayerCountry is not { } me || world.ById(me) == null || world.RegionLife?.Countries.GetValueOrDefault(me) is not { } c)
            return;
        Ensure(world);
        var b = world.Data.GovernorsBalance;
        foreach (var life in RegionModel.Of(world, me))
        {
            if (!c.Governors.TryGetValue(life.Id, out var g))
                continue;
            var p = g.Person;
            p.Loyalty = Math.Clamp(p.Loyalty + b.LoyaltySpeed * (Anchor(world, me, p) - p.Loyalty), 1, 99);
            p.Popularity = Math.Clamp(p.Popularity + b.PopularitySpeed * (life.Mood + b.PopularitySkill * (p.Competence - 50) - p.Popularity), 1, 99);
            CheckWish(world, me, life.Id, g);
            CheckRebel(world, me, life.Id, g);
            if (g.Election <= world.Date)
                Vote(world, me, life.Id, g);
            else if (p.Age(world.Date) >= b.RetireAge && Rng(world, life.Id, "retire").Chance(b.RetireChance))
            {
                Log(world, me, life.Id, $"губернатор {p.Name} уходит на пенсию. {Newcomer(world, me, life.Id, g, "retired")}");
            }
        }
        NewWish(world, me, c);
        RegionModel.Forget(world, me);
    }

    static string Newcomer(World world, string country, string region, Governor g, string kind)
    {
        Take(world, g, Create(world, country, region, kind));
        return $"Новый губернатор — {g.Person.Name}.";
    }

    /// <summary>Поставить нового человека: старые просьбы и ссоры уходят вместе с прежним.</summary>
    internal static void Take(World world, Governor g, Character person)
    {
        person.Since = world.Date;
        (g.Person, g.Rebel, g.Wish, g.Talked, g.Backing) = (person, false, null, null, 0);
        g.Candidates.Clear();
    }

    /// <summary>Шанс выборного губернатора остаться на посту.</summary>
    public static double StayChance(GovernorsBalance b, Governor g) => Math.Clamp(b.StayChance + b.StayPopularity * (g.Person.Popularity - 50) + g.Backing, 0.05, 0.95);

    static void Vote(World world, string country, string region, Governor g)
    {
        var b = world.Data.GovernorsBalance;
        var name = g.Person.Name;
        var stays = Rng(world, region, "vote").Chance(StayChance(b, g));
        if (stays)
        {
            g.Backing = 0;
            Log(world, country, region, $"{name} снова выигрывает выборы губернатора.");
        }
        else
            Log(world, country, region, $"{name} проигрывает выборы губернатора. {Newcomer(world, country, region, g, "elected")}");
        g.Election = world.Date.AddMonths(b.TermMonths);
    }

    static void CheckRebel(World world, string country, string region, Governor g)
    {
        var b = world.Data.GovernorsBalance;
        if (!g.Rebel && g.Person.Loyalty < b.RebelBelow)
        {
            g.Rebel = true;
            Log(world, country, region, $"губернатор {g.Person.Name} выступает против вас. Настроение там падает, помощь доходит хуже.");
        }
        else if (g.Rebel && g.Person.Loyalty > b.RebelReset)
        {
            g.Rebel = false;
            Log(world, country, region, $"губернатор {g.Person.Name} больше не спорит с вами.");
        }
    }

    // --- Просьбы

    public static GovernorWishRecord Wish(GameData data, GovernorWish wish) => data.Governors.Wishes.First(w => w.Id == wish.Id);

    static void CheckWish(World world, string country, string region, Governor g)
    {
        if (g.Wish is not { } wish)
            return;
        if (Wish(world.Data, wish).Kind == "factory" && Building(world, country, region, wish.Since))
            Granted(world, country, region, g);
        else if (wish.Until <= world.Date)
        {
            g.Wish = null;
            Change(g, world.Data.GovernorsBalance.WishIgnored);
            Log(world, country, region, $"губернатор {g.Person.Name} в обиде: просьба осталась без ответа.");
        }
    }

    static bool Building(World world, string country, string region, DateOnly? since) =>
        world.Infrastructure?.Countries.GetValueOrDefault(country)?.Projects.Any(p => p.Region == region && (since == null ? !p.Done : p.Started >= since)) == true;

    /// <summary>Раз в месяц кто-то один может попросить о помощи — чаще там, где живут хуже или больше людей.</summary>
    static void NewWish(World world, string country, CountryRegions c)
    {
        var b = world.Data.GovernorsBalance;
        var r = Rng(world, country, "wish");
        if (c.Governors.Values.Count(g => g.Wish != null) >= b.WishLimit || !r.Chance(b.WishChance))
            return;
        var ready = RegionModel.Of(world, country).Where(x => c.Governors.TryGetValue(x.Id, out var g) && g is { Wish: null, Rebel: false })
            .Select(x => (Life: x, Weight: Math.Sqrt(x.Share) * Math.Exp((50 - x.Mood) / 15))).ToList();
        var x = r.NextDouble() * ready.Sum(y => y.Weight);
        foreach (var (life, weight) in ready)
        {
            x -= weight;
            if (x >= 0)
                continue;
            var options = world.Data.Governors.Wishes.Where(w => Fits(world, country, c, life, w)).ToList();
            if (options.Count == 0)
                return;
            var wish = options[r.Next(0, options.Count)];
            var governor = c.Governors[life.Id];
            governor.Wish = new GovernorWish(wish.Id, world.Date, world.Date.AddMonths(b.WishMonths));
            Log(world, country, life.Id, $"губернатор {governor.Person.Name} просит: {Fmt.Quote(wish.Text.TrimEnd('.'))}.");
            return;
        }
    }

    /// <summary>Просят о том, чего правда не хватает.</summary>
    static bool Fits(World world, string country, CountryRegions c, RegionLife life, GovernorWishRecord wish)
    {
        if (wish.Kind == "visit")
            return c.Visited is not { } last || last.AddMonths(12) < world.Date;
        if (wish.Kind == "factory")
            return life.Income < 1.1 && !Building(world, country, life.Id, null);
        if (c.Programs.Any(p => p.Region == life.Id && p.Program == wish.Program))
            return false;
        return wish.Program switch
        {
            "jobs" => life.Unemployment > world.Economy![country].Unemployment * 100,
            "roads" => life.Income < 0.95,
            "payments" => life.Mood < 48,
            _ => true,
        };
    }

    internal static void Change(Governor g, double loyalty) => g.Person.Loyalty = Math.Clamp(g.Person.Loyalty + loyalty, 1, 99);

    static void Granted(World world, string country, string region, Governor g)
    {
        g.Wish = null;
        Change(g, world.Data.GovernorsBalance.WishGranted);
        Log(world, country, region, $"губернатор {g.Person.Name} благодарит: просьба выполнена.");
    }

    // --- Что делает игрок в регионе (вызывает RegionActions)

    static void Done(World world, string country, string region, double loyalty, Func<GovernorWishRecord, bool> asked)
    {
        if (Of(world, region) is not { } g)
            return;
        if (g.Wish is { } wish && asked(Wish(world.Data, wish)))
            Granted(world, country, region, g);
        else
            Change(g, loyalty);
    }

    internal static void Visited(World world, string country, string region) => Done(world, country, region, world.Data.GovernorsBalance.VisitLoyalty, w => w.Kind == "visit");

    internal static void Helped(World world, string country, string region, string program) =>
        Done(world, country, region, world.Data.GovernorsBalance.HelpLoyalty, w => w.Program == program);

    internal static void Stopped(World world, string country, string region) => Done(world, country, region, world.Data.GovernorsBalance.StopLoyalty, _ => false);

    internal static void Log(World world, string country, string region, string text) =>
        world.Log(country, "region", $"{world.RegionById(region)!.Name}: {text}", News.NewsModel.None);
}
