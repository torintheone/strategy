using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Entourage;
using Politeconomy.Sim.Government;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Save;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Tests;

/// <summary>Преемник, заговоры, утечки и союзы министров.</summary>
public class IntrigueTests
{
    const string Home = "BRA";

    static readonly Data.IntriguesBalance B = TestData.Game.IntriguesBalance;

    static Simulation Start(string country = Home)
    {
        var sim = GameSetup.NewGame(TestData.Game, 5).Simulation;
        PoliticsActions.PlayAs(sim.World, country);
        return sim;
    }

    static World New() => Start().World;

    static Character Minister(World world, string post) => world.Government![Home].Ministers[post];

    static double Leader(World world) => world.Government![Home].Leader.Popularity;

    static Intrigue Plot(World world, double proof, double strength = 50, params string[] members)
    {
        var e = world.Entourage!;
        // Проверяется сама интрига, а не случайная дружба участников.
        e.Ties.Clear();
        var x = IntrigueModel.Start(world, e, Intrigue.Plot, Minister(world, "finance").Id);
        (x.Stage, x.Proof, x.Strength) = (1, proof, strength);
        x.Members.AddRange(members.Select(m => Minister(world, m).Id));
        return x;
    }

    [Fact]
    public void HeirIsTrainedAndCannotBeChangedAtOnce()
    {
        var world = New();
        var (heir, envious) = (Minister(world, "health"), Minister(world, "finance"));
        world.Entourage!.Ties.Clear();
        world.Entourage.People[envious.Id].Goal = "top";
        (heir.Loyalty, envious.Loyalty) = (50, 50);
        Assert.True(HeirModel.Name(world, Home, heir.Id));
        Assert.Equal(50 + B.HeirLoyalty, heir.Loyalty, 1e-9);
        Assert.Equal(50 + B.HeirEnvy, envious.Loyalty, 1e-9);
        Assert.False(HeirModel.Name(world, Home, envious.Id), "слишком часто");
        Assert.True(HeirModel.Task(world, Home));
        Assert.True(world.Entourage.Heir!.Ready > B.ReadyStart);
        Assert.False(HeirModel.Task(world, Home), "слишком часто");
        Assert.False(HeirModel.HandOver(world, Home), "ещё не готов");
    }

    [Fact]
    public void HandingOverKeepsTheTeamAndTheGame()
    {
        var world = New();
        var heir = Minister(world, "health");
        var g = world.Government![Home];
        var others = g.Ministers.Values.Where(m => m != heir).ToList();
        var party = g.Leader.Party;
        HeirModel.Name(world, Home, heir.Id);
        world.Entourage!.Heir!.Ready = 90;
        g.Leader.Since = world.Date.AddYears(-3);
        var ties = world.Entourage.Ties.Count(t => !t.Has(heir.Id));
        heir.Popularity = 50;
        Assert.True(HeirModel.HandOver(world, Home));
        Assert.Same(heir, g.Leader);
        Assert.Equal(party, heir.Party);
        Assert.Equal(50 + B.TakeReady * 40, heir.Popularity, 1e-9);
        Assert.Null(world.Defeat);
        Assert.All(others, m => Assert.Contains(m, g.Ministers.Values));
        Assert.DoesNotContain(heir, g.Ministers.Values);
        Assert.True(world.Entourage.Ties.Count >= ties, "отношения остались");
        Assert.Null(world.Entourage.Heir);
        Assert.Equal(heir.Id, world.Entourage.Leader);
        Assert.False(world.Entourage.People.ContainsKey(heir.Id));
    }

    [Fact]
    public void GovernorCanTakeOver()
    {
        var world = New();
        var c = EntourageModel.Contacts(world, Home).First(x => x.Kind == "governor");
        c.Person.Party = null;
        Assert.True(HeirModel.Name(world, Home, c.Person.Id));
        world.Entourage!.Heir!.Ready = 90;
        world.Government![Home].Leader.Since = world.Date.AddYears(-3);
        Assert.True(HeirModel.HandOver(world, Home));
        Assert.Same(c.Person, world.Government[Home].Leader);
        Assert.NotSame(c.Person, Regions.GovernorModel.Of(world, c.Place)!.Person);
    }

    [Fact]
    public void HeirRunsWhenTermsAreOver()
    {
        var world = New();
        var heir = Minister(world, "health");
        HeirModel.Name(world, Home, heir.Id);
        world.Laws![Home].Current["term_limits"] = "one";
        world.Government![Home].Leader.Terms = 3;
        Assert.NotNull(EntourageSnapshot.Capture(world)!.LastTerm);
        var result = Elections.HoldPresident(world, world[Home]);
        Assert.Contains(heir.Name, result.Candidates.Values);
        Assert.DoesNotContain(heir, world.Government[Home].Ministers.Values);
        if (result.PowerChanged)
            Assert.Same(heir, world.Politics![Home].Parties.First(p => p.Leader == heir).Leader);
        else
            Assert.Same(heir, world.Government[Home].Leader);
    }

    [Fact]
    public void FiringTheHeirLeavesNoHeir()
    {
        var world = New();
        var heir = Minister(world, "health");
        var calm = EntourageFallout.Grudge(world, heir, world.Entourage!.People[heir.Id]);
        HeirModel.Name(world, Home, heir.Id);
        Assert.True(EntourageFallout.Grudge(world, heir, world.Entourage.People[heir.Id]) > calm);
        GovernmentActions.RequestCandidates(world, Home, "health");
        GovernmentActions.Appoint(world, Home, "health", 0);
        Assert.Null(world.Entourage.Heir);
    }

    [Fact]
    public void ProofRevealsNamesAndExposureEndsThePlot()
    {
        var world = New();
        var x = Plot(world, 0, 50, "labor", "defense");
        Assert.Equal(0, IntrigueModel.Known(world, x));
        Assert.DoesNotContain(IntrigueActions.Options(world, world.Entourage!, x), o => o.Choice is "expose" or "talk");
        Assert.True(IntrigueActions.Decide(world, Home, x.Id, "search"));
        Assert.True(x.Proof > 0);
        Assert.False(IntrigueActions.Decide(world, Home, x.Id, "search"), "слишком часто");
        x.Proof = 100;
        Assert.Equal(3, IntrigueModel.Known(world, x));
        var (plotter, before) = (Minister(world, "finance"), Leader(world));
        Assert.True(IntrigueActions.Decide(world, Home, x.Id, "expose"));
        Assert.Empty(world.Entourage!.Intrigues);
        Assert.NotSame(plotter, Minister(world, "finance"));
        Assert.True(Leader(world) > before);
    }

    [Fact]
    public void SpyInThePlotFindsNothing()
    {
        var world = New();
        var x = Plot(world, 10, 50, "intelligence");
        Assert.True(IntrigueActions.Decide(world, Home, x.Id, "search"));
        Assert.Equal(10, x.Proof);
    }

    [Fact]
    public void WeakAccusationBackfires()
    {
        var world = New();
        var x = Plot(world, B.ProofLeader, 50, "labor", "defense");
        var failed = false;
        for (var i = 0; i < 12 && !failed; i++)
        {
            var before = Leader(world);
            if (!IntrigueActions.Decide(world, Home, x.Id, "expose") || !world.Entourage!.Intrigues.Contains(x))
                x = Plot(world, B.ProofLeader, 50, "labor", "defense");
            else
            {
                failed = true;
                Assert.True(Leader(world) < before);
                Assert.True(x.Strength > 50);
            }
            world.Date = world.Date.AddDays(1);
        }
        Assert.True(failed);
    }

    [Fact]
    public void PromiseOfPowerStopsThePlot()
    {
        var world = New();
        var x = Plot(world, 60, 80, "labor");
        Minister(world, "finance").Party = world.Government![Home].Leader.Party;
        Assert.True(IntrigueActions.Decide(world, Home, x.Id, "heir"));
        Assert.Empty(world.Entourage!.Intrigues);
        Assert.Equal(Minister(world, "finance").Id, world.Entourage.Heir!.Person);
    }

    [Fact]
    public void PersuadedMembersLeave()
    {
        var world = New();
        var x = Plot(world, 100, 50, "labor", "defense");
        var labor = Minister(world, "labor");
        for (var i = 0; i < 20 && x.Members.Contains(labor.Id); i++)
        {
            Assert.True(IntrigueActions.Decide(world, Home, x.Id, "talk", labor.Id));
            world.Date = world.Date.AddMonths(1);
        }
        Assert.DoesNotContain(labor.Id, x.Members);
        Assert.Contains(x, world.Entourage!.Intrigues);
    }

    [Fact]
    public void StrongPlotCanTakePowerOrFail()
    {
        var (won, lost) = (0, 0);
        for (var day = 0; day < 12 && (won == 0 || lost == 0); day++)
        {
            var world = New();
            world.Date = world.Date.AddDays(day);
            var x = Plot(world, 0, 100, "labor", "defense", "health", "education");
            var (plotter, party) = (Minister(world, "finance"), world.Government![Home].Leader.Party);
            IntrigueModel.Act(world, Home, world.Entourage!, x, IntrigueModel.Own(world, Home).ToDictionary(c => c.Person.Id, c => c.Person));
            Assert.Empty(world.Entourage!.Intrigues);
            Assert.NotSame(plotter, Minister(world, "finance"));
            if (world.Defeat != null)
            {
                won++;
                Assert.Equal("plot", world.Defeat.Reason);
                Assert.Same(plotter, world.Government[Home].Leader);
                Assert.Equal(party, plotter.Party);
            }
            else
                lost++;
        }
        Assert.True(won > 0 && lost > 0, $"{won} : {lost}");
    }

    [Fact]
    public void LeakerCanBeFoundOrAnInnocentOffended()
    {
        var world = New();
        world.Entourage!.Ties.Clear();
        var guilty = Minister(world, "labor");
        var before = Leader(world);
        var x = IntrigueModel.Leak(world, Home, world.Entourage, guilty.Id);
        Assert.Equal(before + B.LeakLeader, Leader(world), 1e-9);
        Assert.Equal(3, x.Suspects.Count);
        Assert.Contains(guilty.Id, x.Suspects);
        Assert.False(EntourageSnapshot.Capture(world)!.Intrigues.Single().Found);
        var innocent = EntourageModel.Contacts(world, Home).First(c => c.Person.Id == x.Suspects.First(s => s != guilty.Id)).Person;
        innocent.Loyalty = 60;
        Assert.True(IntrigueActions.Decide(world, Home, x.Id, "accuse", innocent.Id));
        Assert.Equal(60 + B.AccuseWrong, innocent.Loyalty, 1e-9);
        Assert.Empty(world.Entourage.Intrigues);

        var second = IntrigueModel.Leak(world, Home, world.Entourage, guilty.Id);
        second.Proof = 100;
        Assert.True(IntrigueActions.Decide(world, Home, second.Id, "punish"));
        Assert.NotSame(guilty, Minister(world, "labor"));
    }

    [Theory]
    [InlineData("yield")]
    [InlineData("refuse")]
    [InlineData("reconcile")]
    [InlineData(null)]
    public void AllianceAgainstAMinisterIsAnswered(string? choice)
    {
        var world = New();
        var e = world.Entourage!;
        var (a, b, target) = (Minister(world, "labor"), Minister(world, "health"), Minister(world, "finance"));
        e.Ties.Clear();
        EntourageModel.Link(world, e, a.Id, target.Id, "old");
        (a.Loyalty, b.Loyalty, target.Loyalty) = (50, 50, 50);
        var x = IntrigueModel.Unite(world, Home, e, a.Id, b.Id, target.Id);
        if (choice == null)
            IntrigueActions.TimeOut(world, Home, e, x);
        else
            Assert.True(IntrigueActions.Decide(world, Home, x.Id, choice));
        Assert.Empty(e.Intrigues);
        Assert.Equal(choice == "yield", Minister(world, "finance") != target);
        if (choice != "reconcile")
            Assert.Equal(choice == "yield", a.Loyalty > 50 && b.Loyalty > 50);
    }

    [Fact]
    public void EveryChoiceHasWords()
    {
        var world = New();
        var e = world.Entourage!;
        var company = world.Companies![Home].List.First(c => c.Ownership == Companies.Company.State).Id;
        Plot(world, 100, 50, "labor").Companies.Add(company);
        IntrigueModel.Leak(world, Home, e, Minister(world, "health").Id);
        IntrigueModel.Unite(world, Home, e, Minister(world, "labor").Id, Minister(world, "health").Id, Minister(world, "defense").Id);
        var all = EntourageSnapshot.Capture(world)!;
        Assert.Equal(3, all.Intrigues.Count);
        foreach (var x in all.Intrigues)
        {
            Assert.DoesNotContain("{", EntourageText.Intrigue(TestData.Game, all, x));
            foreach (var o in x.Options)
            {
                var (name, text) = EntourageText.Choice(TestData.Game, all, x, o);
                Assert.False(name.Contains('{') || name.EndsWith(": ", StringComparison.Ordinal) || string.IsNullOrWhiteSpace(text), name);
            }
        }
        Assert.True(IntrigueActions.Decide(world, Home, all.Intrigues[0].Id, "director", company));
        Assert.Empty(e.Intrigues[0].Companies);
    }

    [Fact]
    public void LoadingDoesNotChangeTheFuture()
    {
        var sim = Start();
        Minister(sim.World, "finance").Loyalty = 30;
        Plot(sim.World, 30, 60, "labor", "defense");
        HeirModel.Name(sim.World, Home, Minister(sim.World, "health").Id);
        using var file = new MemoryStream();
        SaveGame.Write(sim.World, file);
        file.Position = 0;
        var copy = GameSetup.Resume(SaveGame.Read(TestData.Game, file));
        sim.RunUntil(sim.World.Date.AddMonths(3));
        copy.RunUntil(sim.World.Date);
        Assert.NotNull(sim.World.Entourage!.Heir);
        Assert.Equal(SaveGame.Hash(sim.World), SaveGame.Hash(copy.World));
    }
}
