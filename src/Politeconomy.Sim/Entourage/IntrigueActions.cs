using Politeconomy.Sim.Companies;
using Politeconomy.Sim.Government;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Entourage;

/// <summary>Что можно сделать с интригой: вид решения (entourage.json → intrigues → choices), о ком оно (человек или компания), вероятность успеха и почему нельзя.</summary>
public sealed record IntrigueOption(string Choice, int? Person, int? Company, double? Chance, string? WhyNot);

/// <summary>Решения игрока об интригах. MODEL.md, «Преемник и интриги».</summary>
public static class IntrigueActions
{
    static string? Wait(World world, DateOnly? last, int months, string what) =>
        last?.AddMonths(months) is { } next && next > world.Date ? $"{what}: снова можно с {Fmt.Date(next)}." : null;

    /// <summary>Все решения, которые сейчас можно предложить, в порядке показа. Виновный в утечке назван, только если его нашли.</summary>
    public static IReadOnlyList<IntrigueOption> Options(World world, WorldEntourage e, Intrigue x)
    {
        var b = world.Data.IntriguesBalance;
        var own = IntrigueModel.Own(world, e.Country).ToDictionary(c => c.Person.Id);
        var list = new List<IntrigueOption>();
        void Add(string choice, int? person = null, double? chance = null, string? why = null, int? company = null) => list.Add(new(choice, person, company, chance, why));
        switch (x.Kind)
        {
            case Intrigue.Plot:
                Add("search", why: Wait(world, x.Searched, b.SearchMonths, "Разведка уже работает"));
                var known = IntrigueModel.Known(world, x);
                foreach (var id in x.People.Take(known).Where(own.ContainsKey))
                    Add("talk", id, TalkChance(world, x, own[id].Person), Wait(world, x.Talked, 1, "Вы недавно уже уговаривали"));
                foreach (var id in x.Companies.Take(Math.Max(0, known - 1 - x.Members.Count)))
                    Add("director", company: id);
                if (known > 0)
                {
                    if (e.Heir?.Person != x.Leader)
                        Add("heir", x.Leader, why: HeirModel.WhyNot(world, e, own[x.Leader]));
                    Add("expose", x.Leader, x.Proof / 100, Wait(world, x.Exposed, b.ExposeMonths, "Вам только что не поверили"));
                }
                break;
            case Intrigue.Leak when x.Proof >= 100:
                Add("forgive", x.Leader);
                Add("punish", x.Leader);
                break;
            case Intrigue.Leak:
                Add("search", chance: LeakChance(world, e.Country), why: x.Searched != null ? "Разведка уже искала и не нашла." : null);
                foreach (var id in x.Suspects)
                    Add("accuse", id);
                Add("ignore");
                break;
            default:
                Add("yield", x.Target);
                Add("reconcile", chance: EntourageActions.ReconcileChance(world, own[x.Leader].Person, own[x.Target!.Value].Person));
                Add("refuse");
                break;
        }
        return list;
    }

    static double TalkChance(World world, Intrigue x, Character p)
    {
        var b = world.Data.IntriguesBalance;
        return Math.Clamp(b.TalkBase + 0.01 * (p.Loyalty - 40) - (p.Id == x.Leader ? b.TalkLeader : 0), 0.05, 0.9);
    }

    /// <summary>Видимая вероятность найти виновного: зависит от главы разведки. Сам он себя, конечно, не найдёт.</summary>
    static double LeakChance(World world, string country) =>
        Math.Clamp(world.Data.IntriguesBalance.LeakBase + world.Data.IntriguesBalance.LeakSkill * (IntrigueModel.Spy(world, country)?.Competence ?? 0) / 100, 0, 0.95);

    /// <summary>Принять решение; subject — человек или компания из <see cref="IntrigueOption"/>.</summary>
    public static bool Decide(World world, string country, int intrigue, string choice, int? subject = null)
    {
        if (world.PlayerCountry != country || EntourageModel.Of(world) is not { } e || e.Intrigues.FirstOrDefault(i => i.Id == intrigue) is not { Stage: > 0 } x)
            return false;
        EntourageModel.Sync(world);
        if (!e.Intrigues.Contains(x) || Options(world, e, x).FirstOrDefault(o => o.Choice == choice && (subject == null || (o.Person ?? o.Company) == subject)) is not { WhyNot: null } option)
            return false;
        switch (x.Kind)
        {
            case Intrigue.Plot: Plot(world, country, e, x, option); break;
            case Intrigue.Leak: Leak(world, country, e, x, option); break;
            default: Alliance(world, country, e, x, option); break;
        }
        world.Government![country].Version++;
        return true;
    }

    static Character Who(World world, int id) => HeirModel.Mine(world, id)!.Person;

    static void Shift(World world, WorldEntourage e, int id, double loyalty) => EntourageModel.Change(world, e.People[id], Who(world, id), loyalty);

    static void Leader(World world, string country, double shift)
    {
        var leader = world.Government![country].Leader;
        leader.Popularity = Math.Clamp(leader.Popularity + shift, 1, 99);
    }

    // --- Заговор

    static void Plot(World world, string country, WorldEntourage e, Intrigue x, IntrigueOption option)
    {
        var b = world.Data.IntriguesBalance;
        var people = IntrigueModel.Own(world, country).ToDictionary(c => c.Person.Id, c => c.Person);
        switch (option.Choice)
        {
            case "search":
                x.Searched = world.Date;
                foreach (var (id, p) in people.Where(p => world.Government![country].Ministers.Values.Contains(p.Value)))
                    EntourageModel.Change(world, e.People[id], p, b.SearchLoyalty);
                var spy = IntrigueModel.Spy(world, country);
                if (spy != null && !x.People.Contains(spy.Id))
                {
                    var before = IntrigueModel.Known(world, x);
                    x.Proof = Math.Min(100, x.Proof + b.SearchProof * (0.5 + spy.Competence / 100));
                    EntourageModel.Log(world, country, IntrigueModel.Known(world, x) > before ? "Расследование дало результат: известно больше имён." : "Расследование идёт: улик стало больше, имён пока нет.");
                }
                else
                    EntourageModel.Log(world, country, "Расследование ничего не дало. Странно: разведка обычно находит хоть что-то.");
                IntrigueModel.Reveal(world, country, x, people);
                break;
            case "talk":
                x.Talked = world.Date;
                var who = people[option.Person!.Value];
                if (EntourageModel.Rng(world, "talk" + who.Id).Chance(option.Chance!.Value))
                {
                    Shift(world, e, who.Id, b.TalkLoyalty);
                    x.Proof = Math.Min(100, x.Proof + b.TalkProof);
                    var over = false;
                    if (who.Id == x.Leader)
                        over = !IntrigueModel.Succeed(x);
                    else
                        x.Members.Remove(who.Id);
                    var text = $"{who.Name} выходит из заговора и рассказывает, что знает.";
                    if (over)
                        IntrigueModel.End(world, e, x, text + " Без него заговор распался.");
                    else
                        EntourageModel.Log(world, country, text);
                }
                else
                {
                    Shift(world, e, who.Id, b.TalkFail);
                    x.Strength = Math.Min(99, x.Strength + b.TalkAlarm);
                    EntourageModel.Log(world, country, $"{who.Name} всё отрицает. Заговорщики насторожились и торопятся.");
                }
                break;
            case "director":
                x.Companies.Remove(option.Company!.Value);
                DropDirector(world, country, option.Company.Value);
                break;
            case "heir":
                HeirModel.Crown(world, country, e, HeirModel.Mine(world, x.Leader)!);
                break;
            default:
                Expose(world, country, e, x, option.Chance!.Value);
                break;
        }
    }

    static void Expose(World world, string country, WorldEntourage e, Intrigue x, double chance)
    {
        var b = world.Data.IntriguesBalance;
        var name = Who(world, x.Leader).Name;
        if (EntourageModel.Rng(world, "expose" + x.Id).Chance(chance))
        {
            IntrigueModel.End(world, e, x, null);
            EntourageModel.Log(world, country, $"Вы раскрыли заговор. Главный заговорщик — {name}. Остальные притихли.", news: true);
            Leader(world, country, b.ExposePopularity);
            IntrigueModel.Punish(world, country, e, x);
            return;
        }
        x.Exposed = world.Date;
        x.Strength = Math.Min(99, x.Strength + b.ExposeAlarm);
        Leader(world, country, b.ExposeFailPopularity);
        foreach (var m in world.Government![country].Ministers.Values)
            EntourageModel.Change(world, e.People[m.Id], m, b.ExposeFailLoyalty);
        EntourageModel.Log(world, country, $"Вам не поверили: улик против главного подозреваемого мало ({name}). Министры возмущены.", news: true);
    }

    /// <summary>Директор, который давал деньги заговорщикам, уволен; нового подберёт министерство или вы.</summary>
    internal static void DropDirector(World world, string country, int company)
    {
        if (world.Companies?.Countries.GetValueOrDefault(country)?.List.FirstOrDefault(c => c.Id == company) is not { Ownership: Company.State } x)
            return;
        if (x.Director != null)
        {
            (x.Director, x.DirectorChanged) = (null, null);
            CompanyControl.Changed(world, world[country]);
        }
        EntourageModel.Log(world, country, $"Директор государственной компании {Fmt.Quote(x.Name)} давал деньги заговорщикам и уволен.");
    }

    // --- Утечка

    static void Leak(World world, string country, WorldEntourage e, Intrigue x, IntrigueOption option)
    {
        var b = world.Data.IntriguesBalance;
        var guilty = Who(world, x.Leader);
        switch (option.Choice)
        {
            case "search":
                x.Searched = world.Date;
                if (IntrigueModel.Spy(world, country)?.Id != x.Leader && EntourageModel.Rng(world, "find" + x.Id).Chance(option.Chance!.Value))
                {
                    (x.Proof, x.Stage) = (100, 2);
                    EntourageModel.Log(world, country, $"Разведка нашла, кто выдал тайну: {guilty.Name}.");
                }
                else
                    EntourageModel.Log(world, country, "Разведка не нашла, кто выдал тайну. Под подозрением трое.");
                break;
            case "accuse" when option.Person == x.Leader:
                Shift(world, e, x.Leader, b.AccuseRight);
                IntrigueModel.End(world, e, x, $"{guilty.Name} признаётся: тайну выдал именно этот человек. Больше такого не будет.");
                break;
            case "accuse":
                var victim = Who(world, option.Person!.Value);
                Shift(world, e, victim.Id, b.AccuseWrong);
                foreach (var c in IntrigueModel.Own(world, country))
                    if (EntourageModel.Between(e, victim.Id, c.Person.Id) is { } tie && EntourageModel.Friends(world.Data, tie))
                        Shift(world, e, c.Person.Id, b.AccuseFriends);
                IntrigueModel.End(world, e, x, $"Вы обвинили невиновного: {victim.Name}. Обиделись и друзья этого человека, а виновный не найден.", b.IgnoreQuiet);
                break;
            case "forgive":
                Shift(world, e, x.Leader, b.ForgiveLoyalty);
                IntrigueModel.End(world, e, x, $"{guilty.Name} остаётся на посту и знает, чем вам обязан{(guilty.Female ? "а" : "")}.");
                break;
            case "punish":
                IntrigueModel.End(world, e, x, null);
                IntrigueModel.Remove(world, country, e, x.Leader);
                break;
            default:
                IntrigueModel.End(world, e, x, "Кто выдал тайну, так и не выяснили.", b.IgnoreQuiet);
                break;
        }
    }

    // --- Союз против министра

    static void Alliance(World world, string country, WorldEntourage e, Intrigue x, IntrigueOption option)
    {
        var b = world.Data.IntriguesBalance;
        var target = Who(world, x.Target!.Value);
        switch (option.Choice)
        {
            case "yield":
                IntrigueModel.End(world, e, x, null);
                foreach (var id in x.People)
                    Shift(world, e, id, b.YieldLoyalty);
                var post = world.Data.Government.Posts.First(p => world.Government![country].Minister(p.Id)?.Id == target.Id);
                var next = EntourageFallout.Fill(world, country, post);
                world.Log(country, "resignation", $"{post.Name} {target.Name} уволен{(target.Female ? "а" : "")} по требованию других министров. На посту — {next.Name}.");
                EntourageModel.Fired(world, country, target, post.Id);
                break;
            case "reconcile":
                var ok = EntourageModel.Rng(world, "unite" + x.Id).Chance(option.Chance!.Value);
                IntrigueModel.End(world, e, x, ok ? "Министры вас послушали: требование отставки снято, вражда закончилась." : "Помирить министров не вышло, недовольны все.");
                if (ok && EntourageModel.Between(e, x.Leader, target.Id) is { } tie)
                    e.Ties.Remove(tie);
                foreach (var id in x.People.Append(target.Id))
                    Shift(world, e, id, ok ? b.ReconciledLoyalty : b.RefuseLoyalty / 2);
                break;
            default:
                Refuse(world, country, e, x, b.RefuseLoyalty, "Вы отказались увольнять министра: {0}. Союзники обижены.");
                break;
        }
    }

    static void Refuse(World world, string country, WorldEntourage e, Intrigue x, double loyalty, string text)
    {
        var target = Who(world, x.Target!.Value);
        foreach (var id in x.People)
            Shift(world, e, id, loyalty);
        Shift(world, e, target.Id, world.Data.IntriguesBalance.RefuseThanks);
        IntrigueModel.End(world, e, x, string.Format(System.Globalization.CultureInfo.InvariantCulture, text, target.Name));
    }

    /// <summary>Срок вышел, а решения нет.</summary>
    public static void TimeOut(World world, string country, WorldEntourage e, Intrigue x)
    {
        if (x.Kind == Intrigue.Alliance)
            Refuse(world, country, e, x, world.Data.IntriguesBalance.SilenceLoyalty, "Министры так и не дождались ответа и обижены. Спор был о министре: {0}.");
        else
            IntrigueModel.End(world, e, x, "Кто выдал тайну, так и не выяснили.", world.Data.IntriguesBalance.IgnoreQuiet);
    }
}
