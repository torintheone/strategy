using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Entourage;
using Politeconomy.Sim.Government;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Save;

namespace Politeconomy.Sim.Tests;

/// <summary>Окружение: цели, дружба и вражда, что бывает после увольнения, решения игрока.</summary>
public class EntourageTests
{
    const string Home = "BRA";

    static Simulation Start(string? player = Home)
    {
        var sim = GameSetup.NewGame(TestData.Game, 5).Simulation;
        if (player != null)
            Politics.PoliticsActions.PlayAs(sim.World, player);
        return sim;
    }

    static World New() => Start().World;

    static CountryGovernment Cabinet(World world) => world.Government![Home];

    static Associate Know(World world, Character p) => world.Entourage!.People[p.Id];

    /// <summary>Министр, который на увольнение обидится (или уйдёт спокойно).</summary>
    static Character Prepare(World world, string post, bool angry)
    {
        var p = Cabinet(world).Ministers[post];
        Know(world, p).Ambition = angry ? 90 : 20;
        p.Popularity = angry ? 80 : 40;
        return p;
    }

    static void Fire(World world, string post)
    {
        GovernmentActions.RequestCandidates(world, Home, post);
        Assert.True(GovernmentActions.Appoint(world, Home, post, 0));
    }

    [Fact]
    public void EveryoneHasAGoalAndMostHaveTies()
    {
        var world = New();
        var e = world.Entourage!;
        Assert.All(Cabinet(world).Ministers.Values, m => Assert.True(e.People.ContainsKey(m.Id)));
        Assert.True(e.People.Count > 22);
        Assert.InRange(e.Ties.Count(t => EntourageModel.Friends(world.Data, t)), 6, 40);
        Assert.InRange(e.Ties.Count(t => !EntourageModel.Friends(world.Data, t)), 6, 40);
        Assert.All(e.People.Keys, id => Assert.True(e.Ties.Count(t => t.Has(id)) <= TestData.Game.EntourageBalance.TiesMax));
        Assert.Equal(e.Ties.Count, e.Ties.Select(t => (t.A, t.B)).Distinct().Count());
        Assert.True(e.People.Values.Select(a => a.Goal).Distinct().Count() >= 4);
        Assert.Equal(0, EntourageModel.Team(world, Home));
    }

    [Fact]
    public void WorldWithoutPlayerIsUntouched()
    {
        var (watching, playing) = (Start(null).World, New());
        Assert.Null(watching.Entourage);
        Assert.Equal(watching.Government!.NextId, playing.Government!.NextId);
        Assert.Equal(watching.Random.State, playing.Random.State);
        Assert.Equal(watching.Politics!.Rng, playing.Politics!.Rng);
    }

    [Fact]
    public void AmbitiousMinisterLeavesForTheOpposition()
    {
        var world = New();
        var p = Prepare(world, "health", angry: true);
        var home = EntourageFallout.NewHome(world, Home, p)!;
        var momentum = home.Momentum;
        Fire(world, "health");
        var a = Know(world, p);
        Assert.Equal("health", a.FormerPost);
        Assert.True(a.Grudge >= TestData.Game.EntourageBalance.LeaveGrudge);
        Assert.Equal(home.Id, p.Party);
        Assert.True(home.Momentum > momentum);
        Assert.Contains(world.Journal, x => x.Kind == "entourage" && x.Text.Contains(p.Name));
    }

    [Fact]
    public void ModestMinisterLeavesQuietly()
    {
        var world = New();
        var p = Prepare(world, "health", angry: false);
        Fire(world, "health");
        Assert.False(world.Entourage!.People.ContainsKey(p.Id));
        Assert.DoesNotContain(world.Entourage.Ties, t => t.Has(p.Id));
    }

    [Fact]
    public void FriendsOfTheFiredAreOffendedAndRivalsAreGlad()
    {
        var world = New();
        var g = Cabinet(world);
        var (p, friend, rival) = (Prepare(world, "health", angry: false), g.Ministers["education"], g.Ministers["labor"]);
        EntourageModel.Link(world, world.Entourage!, p.Id, friend.Id, "school");
        EntourageModel.Link(world, world.Entourage!, p.Id, rival.Id, "old");
        (friend.Loyalty, rival.Loyalty) = (60, 60);
        Fire(world, "health");
        Assert.Equal(60 + TestData.Game.EntourageBalance.FiredFriends, friend.Loyalty, 1e-9);
        Assert.Equal(60 + TestData.Game.EntourageBalance.FiredRivals, rival.Loyalty, 1e-9);
    }

    [Fact]
    public void CandidatesBringTheirTies()
    {
        var world = New();
        GovernmentActions.RequestCandidates(world, Home, "finance");
        var candidates = Cabinet(world).Candidates["finance"];
        Assert.All(candidates, c => Assert.True(world.Entourage!.People.ContainsKey(c.Id)));
        var chosen = candidates[0];
        var ties = world.Entourage!.Ties.Where(t => t.Has(chosen.Id)).ToList();
        GovernmentActions.Appoint(world, Home, "finance", 0);
        Assert.All(ties.Where(t => world.Entourage.People.ContainsKey(t.Other(chosen.Id))), t => Assert.Contains(t, world.Entourage.Ties));
        Assert.All(candidates.Skip(1), c => Assert.False(world.Entourage.People.ContainsKey(c.Id)));
    }

    [Fact]
    public void QuarrelsCostApprovalAndSlowLaws()
    {
        var world = New();
        var g = Cabinet(world);
        var e = world.Entourage!;
        var ministers = g.Ministers.Values.ToList();
        e.Ties.Clear();
        EntourageModel.Link(world, e, ministers[0].Id, ministers[1].Id, "school");
        var friendly = EntourageModel.Team(world, Home);
        var fast = EntourageModel.Drafting(world, Home, ministers[0].Id);
        EntourageModel.Link(world, e, ministers[0].Id, ministers[1].Id, "old");
        Assert.True(EntourageModel.Team(world, Home) < friendly);
        Assert.True(fast < 1 && EntourageModel.Drafting(world, Home, ministers[0].Id) > 1);
        Assert.Equal(1, EntourageModel.Drafting(world, "ARG", ministers[0].Id));
    }

    [Fact]
    public void ReconciliationEndsARivalryOrFails()
    {
        var (won, lost) = (0, 0);
        for (var day = 0; day < 30; day++)
        {
            var world = Shared.Value;
            world.Date = world.Date.AddMonths(4);
            var (a, b) = (Cabinet(world).Ministers["health"], Cabinet(world).Ministers["labor"]);
            (a.Loyalty, b.Loyalty) = (50, 50);
            var tie = EntourageModel.Link(world, world.Entourage!, a.Id, b.Id, "old");
            Assert.True(EntourageActions.Reconcile(world, Home, a.Id, b.Id));
            Assert.False(EntourageActions.Reconcile(world, Home, a.Id, b.Id));
            if (world.Entourage!.Ties.Contains(tie))
                lost++;
            else
                won++;
        }
        Assert.True(won > 5 && lost > 5, $"{won} : {lost}");
    }

    static readonly Lazy<World> Shared = new(New);

    [Fact]
    public void SwapGivesTheWantedPost()
    {
        var world = New();
        var g = Cabinet(world);
        var (dreamer, holder) = (g.Ministers["health"], g.Ministers["finance"]);
        (Know(world, dreamer).Goal, Know(world, dreamer).GoalPost) = ("post", "finance");
        Know(world, holder).GoalPost = null;
        (dreamer.Loyalty, holder.Loyalty) = (50, 50);
        Assert.True(EntourageActions.Swap(world, Home, "health", "finance"));
        Assert.Same(dreamer, g.Ministers["finance"]);
        Assert.True(dreamer.Loyalty > 60 && holder.Loyalty < 45);
        Assert.Equal("service", Know(world, dreamer).Goal);
        Assert.Equal("post", EntourageModel.Between(world.Entourage!, dreamer.Id, holder.Id)!.Reason);
        Assert.False(EntourageActions.Swap(world, Home, "health", "finance"), "слишком часто");
    }

    [Fact]
    public void PraiseWorksOnceInAWhileAndAngersRivals()
    {
        var world = New();
        var (p, rival) = (Cabinet(world).Ministers["health"], Cabinet(world).Ministers["labor"]);
        EntourageModel.Link(world, world.Entourage!, p.Id, rival.Id, "old");
        var (before, other) = (p.Loyalty = 50, rival.Loyalty = 50);
        Assert.True(EntourageActions.Praise(world, Home, p.Id));
        Assert.True(p.Loyalty > before && rival.Loyalty < other);
        Assert.False(EntourageActions.Praise(world, Home, p.Id));
        Assert.False(EntourageActions.Praise(world, "ARG", rival.Id));
    }

    [Fact]
    public void FormerAllyCanBeCalmedAndBroughtBack()
    {
        var world = New();
        var p = Prepare(world, "health", angry: true);
        Fire(world, "health");
        Assert.False(EntourageActions.Recall(world, Home, p.Id), "обида ещё сильна");
        for (var i = 0; i < 4 && Know(world, p).Grudge > TestData.Game.EntourageBalance.RecallGrudge; i++)
        {
            Assert.True(EntourageActions.MakePeace(world, Home, p.Id));
            Assert.False(EntourageActions.MakePeace(world, Home, p.Id));
            world.Date = world.Date.AddMonths(7);
        }
        Assert.True(EntourageActions.Recall(world, Home, p.Id));
        Assert.Same(p, Cabinet(world).Ministers["health"]);
        Assert.Null(Know(world, p).FormerPost);
    }

    [Fact]
    public void OffendedPeopleRememberAndDisloyalOnesWalkOut()
    {
        var sim = Start();
        var world = sim.World;
        var fired = Prepare(world, "health", angry: true);
        (fired.Popularity, Know(world, fired).Ambition) = (95, 95);
        Fire(world, "health");
        var traitors = new[] { "labor", "education", "science", "transport" }.Select(x => Cabinet(world).Ministers[x]).ToList();
        foreach (var t in traitors)
            (t.Loyalty, Know(world, t).Anchor, Know(world, t).Joined) = (5, 1, world.Date.AddYears(-1));
        var seen = new HashSet<string>();
        for (var month = 0; month < 30; month++)
        {
            sim.RunUntil(world.Date.AddMonths(1));
            world.Defeat = null;
            seen.UnionWith(world.Journal.Select(x => x.Text));
        }
        Assert.Contains(seen, x => x.Contains(fired.Name) && x.Contains("ругает"));
        Assert.Contains(seen, x => x.Contains("дверью"));
        var ids = world.Entourage!.People.Keys.ToHashSet();
        Assert.All(world.Entourage.Ties, t => Assert.True(ids.Contains(t.A) && ids.Contains(t.B)));
        Assert.NotNull(EntourageSnapshot.Capture(world));
    }

    [Fact]
    public void LoadingDoesNotChangeTheFuture()
    {
        var sim = Start();
        Prepare(sim.World, "health", angry: true);
        Fire(sim.World, "health");
        sim.RunUntil(sim.World.Date.AddMonths(2));
        using var file = new MemoryStream();
        SaveGame.Write(sim.World, file);
        file.Position = 0;
        var copy = GameSetup.Resume(SaveGame.Read(TestData.Game, file));
        sim.RunUntil(sim.World.Date.AddMonths(4));
        copy.RunUntil(sim.World.Date);
        Assert.Equal(SaveGame.Hash(sim.World), SaveGame.Hash(copy.World));
    }

    [Fact]
    public void OldSaveGetsAnEntourageNextMonth()
    {
        var world = SaveGame.Restore(TestData.Game, SaveGame.Capture(New()) with { Entourage = null });
        Assert.Null(EntourageSnapshot.Capture(world));
        var sim = GameSetup.Resume(world);
        sim.RunUntil(world.Date.AddMonths(1));
        Assert.True(world.Entourage!.People.Count > 22);
    }
}
