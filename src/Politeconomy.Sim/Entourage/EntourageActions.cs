using Politeconomy.Sim.Data;
using Politeconomy.Sim.Government;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Entourage;

/// <summary>Решения игрока об окружении: похвалить, помирить, поменять местами, помириться с ушедшим и вернуть его.</summary>
public static class EntourageActions
{
    static string? Wait(World world, DateOnly? last, int months, string what) =>
        last?.AddMonths(months) is { } next && next > world.Date ? $"{what}: снова можно с {Fmt.Date(next)}." : null;

    static (Contact Contact, Associate Associate)? Find(World world, int person) =>
        EntourageModel.Of(world) is { } e && e.People.TryGetValue(person, out var a)
        && EntourageModel.Contacts(world, e.Country).FirstOrDefault(c => c.Person.Id == person) is { } c ? (c, a) : null;

    static void Changed(World world, string country) => world.Government![country].Version++;

    // --- Похвалить

    public static string? WhyNoPraise(World world, Associate a) => Wait(world, a.Talked, world.Data.EntourageBalance.PraiseMonths, "Недавно уже хвалили");

    public static bool Praise(World world, string country, int person)
    {
        if (world.PlayerCountry != country || Find(world, person) is not ({ Kind: "minister" } c, var a) || WhyNoPraise(world, a) != null)
            return false;
        var b = world.Data.EntourageBalance;
        var e = world.Entourage!;
        a.Talked = world.Date;
        EntourageModel.Change(world, a, c.Person, b.PraiseLoyalty);
        c.Person.Popularity = Math.Min(99, c.Person.Popularity + b.PraisePopularity);
        foreach (var other in EntourageModel.Contacts(world, country).Where(x => x.Kind == "minister"))
            if (EntourageModel.Between(e, person, other.Person.Id) is { } tie && !EntourageModel.Friends(world.Data, tie))
                EntourageModel.Change(world, e.People[other.Person.Id], other.Person, b.PraiseRivals);
        EntourageModel.Log(world, country, $"Вы похвалили при всех: {c.Person.Name}. Лояльность и популярность растут, соперникам это не нравится.");
        Changed(world, country);
        return true;
    }

    // --- Помирить двоих

    /// <summary>Почему этих двоих нельзя мирить; null — можно. Мирить можно министров между собой и с губернаторами.</summary>
    public static string? WhyNoReconcile(World world, WorldEntourage e, Contact x, Contact y) =>
        x.Kind is not ("minister" or "governor") || y.Kind is not ("minister" or "governor") ? "Мирить можно только своих людей."
        : Wait(world, e.Reconciled, world.Data.EntourageBalance.ReconcileMonths, "Вы недавно уже мирили");

    /// <summary>Шанс, что двое послушают вас: решает менее лояльный.</summary>
    public static double ReconcileChance(World world, Character x, Character y)
    {
        var b = world.Data.EntourageBalance;
        return Math.Clamp(b.ReconcileBase + b.ReconcileLoyalty * (Math.Min(x.Loyalty, y.Loyalty) - 50), 0.1, 0.9);
    }

    public static bool Reconcile(World world, string country, int first, int second)
    {
        if (world.PlayerCountry != country || Find(world, first) is not var (x, ax) || Find(world, second) is not var (y, ay))
            return false;
        var e = world.Entourage!;
        if (EntourageModel.Between(e, first, second) is not { } tie || EntourageModel.Friends(world.Data, tie) || WhyNoReconcile(world, e, x, y) != null)
            return false;
        e.Reconciled = world.Date;
        if (EntourageModel.Rng(world, $"reconcile{tie.A}:{tie.B}").Chance(ReconcileChance(world, x.Person, y.Person)))
        {
            e.Ties.Remove(tie);
            EntourageModel.Log(world, country, $"{x.Person.Name} и {y.Person.Name} пожали руки. Вражды больше нет.");
        }
        else
        {
            var fail = world.Data.EntourageBalance.ReconcileFail;
            EntourageModel.Change(world, ax, x.Person, fail);
            EntourageModel.Change(world, ay, y.Person, fail);
            EntourageModel.Log(world, country, $"Помирить не вышло: {x.Person.Name} и {y.Person.Name} разошлись ещё злее.");
        }
        Changed(world, country);
        return true;
    }

    // --- Поменять местами

    public static string? WhyNoSwap(World world, WorldEntourage e) => Wait(world, e.Swapped, world.Data.EntourageBalance.SwapMonths, "Недавно уже была перестановка");

    /// <summary>Как изменится лояльность министра, если перевести его на пост <paramref name="to"/>.</summary>
    public static double SwapLoyalty(GameData data, string? wanted, string from, string to)
    {
        var b = data.EntourageBalance;
        var prestige = data.Entourage.Prestige;
        return wanted == to ? b.SwapWanted : EntourageModel.Rank(prestige, to) > EntourageModel.Rank(prestige, from) ? b.SwapLower : b.SwapOther;
    }

    /// <summary>Два министра меняются постами. Кого понизили, тот становится соперником нового хозяина своего поста.</summary>
    public static bool Swap(World world, string country, string postA, string postB)
    {
        if (world.PlayerCountry != country || postA == postB || EntourageModel.Of(world) is not { } e || WhyNoSwap(world, e) != null)
            return false;
        var g = world.Government![country];
        if (g.Minister(postA) is not { } a || g.Minister(postB) is not { } b)
            return false;
        // Новые люди могли появиться после начала месяца.
        EntourageModel.Sync(world);
        var (da, db) = (SwapLoyalty(world.Data, e.People[a.Id].GoalPost, postA, postB), SwapLoyalty(world.Data, e.People[b.Id].GoalPost, postB, postA));
        (g.Ministers[postA], g.Ministers[postB]) = (b, a);
        a.Since = b.Since = world.Date;
        e.Swapped = world.Date;
        g.Candidates.Remove(postA);
        g.Candidates.Remove(postB);
        EntourageModel.Change(world, e.People[a.Id], a, da);
        EntourageModel.Change(world, e.People[b.Id], b, db);
        if (Math.Min(da, db) <= world.Data.EntourageBalance.SwapLower)
            EntourageModel.Link(world, e, a.Id, b.Id, "post");
        EntourageModel.Sync(world);
        string Post(string id) => world.Data.Government.Posts.First(p => p.Id == id).Name.ToLowerInvariant();
        world.Log(country, "appointment", $"Перестановка в правительстве: {a.Name} — теперь {Post(postB)}, {b.Name} — {Post(postA)}.");
        Changed(world, country);
        return true;
    }

    // --- Ушедшие

    public static string? WhyNoPeace(World world, Associate a) =>
        a.Grudge <= 0 ? "Обиды больше нет." : Wait(world, a.Talked, world.Data.EntourageBalance.PeaceMonths, "Вы недавно говорили");

    /// <summary>Встретиться с ушедшим: обида слабеет, но публика видит, что вы извиняетесь.</summary>
    public static bool MakePeace(World world, string country, int person)
    {
        if (world.PlayerCountry != country || Find(world, person) is not var (c, a) || a.FormerPost == null || WhyNoPeace(world, a) != null)
            return false;
        var b = world.Data.EntourageBalance;
        a.Talked = world.Date;
        a.Grudge = Math.Max(0, a.Grudge - b.PeaceGrudge);
        var leader = world.Government![country].Leader;
        leader.Popularity = Math.Max(1, leader.Popularity - b.PeacePopularity);
        EntourageModel.Log(world, country, $"Вы встретились с бывшим соратником: {c.Person.Name}. " + (a.Grudge <= b.RecallGrudge ? "Обида почти забыта." : "Стало легче, но обида осталась."));
        Changed(world, country);
        return true;
    }

    public static string? WhyNoRecall(World world, Associate a) =>
        a.Person == null ? "Теперь это лидер другой партии: в правительство не вернётся."
        : a.Grudge > world.Data.EntourageBalance.RecallGrudge ? "Обида ещё сильна. Сначала помиритесь." : null;

    /// <summary>Вернуть ушедшего на прежний пост; нынешний министр уходит, как при обычной отставке.</summary>
    public static bool Recall(World world, string country, int person)
    {
        if (world.PlayerCountry != country || Find(world, person) is not var (c, a) || a.FormerPost is not { } post || WhyNoRecall(world, a) != null)
            return false;
        var g = world.Government![country];
        var old = g.Ministers[post];
        var p = c.Person;
        (a.FormerPost, a.Person, a.Grudge, a.Attacked, a.Talked) = (null, null, 0, null, world.Date);
        (a.Goal, a.GoalPost) = ("service", null);
        a.Joined = p.Since = world.Date;
        p.Party = null;
        p.Loyalty = a.Anchor = world.Data.EntourageBalance.RecallLoyalty;
        g.Ministers[post] = p;
        g.Candidates.Remove(post);
        var record = world.Data.Government.Posts.First(x => x.Id == post);
        world.Log(country, "appointment", $"{p.Name} возвращается в правительство: {record.Name.ToLowerInvariant()}. {old.Name} уходит в отставку.");
        EntourageModel.Fired(world, country, old, post);
        Changed(world, country);
        return true;
    }
}
