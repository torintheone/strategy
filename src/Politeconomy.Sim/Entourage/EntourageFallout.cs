using Politeconomy.Sim.Government;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Entourage;

/// <summary>
/// Что бывает после ухода: друзья уволенного обижаются, соперники рады, честолюбивый уходит в оппозицию, помнит обиду, критикует вас
/// и может возглавить чужую партию. Нелояльный министр хлопает дверью сам. MODEL.md, «Окружение».
/// </summary>
public static class EntourageFallout
{
    /// <summary>Насколько человек обидится, если его уволить (0–100): от <c>leave_grudge</c> — уйдёт в оппозицию.</summary>
    public static double Grudge(World world, Character p, Associate a)
    {
        var b = world.Data.EntourageBalance;
        return Math.Clamp(b.GrudgeBase + b.GrudgeAmbition * (a.Ambition - 50) + b.GrudgePopularity * (p.Popularity - 45)
                          + (world.Entourage?.Heir?.Person == p.Id ? world.Data.IntriguesBalance.HeirGrudge : 0), 0, 100);
    }

    /// <summary>К какой партии примкнёт обиженный: ближайшая по взглядам из настоящей оппозиции; null — такой нет.</summary>
    public static Party? NewHome(World world, string country, Character p) =>
        world.Politics?.Countries.GetValueOrDefault(country)?.Parties.Where(x => !x.Ruling && !x.Loyal)
            .OrderBy(x => PoliticalViews.Distance(p.Views, x.Position, world.Data.PoliticsBalance.Salience)).ThenBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault();

    internal static void Fire(World world, string country, WorldEntourage e, Character p, string post, bool offend = true)
    {
        if (!e.People.TryGetValue(p.Id, out var a))
            return;
        var b = world.Data.EntourageBalance;
        // Пойманного на интриге друзья не защищают.
        foreach (var c in EntourageModel.Contacts(world, country).Where(c => offend && c.Kind is ("minister" or "governor")))
            if (EntourageModel.Between(e, c.Person.Id, p.Id) is { } tie)
                EntourageModel.Change(world, e.People[c.Person.Id], c.Person, EntourageModel.Friends(world.Data, tie) ? b.FiredFriends : b.FiredRivals);
        Leave(world, country, e, p, a, post);
        world.Government![country].Version++;
    }

    /// <summary>Уйти: на покой или в оппозицию. Запись в журнал — только если человек остался в политике.</summary>
    static void Leave(World world, string country, WorldEntourage e, Character p, Associate a, string post)
    {
        var b = world.Data.EntourageBalance;
        var grudge = Grudge(world, p, a);
        if (grudge < b.LeaveGrudge)
        {
            EntourageModel.Forget(e, p.Id);
            return;
        }
        (a.FormerPost, a.Person, a.Grudge, a.Talked, a.Attacked) = (post, p, grudge, null, world.Date);
        (a.Goal, a.GoalPost) = ("top", null);
        var home = NewHome(world, country, p);
        p.Party = home?.Id;
        if (home != null)
        {
            home.Momentum += b.JoinMomentum * p.Popularity / 100;
            world.Politics![country].Version++;
        }
        var end = p.Female ? "а" : "";
        EntourageModel.Log(world, country, $"{p.Name} не простил{end} отставки и " +
            (home != null ? $"переш{(p.Female ? "ла" : "ёл")} в оппозицию: {Fmt.Quote(home.Name)}." : "теперь критикует вас открыто."), news: true);
    }

    internal static void Month(World world, string country, WorldEntourage e)
    {
        Walk(world, country, e);
        foreach (var (id, a) in e.People.Where(x => x.Value.FormerPost != null).ToList())
            Resent(world, country, e, id, a);
    }

    /// <summary>Совсем нелояльный министр уходит сам; на пост назначается новый человек.</summary>
    static void Walk(World world, string country, WorldEntourage e)
    {
        var b = world.Data.EntourageBalance;
        var g = world.Government![country];
        foreach (var post in world.Data.Government.Posts)
        {
            if (g.Minister(post.Id) is not { } p || p.Loyalty >= b.WalkBelow || !e.People.TryGetValue(p.Id, out var a) || a.Joined.AddMonths(b.WalkMonths) > world.Date
                || !EntourageModel.Rng(world, "walk" + p.Id).Chance(b.WalkChance))
                continue;
            var successor = Fill(world, country, post);
            world.Log(country, "resignation", $"{post.Name} {p.Name} хлопнул{(p.Female ? "а" : "")} дверью и уш{(p.Female ? "ла" : "ёл")} из правительства. " +
                                              $"На пост назначен{(successor.Female ? "а" : "")} {successor.Name}.");
            Leave(world, country, e, p, a, post.Id);
            EntourageModel.Sync(world);
            return;
        }
    }

    /// <summary>На освободившийся пост приходит новый человек, обычно из той же партии.</summary>
    internal static Character Fill(World world, string country, Data.PostRecord post)
    {
        var g = world.Government![country];
        var successor = CharacterFactory.Create(world, world[country], post, leader: false, PoliticsModel.Rng(world));
        PoliticsModel.Affiliate(world, country, successor, g.Minister(post.Id)?.Party);
        g.Ministers[post.Id] = successor;
        g.Candidates.Remove(post.Id);
        g.Version++;
        return successor;
    }

    /// <summary>Обиженный напоминает о себе, пока обида не остынет.</summary>
    static void Resent(World world, string country, WorldEntourage e, int id, Associate a)
    {
        var b = world.Data.EntourageBalance;
        var politics = world.Politics?.Countries.GetValueOrDefault(country);
        var party = politics?.Parties.FirstOrDefault(x => x.Leader?.Id == id);
        a.Grudge = Math.Max(0, a.Grudge - b.GrudgeFade);
        if ((a.Person ?? party?.Leader) is not { } p)
            return;
        if (a.Grudge <= 0 && party == null)
        {
            EntourageModel.Forget(e, id);
            return;
        }
        var home = politics?.Party(p.Party);
        if (home is { Ruling: true })
            return;
        var r = EntourageModel.Rng(world, "resent" + id);
        var end = p.Female ? "а" : "";
        if (a.Person != null && home is { Leader: { } leader } && p.Popularity > leader.Popularity && r.Chance(b.LeadChance))
        {
            EntourageModel.Log(world, country, $"{p.Name} возглавил{end} партию {Fmt.Quote(home.Name)} вместо прежнего лидера ({leader.Name}). На выборах вы встретитесь.", news: true);
            home.Leader = p;
            p.Since = world.Date;
            a.Person = null;
            politics!.Version++;
            return;
        }
        if (a.Attacked?.AddMonths(b.AttackMonths) > world.Date || !r.Chance(b.AttackChance * a.Grudge / 100))
            return;
        a.Attacked = world.Date;
        var leaderNow = world.Government![country].Leader;
        leaderNow.Popularity = Math.Clamp(leaderNow.Popularity - b.AttackPopularity * p.Popularity / 100, 1, 99);
        if (home != null)
        {
            home.Momentum += b.AttackMomentum * p.Popularity / 100;
            politics!.Version++;
        }
        EntourageModel.Log(world, country, $"{p.Name} публично ругает вас: «Я видел{end} это правительство изнутри». Ваша популярность падает.", news: true);
    }
}
