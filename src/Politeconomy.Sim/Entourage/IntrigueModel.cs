using Politeconomy.Sim.Companies;
using Politeconomy.Sim.Government;
using Politeconomy.Sim.Intelligence;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Entourage;

/// <summary>
/// Интриги вокруг игрока: заговор честолюбца (к нему идут недовольные министры и губернаторы, деньги дают директора государственных
/// компаний), утечка тайн и союз министров против соперника. Растут из отношений окружения. Решения игрока —
/// <see cref="IntrigueActions"/>. MODEL.md, «Преемник и интриги».
/// </summary>
public static class IntrigueModel
{
    internal static double Approval(World world, string country) => world[country].Stat("approval_pct") is var v && double.IsFinite(v) ? v : 50;

    public static List<Contact> Own(World world, string country) => EntourageModel.Contacts(world, country).Where(c => c.Kind is "minister" or "governor").ToList();

    internal static Character? Spy(World world, string country) => world.Government![country].Minister(IntelligenceModel.DirectorPost);

    static string Kind(World world, Intrigue x) => world.Data.Entourage.Intrigue(x.Kind).Name;

    static string A(Character p) => p.Female ? "а" : "";

    // --- Начало и конец

    public static Intrigue Start(World world, WorldEntourage e, string kind, int leader)
    {
        var x = new Intrigue { Id = e.NextIntrigue++, Kind = kind, Leader = leader, Since = world.Date };
        e.Intrigues.Add(x);
        return x;
    }

    /// <summary>Интрига кончилась; quiet — сколько месяцев такой же не будет (по умолчанию — обычная пауза).</summary>
    internal static void End(World world, WorldEntourage e, Intrigue x, string? text, int? quiet = null)
    {
        var b = world.Data.IntriguesBalance;
        e.Intrigues.Remove(x);
        e.Quiet[x.Kind] = world.Date.AddMonths(quiet ?? x.Kind switch { Intrigue.Plot => b.PlotQuiet, Intrigue.Leak => b.LeakQuiet, _ => b.AllianceQuiet });
        if (text != null)
            EntourageModel.Log(world, e.Country, text);
    }

    /// <summary>Кто ушёл из команды, тот больше не участвует; без участников интрига кончается.</summary>
    internal static void Check(World world, WorldEntourage e, IReadOnlyList<Contact> contacts)
    {
        var own = contacts.Where(c => c.Kind is "minister" or "governor").Select(c => c.Person.Id).ToHashSet();
        foreach (var x in e.Intrigues.ToList())
        {
            x.Members.RemoveAll(m => !own.Contains(m));
            x.Suspects.RemoveAll(m => !own.Contains(m));
            if (!own.Contains(x.Leader) && !Succeed(x))
                End(world, e, x, x.Stage == 0 ? null : $"{Kind(world, x)}: главного участника больше нет в вашей команде, и всё затихло.");
            else if (x.Kind == Intrigue.Alliance && (x.Members.Count == 0 || x.Target is { } t && !own.Contains(t)))
                End(world, e, x, "Министры больше не требуют отставки: спорить не о чем.");
        }
    }

    /// <summary>Главный заговорщик ушёл: его место занимает следующий, если заговорщиков ещё двое или больше.</summary>
    internal static bool Succeed(Intrigue x)
    {
        if (x.Kind != Intrigue.Plot || x.Members.Count < 2)
            return false;
        x.Leader = x.Members[0];
        x.Members.RemoveAt(0);
        return true;
    }

    // --- Каждый месяц

    internal static void Month(World world, string country, WorldEntourage e)
    {
        var b = world.Data.IntriguesBalance;
        var own = Own(world, country);
        Check(world, e, own);
        foreach (var x in e.Intrigues.ToList())
            if (!e.Intrigues.Contains(x))
                continue;
            else if (x.Kind == Intrigue.Plot)
                Grow(world, country, e, x, own);
            else if (x.Deadline <= world.Date)
                IntrigueActions.TimeOut(world, country, e, x);
        if (world.Defeat != null || world.Government![country].Leader.Since.AddMonths(b.CalmMonths) > world.Date)
            return;
        own = Own(world, country);
        bool Free(string kind) => e.Intrigues.All(x => x.Kind != kind) && !(e.Quiet.GetValueOrDefault(kind) > world.Date);
        if (Free(Intrigue.Plot))
            NewPlot(world, country, e, own);
        if (Free(Intrigue.Leak))
            NewLeak(world, country, e, own);
        if (Free(Intrigue.Alliance))
            NewAlliance(world, country, e, own);
    }

    // --- Заговор

    /// <summary>Готов ли человек возглавить заговор: метит на ваше место (или торопит вас как преемник) и не верен вам.</summary>
    static bool Schemes(World world, WorldEntourage e, Character p) => p.Loyalty < world.Data.IntriguesBalance.PlotLoyalty
        && (e.Heir?.Person == p.Id ? e.Heir.Rushing : e.People[p.Id].Goal == "top");

    static void NewPlot(World world, string country, WorldEntourage e, List<Contact> own)
    {
        var b = world.Data.IntriguesBalance;
        if (own.Where(c => Schemes(world, e, c.Person)).OrderBy(c => c.Person.Loyalty).ThenBy(c => c.Person.Id).FirstOrDefault() is not { Person: var p })
            return;
        var chance = b.PlotChance * (1 + (b.PlotLoyalty - p.Loyalty) / 25 + Math.Max(0, 45 - Approval(world, country)) / 20);
        if (EntourageModel.Rng(world, "plot" + country).Chance(chance))
            Start(world, e, Intrigue.Plot, p.Id).Strength = b.StartStrength;
    }

    static void Grow(World world, string country, WorldEntourage e, Intrigue x, List<Contact> own)
    {
        var b = world.Data.IntriguesBalance;
        var people = own.ToDictionary(c => c.Person.Id, c => c.Person);
        if (people[x.Leader].Loyalty > b.GiveUp)
        {
            End(world, e, x, x.Stage == 0 ? null : "Слухи о заговоре стихли: его зачинщик снова верен вам.");
            return;
        }
        Join(world, country, e, x, people);
        x.Strength = Math.Clamp(x.Strength + Growth(world, country, x), 0, 100);
        if (Spy(world, country) is { } spy && !x.People.Contains(spy.Id))
            x.Proof = Math.Min(100, x.Proof + b.ProofMonth * spy.Competence / 50);
        if (x.Strength <= 0)
        {
            End(world, e, x, x.Stage == 0 ? null : "Заговор распался сам: люди довольны вами, и рисковать никто не хочет.");
            return;
        }
        Reveal(world, country, x, people);
        if (x.Strength >= 100)
            Act(world, country, e, x, people);
    }

    /// <summary>На сколько заговор крепнет за месяц.</summary>
    public static double Growth(World world, string country, Intrigue x)
    {
        var b = world.Data.IntriguesBalance;
        return b.Grow + b.GrowMember * x.Members.Count + b.GrowDirector * x.Companies.Count + b.GrowApproval * (50 - Approval(world, country));
    }

    static void Join(World world, string country, WorldEntourage e, Intrigue x, Dictionary<int, Character> people)
    {
        var b = world.Data.IntriguesBalance;
        foreach (var (id, p) in people.OrderBy(p => p.Key))
        {
            if (x.Members.Count >= b.MembersMax || x.People.Contains(id) || e.Heir?.Person == id && !e.Heir.Rushing)
                continue;
            var friend = x.People.Any(m => EntourageModel.Between(e, m, id) is { } tie && EntourageModel.Friends(world.Data, tie));
            var rival = x.People.Any(m => EntourageModel.Between(e, m, id) is { } tie && !EntourageModel.Friends(world.Data, tie));
            if (!rival && p.Loyalty < (friend ? b.JoinFriend : b.JoinLoyalty) && EntourageModel.Rng(world, "join-plot" + id).Chance(b.JoinChance))
                x.Members.Add(id);
        }
        var state = States(world, country);
        x.Companies.RemoveAll(id => state.All(c => c.Id != id));
        foreach (var c in state)
            if (x.Companies.Count < b.DirectorsMax && !x.Companies.Contains(c.Id) && c.Director?.Kind != "loyalist"
                && EntourageModel.Rng(world, "director" + c.Id).Chance(b.DirectorChance * (c.Director?.Corruption ?? 50) / 100))
                x.Companies.Add(c.Id);
    }

    static List<Company> States(World world, string country) =>
        world.Companies?.Countries.GetValueOrDefault(country)?.List.Where(c => c.Ownership == Company.State).OrderByDescending(c => c.Share).ThenBy(c => c.Id).Take(6).ToList() ?? [];

    /// <summary>Сколько участников заговора уже известно (главный — первый, потом министры и губернаторы, потом директора).</summary>
    public static int Known(World world, Intrigue x)
    {
        var b = world.Data.IntriguesBalance;
        return x.Proof < b.ProofLeader ? 0 : Math.Min(1 + (int)((x.Proof - b.ProofLeader) / b.ProofStep), 1 + x.Members.Count + x.Companies.Count);
    }

    internal static void Reveal(World world, string country, Intrigue x, Dictionary<int, Character> people)
    {
        var b = world.Data.IntriguesBalance;
        var stage = x.Strength >= b.ReadyToAct ? 3 : Known(world, x) > 0 ? 2 : x.Strength >= b.Rumour ? 1 : 0;
        if (stage <= x.Stage)
            return;
        x.Stage = stage;
        EntourageModel.Log(world, country, stage switch
        {
            1 => "В правительстве шепчутся: кто-то сговаривается против вас. Имён пока нет.",
            2 => $"Разведка назвала главного заговорщика: {people[x.Leader].Name}.",
            _ => "Заговорщики готовы действовать. Времени почти нет.",
        });
    }

    /// <summary>Вероятность, что выступление заговорщиков удастся.</summary>
    public static double Odds(World world, string country, Intrigue x)
    {
        var b = world.Data.IntriguesBalance;
        return Math.Clamp(b.ActBase + b.ActMember * x.Members.Count + b.ActDirector * x.Companies.Count + 0.01 * (50 - Approval(world, country))
                          + 0.008 * (45 - world.Government![country].Leader.Popularity), b.ActMin, b.ActMax);
    }

    /// <summary>Заговорщики требуют вашей отставки: либо вы теряете власть, либо главный из них — место.</summary>
    public static void Act(World world, string country, WorldEntourage e, Intrigue x, Dictionary<int, Character> people)
    {
        var p = people[x.Leader];
        if (EntourageModel.Rng(world, "act" + p.Id).Chance(Odds(world, country, x)))
        {
            e.Intrigues.Clear();
            HeirModel.Vacate(world, country, HeirModel.Mine(world, p.Id)!);
            PowerModel.Plot(world, world[country], p);
            return;
        }
        End(world, e, x, null);
        EntourageModel.Log(world, country, $"Заговор провалился: {p.Name} потребовал{A(p)} вашей отставки, но министры вас поддержали.", news: true);
        Punish(world, country, e, x);
    }

    /// <summary>Главный уходит с позором, остальные участники напуганы и притихли.</summary>
    internal static void Punish(World world, string country, WorldEntourage e, Intrigue x)
    {
        var b = world.Data.IntriguesBalance;
        foreach (var c in Own(world, country).Where(c => x.Members.Contains(c.Person.Id)))
            EntourageModel.Change(world, e.People[c.Person.Id], c.Person, b.Scared);
        foreach (var company in x.Companies)
            IntrigueActions.DropDirector(world, country, company);
        Remove(world, country, e, x.Leader);
    }

    /// <summary>Снять человека за интригу: друзья его не защищают. Выбранного жителями губернатора снять нельзя, он открыто выступит против вас.</summary>
    internal static void Remove(World world, string country, WorldEntourage e, int person)
    {
        if (HeirModel.Mine(world, person) is not { } c)
            return;
        var p = c.Person;
        if (c.Kind == "governor" && Regions.GovernorModel.Of(world, c.Place) is { Election: not null } g)
        {
            g.Rebel = true;
            Regions.RegionActions.Changed(world, country);
            EntourageModel.Log(world, country, $"{p.Name}: губернатора выбирают жители, снять его нельзя. Теперь он открыто против вас.");
            return;
        }
        HeirModel.Vacate(world, country, c);
        if (c.Kind == "minister")
        {
            var post = world.Data.Government.Posts.First(x => x.Id == c.Place).Name;
            world.Log(country, "resignation", $"{post} {p.Name} уволен{A(p)} с позором. На посту — {world.Government![country].Ministers[c.Place].Name}.");
            EntourageFallout.Fire(world, country, e, p, c.Place, offend: false);
        }
        else
            EntourageModel.Log(world, country, $"Губернатор {p.Name} снят{A(p)} с поста с позором.");
        EntourageModel.Sync(world);
    }

    // --- Утечка

    static void NewLeak(World world, string country, WorldEntourage e, List<Contact> own)
    {
        var b = world.Data.IntriguesBalance;
        var r = EntourageModel.Rng(world, "leak" + country);
        if (!r.Chance(b.LeakChance))
            return;
        var ministers = own.Where(c => c.Kind == "minister").Select(c => c.Person).ToList();
        var talkers = ministers.Where(p => p.Id != e.Heir?.Person && (p.Loyalty < b.LeakLoyalty || e.People[p.Id].Goal == "money")).ToList();
        if (talkers.Count == 0 || ministers.Count < 3)
            return;
        Leak(world, country, e, talkers[r.Next(0, talkers.Count)].Id);
    }

    /// <summary>Тайна в газетах: пострадал соперник того, кто её выдал, или вы сами. Подозревают троих.</summary>
    public static Intrigue Leak(World world, string country, WorldEntourage e, int who)
    {
        var b = world.Data.IntriguesBalance;
        var r = EntourageModel.Rng(world, "leak-story" + who);
        var ministers = Own(world, country).Where(c => c.Kind == "minister").ToDictionary(c => c.Person.Id, c => c.Person);
        var x = Start(world, e, Intrigue.Leak, who);
        (x.Stage, x.Deadline) = (1, world.Date.AddMonths(b.LeakMonths));
        x.Target = e.Ties.Where(t => t.Has(who) && !EntourageModel.Friends(world.Data, t) && ministers.ContainsKey(t.Other(who))).Select(t => (int?)t.Other(who)).FirstOrDefault();
        // Подозревают прежде всего остальных соперников пострадавшего, потом наименее верных.
        var others = ministers.Values.Where(p => p.Id != who && p.Id != x.Target)
            .OrderBy(p => x.Target is { } t && EntourageModel.Between(e, t, p.Id) is { } tie && !EntourageModel.Friends(world.Data, tie) ? 0 : 1)
            .ThenBy(p => p.Loyalty + 30 * r.NextDouble()).Take(2).Select(p => p.Id);
        x.Suspects = [.. others.Append(who).Order()];
        var leader = world.Government![country].Leader;
        if (x.Target is { } target)
            ministers[target].Popularity = Math.Clamp(ministers[target].Popularity + b.LeakTarget, 1, 99);
        else
            leader.Popularity = Math.Clamp(leader.Popularity + b.LeakLeader, 1, 99);
        EntourageModel.Log(world, country, x.Target is { } hurt
            ? $"Закрытый разговор правительства попал в газеты. Больше всех пострадала репутация: {ministers[hurt].Name}."
            : "Закрытый разговор правительства попал в газеты. Ваша популярность падает.", news: true);
        return x;
    }

    // --- Союз против министра

    static void NewAlliance(World world, string country, WorldEntourage e, List<Contact> own)
    {
        var r = EntourageModel.Rng(world, "alliance" + country);
        if (!r.Chance(world.Data.IntriguesBalance.AllianceChance))
            return;
        var ministers = own.Where(c => c.Kind == "minister").Select(c => c.Person.Id).ToHashSet();
        var ids = own.Select(c => c.Person.Id).ToHashSet();
        bool Friends(int a, int c) => EntourageModel.Between(e, a, c) is { } t && EntourageModel.Friends(world.Data, t);
        // Двое друзей, один из которых враждует с министром, а второй с ним не дружит.
        var options = (from t in e.Ties
                       where !EntourageModel.Friends(world.Data, t) && ids.Contains(t.A) && ids.Contains(t.B)
                       from pair in new[] { (Who: t.A, Target: t.B), (Who: t.B, Target: t.A) }
                       where ministers.Contains(pair.Target) && pair.Target != e.Heir?.Person
                       from ally in ids.Order()
                       where ally != pair.Target && ally != pair.Who && Friends(pair.Who, ally) && !Friends(ally, pair.Target)
                       select (pair.Who, Ally: ally, pair.Target)).ToList();
        if (options.Count == 0)
            return;
        var (who, with, target) = options[r.Next(0, options.Count)];
        Unite(world, country, e, who, with, target);
    }

    public static Intrigue Unite(World world, string country, WorldEntourage e, int who, int with, int target)
    {
        var x = Start(world, e, Intrigue.Alliance, who);
        (x.Stage, x.Target, x.Deadline) = (2, target, world.Date.AddMonths(world.Data.IntriguesBalance.AllianceMonths));
        x.Members.Add(with);
        var names = Own(world, country).ToDictionary(c => c.Person.Id, c => c.Person.Name);
        EntourageModel.Log(world, country, $"{names[who]} и {names[with]} объединились и требуют уволить министра: {names[target]}.");
        return x;
    }
}
