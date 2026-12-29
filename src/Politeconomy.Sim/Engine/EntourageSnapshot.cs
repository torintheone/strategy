using Politeconomy.Sim.Entourage;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Engine;

/// <summary>
/// Человек из окружения в снимке. Kind и Place — кто он сейчас (<see cref="Contact"/>); Former — прежний пост у ушедшего (он может уже
/// возглавлять партию); Grudge — обида ушедшего; Leaves и LeavesTo — уйдёт ли в оппозицию, если его уволить, и в какую партию.
/// </summary>
public sealed record AssociateSnapshot(CharacterSnapshot Person, string Kind, string Place, double Ambition, string Goal, string? GoalPost, string? Former, double Grudge,
    bool Leaves, string? LeavesTo, string? WhyNoPraise, string? WhyNoPeace, string? WhyNoRecall,
    string? WhyNoHeir);

/// <summary>Связь двух людей: друзья ли, почему, шанс помирить и почему мирить нельзя.</summary>
public sealed record TieSnapshot(int A, int B, bool Friends, string Text, double Chance, string? WhyNoReconcile)
{
    public bool Has(int person) => A == person || B == person;

    public int Other(int person) => A == person ? B : A;
}

/// <summary>
/// Преемник: готовность, вероятность справиться с важным делом, с какой популярностью он начнёт; почему сейчас нельзя дать дело, сменить
/// его или передать власть; Rushing — торопит вас.
/// </summary>
public sealed record HeirSnapshot(int Person, DateOnly Since, double Ready, double TaskChance, double StartPopularity, bool Rushing, string? WhyNoTask, string? WhyNoCancel, string? WhyNoHandOver);

/// <summary>
/// Интрига, о которой вы знаете. Known — известные участники (главный — первый), Companies — известные компании, More — есть ли
/// неизвестные; Strength, Growth и Odds — сила заговора, прирост в месяц и вероятность, что он удастся; Found — виновный в утечке найден.
/// </summary>
public sealed record IntrigueSnapshot(int Id, string Kind, int Stage, DateOnly Since, DateOnly? Deadline, IReadOnlyList<int> Known, IReadOnlyList<(int Id, string Name)> Companies, bool More,
    int? Target, IReadOnlyList<int> Suspects, bool Found, double Strength, double Growth, double Proof, double Odds, IReadOnlyList<IntrigueOption> Options)
{
    internal static IntrigueSnapshot Of(World world, WorldEntourage e, Intrigue x)
    {
        var plot = x.Kind == Intrigue.Plot;
        var known = plot ? IntrigueModel.Known(world, x) : 0;
        var companies = plot ? x.Companies.Take(Math.Max(0, known - 1 - x.Members.Count)).ToList() : [];
        var names = world.Companies?.Countries.GetValueOrDefault(e.Country)?.List;
        return new(x.Id, x.Kind, x.Stage, x.Since, x.Deadline,
            plot ? [.. x.People.Take(known)] : x.Kind == Intrigue.Alliance ? [.. x.People] : x.Proof >= 100 ? [x.Leader] : [],
            companies.Select(id => (id, names?.FirstOrDefault(c => c.Id == id)?.Name ?? "")).ToList(),
            plot && known < 1 + x.Members.Count + x.Companies.Count, x.Target, [.. x.Suspects], x.Kind == Intrigue.Leak && x.Proof >= 100,
            x.Strength, plot ? IntrigueModel.Growth(world, e.Country, x) : 0, x.Proof, plot ? IntrigueModel.Odds(world, e.Country, x) : 0, IntrigueActions.Options(world, e, x));
    }
}

/// <summary>Окружение игрока: люди, связи, сколько пунктов одобрения даёт команда, можно ли устроить перестановку, скорость подготовки законов по постам.</summary>
public sealed record EntourageSnapshot(string Country, IReadOnlyList<AssociateSnapshot> People, IReadOnlyList<TieSnapshot> Ties, double Team, string? WhyNoSwap,
    IReadOnlyDictionary<string, double> Drafting, HeirSnapshot? Heir, IReadOnlyList<IntrigueSnapshot> Intrigues, DateOnly? LastTerm)
{
    public AssociateSnapshot? Find(int person) => People.FirstOrDefault(p => p.Person.Id == person);

    public IEnumerable<(AssociateSnapshot Other, TieSnapshot Tie)> TiesOf(int person) =>
        Ties.Where(t => t.Has(person)).Select(t => (Find(t.Other(person)), t)).Where(x => x.Item1 != null).Select(x => (x.Item1!, x.t));

    public static EntourageSnapshot? Capture(World world)
    {
        if (EntourageModel.Of(world) is not { } e)
            return null;
        var data = world.Data;
        var contacts = EntourageModel.Contacts(world, e.Country).Where(c => e.People.ContainsKey(c.Person.Id)).DistinctBy(c => c.Person.Id).ToDictionary(c => c.Person.Id);
        var people = contacts.Values.Select(c =>
        {
            var a = e.People[c.Person.Id];
            var leaves = c.Kind is "minister" && EntourageFallout.Grudge(world, c.Person, a) >= data.EntourageBalance.LeaveGrudge;
            return new AssociateSnapshot(CharacterSnapshot.Of(c.Person, world.Date), c.Kind, c.Place, a.Ambition, a.Goal, a.GoalPost, a.FormerPost, a.Grudge,
                leaves, leaves ? EntourageFallout.NewHome(world, e.Country, c.Person)?.Id : null,
                EntourageActions.WhyNoPraise(world, a), EntourageActions.WhyNoPeace(world, a), EntourageActions.WhyNoRecall(world, a),
                HeirModel.WhyNot(world, e, c));
        }).ToList();
        var ties = e.Ties.Where(t => contacts.ContainsKey(t.A) && contacts.ContainsKey(t.B)).Select(t =>
        {
            var (a, b) = (contacts[t.A], contacts[t.B]);
            var reason = EntourageModel.Reason(data, t);
            return new TieSnapshot(t.A, t.B, reason.Kind == "friend", reason.Text, EntourageActions.ReconcileChance(world, a.Person, b.Person), EntourageActions.WhyNoReconcile(world, e, a, b));
        }).ToList();
        return new EntourageSnapshot(e.Country, people, ties, EntourageModel.Team(world, e.Country), EntourageActions.WhyNoSwap(world, e),
            world.Government![e.Country].Ministers.ToDictionary(m => m.Key, m => EntourageModel.Drafting(world, e.Country, m.Value.Id), StringComparer.Ordinal),
            CaptureHeir(world, e, contacts),
            e.Intrigues.Where(x => x.Stage > 0 && contacts.ContainsKey(x.Leader)).Select(x => IntrigueSnapshot.Of(world, e, x)).ToList(),
            Politics.Elections.TermLimited(world, world[e.Country], world.Government[e.Country].Leader) ? world.Politics?.Countries.GetValueOrDefault(e.Country)?.NextPresident : null);
    }

    static HeirSnapshot? CaptureHeir(World world, WorldEntourage e, Dictionary<int, Contact> contacts) =>
        e.Heir is { } h && contacts.GetValueOrDefault(h.Person) is { Person: var p }
            ? new(p.Id, h.Since, h.Ready, HeirModel.TaskChance(world.Data, p.Competence), HeirModel.StartPopularity(world.Data, p.Popularity, h.Ready), h.Rushing,
                HeirModel.WhyNoTask(world, h), HeirModel.WhyNoCancel(world, e), HeirModel.WhyNoHandOver(world, e))
            : null;
}
