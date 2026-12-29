using Politeconomy.Sim.Entourage;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Engine;

/// <summary>
/// Человек из окружения в снимке. Kind и Place — кто он сейчас (<see cref="Contact"/>); Former — прежний пост у ушедшего (он может уже
/// возглавлять партию); Grudge — обида ушедшего; Leaves и LeavesTo — уйдёт ли в оппозицию, если его уволить, и в какую партию.
/// </summary>
public sealed record AssociateSnapshot(CharacterSnapshot Person, string Kind, string Place, double Ambition, string Goal, string? GoalPost, string? Former, double Grudge,
    bool Leaves, string? LeavesTo, string? WhyNoPraise, string? WhyNoPeace, string? WhyNoRecall);

/// <summary>Связь двух людей: друзья ли, почему, шанс помирить и почему мирить нельзя.</summary>
public sealed record TieSnapshot(int A, int B, bool Friends, string Text, double Chance, string? WhyNoReconcile)
{
    public bool Has(int person) => A == person || B == person;

    public int Other(int person) => A == person ? B : A;
}

/// <summary>Окружение игрока: люди, связи, сколько пунктов одобрения даёт команда, можно ли устроить перестановку, скорость подготовки законов по постам.</summary>
public sealed record EntourageSnapshot(string Country, IReadOnlyList<AssociateSnapshot> People, IReadOnlyList<TieSnapshot> Ties, double Team, string? WhyNoSwap,
    IReadOnlyDictionary<string, double> Drafting)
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
                EntourageActions.WhyNoPraise(world, a), EntourageActions.WhyNoPeace(world, a), EntourageActions.WhyNoRecall(world, a));
        }).ToList();
        var ties = e.Ties.Where(t => contacts.ContainsKey(t.A) && contacts.ContainsKey(t.B)).Select(t =>
        {
            var (a, b) = (contacts[t.A], contacts[t.B]);
            var reason = EntourageModel.Reason(data, t);
            return new TieSnapshot(t.A, t.B, reason.Kind == "friend", reason.Text, EntourageActions.ReconcileChance(world, a.Person, b.Person), EntourageActions.WhyNoReconcile(world, e, a, b));
        }).ToList();
        return new EntourageSnapshot(e.Country, people, ties, EntourageModel.Team(world, e.Country), EntourageActions.WhyNoSwap(world, e),
            world.Government![e.Country].Ministers.ToDictionary(m => m.Key, m => EntourageModel.Drafting(world, e.Country, m.Value.Id), StringComparer.Ordinal));
    }
}
