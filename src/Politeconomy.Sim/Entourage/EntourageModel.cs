using Politeconomy.Sim.Data;
using Politeconomy.Sim.Government;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.News;
using Politeconomy.Sim.Politics;

namespace Politeconomy.Sim.Entourage;

/// <summary>Кто этот человек сейчас: minister (Place — пост), candidate (пост), party (id партии), governor (регион), former (прежний пост).</summary>
public sealed record Contact(Character Person, string Kind, string Place);

/// <summary>
/// Окружение игрока: министры, лидеры партий, губернаторы крупных регионов и ушедшие в оппозицию соратники. У каждого своя цель,
/// друзья и соперники. Своя случайность: пока игрок не выбрал страну, ничего не считается. Решения игрока — <see cref="EntourageActions"/>,
/// увольнение и обиды — <see cref="EntourageFallout"/>. MODEL.md, «Окружение».
/// </summary>
public static class EntourageModel
{
    public static WorldEntourage? Of(World world) =>
        world.PlayerCountry is { } me && world.Entourage is { } e && e.Country == me ? e : null;

    /// <summary>Своя случайность на каждый случай: seed, повод и день.</summary>
    internal static DeterministicRandom Rng(World world, string kind)
    {
        var h = 14695981039346656037UL;
        foreach (var ch in $"entourage:{kind}:{world.Date.DayNumber}")
            h = (h ^ ch) * 1099511628211UL;
        return new DeterministicRandom(world.Seed ^ h);
    }

    internal static void Log(World world, string country, string text, bool news = false) =>
        world.Log(country, "entourage", text, news ? null : NewsModel.None);

    // --- Кто входит

    /// <summary>Все люди окружения в твёрдом порядке: министры, кандидаты, лидеры партий, губернаторы, бывшие.</summary>
    public static IReadOnlyList<Contact> Contacts(World world, string country)
    {
        var b = world.Data.EntourageBalance;
        var list = new List<Contact>();
        if (world.Government?.Countries.GetValueOrDefault(country) is not { } g)
            return list;
        foreach (var post in world.Data.Government.Posts)
            if (g.Minister(post.Id) is { } m)
                list.Add(new(m, "minister", post.Id));
        foreach (var post in world.Data.Government.Posts)
            foreach (var c in g.Candidates.GetValueOrDefault(post.Id) ?? [])
                list.Add(new(c, "candidate", post.Id));
        var known = world.Entourage is { } e && e.Country == country ? e.People : [];
        var former = known.Where(x => x.Value.FormerPost != null).ToList();
        if (world.Politics?.Countries.GetValueOrDefault(country) is { } p)
        {
            // Кого вы уже знаете, тот остаётся в окружении, даже если его партия потеряла голоса.
            var leaders = p.Parties.Where(x => x.Leader != null).OrderByDescending(x => x.Poll).ThenBy(x => x.Id, StringComparer.Ordinal).ToList();
            list.AddRange(leaders.Where((x, i) => i < b.PartyLeaders || known.ContainsKey(x.Leader!.Id)).Select(x => new Contact(x.Leader!, "party", x.Id)));
        }
        if (world.RegionLife?.Countries.GetValueOrDefault(country)?.Governors is { Count: > 0 } governors)
            foreach (var region in governors.Keys.OrderByDescending(r => world.RegionById(r)!.Info.Population).ThenBy(r => r, StringComparer.Ordinal).Take(b.Governors))
                list.Add(new(governors[region].Person, "governor", region));
        foreach (var (_, f) in former)
            if (f.Person != null)
                list.Add(new(f.Person, "former", f.FormerPost!));
        return list;
    }

    /// <summary>
    /// Привести окружение в порядок: у новых людей появляются цель, друзья и соперники, ушедшие забываются. Новая страна или новый
    /// глава — всё сначала.
    /// </summary>
    public static void Sync(World world)
    {
        if (world.PlayerCountry is not { } me || world.ById(me) == null || world.Government?.Countries.GetValueOrDefault(me) is not { } g)
            return;
        // Преемник у власти: команда, дружба и вражда остаются.
        if (world.Entourage is { Heir: { } heir } before && before.Country == me && before.Leader != g.Leader.Id && heir.Person == g.Leader.Id)
            HeirModel.TakeOver(world, before, g.Leader);
        var fresh = world.Entourage is not { } old || old.Country != me || old.Leader != g.Leader.Id;
        if (fresh)
            world.Entourage = new WorldEntourage { Country = me, Leader = g.Leader.Id };
        var e = world.Entourage!;
        var contacts = Contacts(world, me);
        var present = contacts.Select(c => c.Person.Id).ToHashSet();
        foreach (var gone in e.People.Keys.Where(id => !present.Contains(id)).ToList())
            Forget(e, gone);
        foreach (var c in contacts)
            if (!e.People.ContainsKey(c.Person.Id))
                Join(world, e, contacts, c);
            else if (c.Kind == "minister" && e.People[c.Person.Id] is { GoalPost: { } wanted } a && wanted == c.Place)
                (a.Goal, a.GoalPost) = ("service", null);
        HeirModel.Check(world, me, e, contacts);
        IntrigueModel.Check(world, e, contacts);
        if (fresh)
            e.TeamBase = TeamRaw(world, me, e);
    }

    internal static void Forget(WorldEntourage e, int person)
    {
        e.People.Remove(person);
        e.Ties.RemoveAll(t => t.Has(person));
    }

    static void Join(World world, WorldEntourage e, IReadOnlyList<Contact> contacts, Contact c)
    {
        var b = world.Data.EntourageBalance;
        var p = c.Person;
        var r = Rng(world, "join" + p.Id);
        var a = new Associate
        {
            Ambition = Math.Clamp(b.AmbitionMean + r.NextGaussian() * b.AmbitionSpread + b.AmbitionPopularity * (p.Popularity - 45), 5, 95),
            Anchor = p.Loyalty, Joined = world.Date,
        };
        (a.Goal, a.GoalPost) = Goal(world, c, a, r);
        e.People[p.Id] = a;
        foreach (var kind in new[] { "friend", "rival" })
        {
            var chance = kind == "friend" ? b.FriendChance : b.RivalChance;
            for (var n = 0; n < 2 && r.Chance(chance / (n + 1)); n++)
                Meet(world, e, c, contacts, kind, r, _ => true);
        }
    }

    static (string Goal, string? Post) Goal(World world, Contact c, Associate a, DeterministicRandom r)
    {
        var b = world.Data.EntourageBalance;
        var p = c.Person;
        if (c.Kind == "party")
            return ("party", null);
        if (a.Ambition >= b.TopAmbition && p.Popularity >= b.TopPopularity)
            return ("top", null);
        if (c.Kind is "minister" or "candidate" && a.Ambition >= b.PostAmbition)
        {
            // Желанный пост — выше нынешнего в списке видных постов.
            var prestige = world.Data.Entourage.Prestige;
            var rank = Rank(prestige, c.Place);
            if (rank > 0)
                return ("post", prestige[r.Next(0, rank)]);
        }
        return p.Corruption >= b.MoneyCorruption ? ("money", null) : ("service", null);
    }

    /// <summary>Место поста среди видных: 0 — самый желанный; у обычного поста — длина списка.</summary>
    internal static int Rank(IReadOnlyList<string> prestige, string post) => prestige.ToList().IndexOf(post) is var i and >= 0 ? i : prestige.Count;

    // --- Дружба и вражда

    public static TieReasonRecord Reason(GameData data, Tie tie) => data.Entourage.Tie(tie.Reason);

    public static bool Friends(GameData data, Tie tie) => Reason(data, tie).Kind == "friend";

    public static Tie? Between(WorldEntourage e, int a, int b) => e.Ties.FirstOrDefault(t => t.Has(a) && t.Has(b));

    internal static double Distance(Character a, Character b) => a.Views.Zip(b.Views, (x, y) => Math.Abs(x - y)).Average();

    /// <summary>Найти человеку друга или соперника среди подходящих: дружат чаще с близкими по взглядам и однопартийцами.</summary>
    internal static Tie? Meet(World world, WorldEntourage e, Contact who, IReadOnlyList<Contact> contacts, string kind, DeterministicRandom r, Func<Contact, bool> fits)
    {
        var b = world.Data.EntourageBalance;
        int Count(int id) => e.Ties.Count(t => t.Has(id));
        if (Count(who.Person.Id) >= b.TiesMax)
            return null;
        // Кандидаты на пост между собой не знакомы: в правительстве окажется только один.
        var options = contacts.Where(x => x.Person.Id != who.Person.Id && e.People.ContainsKey(x.Person.Id) && x.Kind != "candidate" && fits(x)
                                          && Between(e, x.Person.Id, who.Person.Id) == null && Count(x.Person.Id) < b.TiesMax)
            .Select(x => (Contact: x, Weight: Affinity(world, who, x, kind))).ToList();
        var pick = r.NextDouble() * options.Sum(o => o.Weight);
        foreach (var (other, weight) in options)
        {
            pick -= weight;
            if (pick >= 0)
                continue;
            var reasons = world.Data.Entourage.Ties.Where(t => t.Kind == kind && Suits(b, t.When, who, other)).ToList();
            var x = r.NextDouble() * reasons.Sum(t => t.Weight);
            var reason = reasons.First(t => (x -= t.Weight) < 0 || t == reasons[^1]);
            return Link(world, e, who.Person.Id, other.Person.Id, reason.Id);
        }
        return null;
    }

    public static Tie Link(World world, WorldEntourage e, int a, int b, string reason)
    {
        e.Ties.RemoveAll(t => t.Has(a) && t.Has(b));
        var tie = new Tie(Math.Min(a, b), Math.Max(a, b), reason, world.Date);
        e.Ties.Add(tie);
        return tie;
    }

    static double Affinity(World world, Contact a, Contact b, string kind)
    {
        var d = Distance(a.Person, b.Person);
        var party = a.Person.Party != null && a.Person.Party == b.Person.Party;
        return kind == "friend" ? Math.Exp(-d / 25) * (party ? 2 : 1) : Math.Exp(d / 40) * (a.Kind == b.Kind ? 1.5 : 1);
    }

    static bool Suits(EntourageBalance b, string when, Contact x, Contact y) => when switch
    {
        "any" => true,
        "party" => x.Person.Party != null && x.Person.Party == y.Person.Party,
        "close" => Distance(x.Person, y.Person) < b.Close,
        "far" => Distance(x.Person, y.Person) > b.Far,
        "ministers" => x.Kind is "minister" or "candidate" && y.Kind == "minister",
        _ => false,
    };

    // --- На что влияет

    /// <summary>Сдвиг одобрения от команды игрока с начала его правления, пункты.</summary>
    public static double Team(World world, string country)
    {
        if (Of(world) is not { } e || e.Country != country)
            return 0;
        var max = world.Data.EntourageBalance.TeamMax;
        return Math.Round(Math.Clamp(TeamRaw(world, country, e) - e.TeamBase, -max, max), 6);
    }

    static double TeamRaw(World world, string country, WorldEntourage e)
    {
        var b = world.Data.EntourageBalance;
        var ministers = world.Government![country].Ministers.Values;
        var ids = ministers.Select(m => m.Id).ToHashSet();
        var inside = e.Ties.Where(t => ids.Contains(t.A) && ids.Contains(t.B)).ToList();
        var friends = inside.Count(t => Friends(world.Data, t));
        return b.TeamFriends * friends - b.TeamRivals * (inside.Count - friends) + b.TeamPopularity * ministers.Average(m => m.Popularity);
    }

    /// <summary>Во сколько раз дольше министр готовит закон из-за друзей и соперников в правительстве.</summary>
    public static double Drafting(World world, string country, int minister)
    {
        if (Of(world) is not { } e || e.Country != country)
            return 1;
        var b = world.Data.EntourageBalance;
        var ids = world.Government![country].Ministers.Values.Select(m => m.Id).ToHashSet();
        var ties = e.Ties.Where(t => t.Has(minister) && ids.Contains(t.Other(minister))).ToList();
        var friends = ties.Count(t => Friends(world.Data, t));
        return 1 + b.DraftRival * (ties.Count - friends) - b.DraftFriend * friends;
    }

    /// <summary>Поступок запоминается: лояльность меняется сразу, а обычная — на часть.</summary>
    internal static void Change(World world, Associate a, Character person, double loyalty)
    {
        person.Loyalty = Math.Clamp(person.Loyalty + loyalty, 1, 99);
        a.Anchor = Math.Clamp(a.Anchor + loyalty * world.Data.EntourageBalance.Memory, 1, 99);
    }

    // --- Каждый месяц

    internal static void Month(World world)
    {
        if (world.PlayerCountry is not { } me || world.ById(me) == null)
            return;
        Sync(world);
        if (Of(world) is not { } e)
            return;
        var b = world.Data.EntourageBalance;
        var approval = world[me].Stat("approval_pct") is var stat && double.IsFinite(stat) ? stat : 50;
        foreach (var c in Contacts(world, me).Where(c => c.Kind == "minister"))
        {
            var (p, a) = (c.Person, e.People[c.Person.Id]);
            var target = a.Anchor + b.LoyaltyApproval * (approval - 50) + (a.Goal == "top" && e.Heir?.Person != p.Id ? b.TopLoyalty : 0);
            p.Loyalty = Math.Clamp(p.Loyalty + b.LoyaltySpeed * (target - p.Loyalty), 1, 99);
            p.Popularity = Math.Clamp(p.Popularity + b.PopularitySpeed * (45 + b.PopularitySkill * (p.Competence - 50) + b.PopularityApproval * (approval - 50) - p.Popularity), 1, 99);
            if (a.Goal != "top" && a.Ambition >= b.TopAmbition && p.Popularity >= b.TopPopularity)
            {
                (a.Goal, a.GoalPost) = ("top", null);
                Log(world, me, $"{p.Name} всё популярнее и метит на ваше место.");
            }
        }
        Moods(world, me, e);
        EntourageFallout.Month(world, me, e);
        HeirModel.Month(world, me, e);
        IntrigueModel.Month(world, me, e);
        world.Government![me].Version++;
    }

    /// <summary>Люди в правительстве ссорятся и сближаются сами.</summary>
    static void Moods(World world, string country, WorldEntourage e)
    {
        var b = world.Data.EntourageBalance;
        var r = Rng(world, "moods");
        var ministers = Contacts(world, country).Where(c => c.Kind == "minister").ToList();
        var who = ministers[r.Next(0, ministers.Count)];
        if (r.Chance(b.FeudChance))
        {
            if (Meet(world, e, who, ministers, "rival", r, _ => true) is { } tie)
            {
                e.Ties[e.Ties.IndexOf(tie)] = tie with { Reason = "feud" };
                Log(world, country, $"{who.Person.Name} и {ministers.First(m => m.Person.Id == tie.Other(who.Person.Id)).Person.Name} поссорились на заседании правительства.");
            }
        }
        else if (r.Chance(b.BondChance) && Meet(world, e, who, ministers, "friend", r, _ => true) is { } bond)
            Log(world, country, $"{who.Person.Name} и {ministers.First(m => m.Person.Id == bond.Other(who.Person.Id)).Person.Name} сработались и подружились.");
    }

    /// <summary>Министра сняли по вашему решению.</summary>
    public static void Fired(World world, string country, Character person, string post)
    {
        if (Of(world) is { } e && e.Country == country)
            EntourageFallout.Fire(world, country, e, person, post);
        Sync(world);
    }
}
