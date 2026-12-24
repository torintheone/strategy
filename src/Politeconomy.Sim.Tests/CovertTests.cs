using Politeconomy.Sim.Diplomacy;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Events;
using Politeconomy.Sim.Intelligence;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Save;

namespace Politeconomy.Sim.Tests;

/// <summary>Тайные операции: условия, последствия каждой, раскрытие, подкупленные министры, операции ИИ, снимок и сохранение.</summary>
public class CovertTests
{
    static World New(string player)
    {
        var world = TestData.WithoutAi(3).World;
        PoliticsActions.PlayAs(world, player);
        return world;
    }

    /// <summary>Закончить операцию удачей (или раскрытием): перебираем дни, пока броски не дадут нужный итог.</summary>
    static IntelOperation Finish(World world, string country, string target, string kind, string? choice = null, bool exposed = false)
    {
        var c = world.Intelligence![country];
        c.Service = 100;
        for (var i = 0; i < 400; i++)
        {
            // Для раскрытия — самая малая сеть против сильной контрразведки, для удачи — большая против слабой.
            c.Networks[target] = exposed ? world.Data.Operations.Operation(kind)!.Network : 95;
            world.Intelligence[target].Counter = exposed ? 100 : 0;
            var relations = DiplomacyModel.Relations(world, country, target);
            c.Cooldowns.Clear();
            c.Operations.Clear();
            var before = world.Intelligence.Counts.GetValueOrDefault(kind + (exposed ? ":exposed" : ":success"));
            Assert.True(CovertOps.Start(world, country, target, kind, choice), $"{kind}: не началась");
            var op = c.Operations[^1];
            op.Until = world.Date = world.Date.AddDays(1);
            CovertEffects.Month(world);
            if (world.Intelligence.Counts.GetValueOrDefault(kind + (exposed ? ":exposed" : ":success")) > before)
            {
                if (exposed)
                    Assert.True(DiplomacyModel.Relations(world, country, target) < relations, $"{kind}: отношения не ухудшились");
                return op;
            }
        }
        throw new InvalidOperationException($"{kind}: нужный итог не выпал");
    }

    [Fact]
    public void StartNeedsNetworkSlotsAndCooldown()
    {
        var world = New("POL");
        var c = world.Intelligence!["POL"];
        c.Operations.Clear();
        c.Service = 30;
        c.Networks["BLR"] = 20;
        var data = world.Data.Operations;
        Assert.Contains("Нужна сеть", CovertOps.CanStart(world, "POL", "BLR", data.Operation(CovertOps.Protests)!).Reason);
        c.Networks["BLR"] = 80;
        c.Networks["CZE"] = 80;
        var debt = world.Economy!["POL"].Debt;
        Assert.False(CovertOps.StartByPlayer(world, "DEU", "BLR", CovertOps.Protests));
        Assert.False(CovertOps.StartByPlayer(world, "POL", "BLR", CovertOps.Sabotage, "нет такого"));
        Assert.True(CovertOps.StartByPlayer(world, "POL", "BLR", CovertOps.Protests));
        Assert.True(world.Economy["POL"].Debt > debt);
        Assert.False(CovertOps.StartByPlayer(world, "POL", "BLR", CovertOps.Sabotage)); // слабая служба ведёт одну операцию
        Assert.True(CovertOps.Cancel(world, "POL", "BLR", CovertOps.Protests));
        c.Service = 100;
        Assert.False(CovertOps.StartByPlayer(world, "POL", "CZE", CovertOps.Coup)); // демократия
        Assert.True(CovertOps.StartByPlayer(world, "POL", "BLR", CovertOps.Coup));
        c.Cooldowns[CovertOps.Sabotage + ":BLR"] = world.Date.AddMonths(3);
        Assert.Contains("недавно", CovertOps.CanStart(world, "POL", "BLR", data.Operation(CovertOps.Sabotage)!).Reason);
    }

    [Fact]
    public void BiggerNetworkMeansMoreLuckAndLessRisk()
    {
        var world = New("POL");
        var c = world.Intelligence!["POL"];
        var op = world.Data.Operations.Operation(CovertOps.Sabotage)!;
        (double Risk, double Luck) At(double size)
        {
            c.Networks["BLR"] = size;
            return (CovertOps.ExposeRisk(world, "POL", "BLR", op), CovertOps.Choices(world, "POL", "BLR", op)[0].Success);
        }
        var (small, large) = (At(50), At(90));
        Assert.True(large.Risk < small.Risk && large.Luck > small.Luck);
    }

    [Fact]
    public void StolenTechnologyIsHalfDone()
    {
        var world = New("IND");
        var op = Finish(world, "IND", "USA", CovertOps.StealTech);
        var tech = world.Data.Science.Technologies.First(t => t.Id == op.Choice);
        Assert.Contains(tech.Id, world.Science!["USA"].Researched);
        var cost = Science.ScienceModel.Cost(world, world["IND"], tech);
        Assert.InRange(world.Science["IND"].Progress[tech.Id] / cost, 0.45, 0.96);
        Assert.DoesNotContain(tech.Id, world.Science["IND"].Researched);
    }

    [Fact]
    public void DisinformationSpoilsRelationsOfOthers()
    {
        var world = New("RUS");
        var before = DiplomacyModel.Relations(world, "DEU", "POL");
        var mine = DiplomacyModel.Relations(world, "RUS", "DEU");
        Finish(world, "RUS", "DEU", CovertOps.Disinformation, "POL");
        Assert.True(DiplomacyModel.Relations(world, "DEU", "POL") < before - 5);
        Assert.InRange(DiplomacyModel.Relations(world, "RUS", "DEU"), mine - 40, mine + 1);
    }

    [Fact]
    public void SponsoredPartyGainsAndIsGrateful()
    {
        var world = New("RUS");
        var p = world.Politics!["DEU"];
        p.NextElection = world.Date.AddMonths(8);
        var party = p.Parties.First(x => !x.Ruling);
        var momentum = party.Momentum;
        Finish(world, "RUS", "DEU", CovertOps.Election, party.Id);
        Assert.Equal(momentum + world.Data.CovertBalance.ElectionMomentum, party.Momentum, 6);
        var before = DiplomacyModel.Relations(world, "RUS", "DEU");
        world.Government!["DEU"].Leader.Party = party.Id;
        CovertEffects.Month(world);
        Assert.Empty(world.Intelligence!["RUS"].Sponsored);
        Assert.True(DiplomacyModel.Relations(world, "RUS", "DEU") > before);
        p.NextElection = p.NextPresident = null;
        world.Intelligence["RUS"].Cooldowns.Clear();
        Assert.False(CovertOps.Start(world, "RUS", "DEU", CovertOps.Election));
    }

    [Fact]
    public void ProtestsAndSabotageHurtTheTarget()
    {
        var world = New("USA");
        world.Politics!["IRN"].Protests.Clear();
        Finish(world, "USA", "IRN", CovertOps.Protests);
        Assert.Contains(world.Politics["IRN"].Protests, x => x.Cause == "foreign" && x.Stage >= 1);

        var capacity = world.Energy!["IRN"].Capacity.Sum();
        Finish(world, "USA", "IRN", CovertOps.Sabotage, CovertOps.PowerPlants);
        Assert.InRange(world.Energy["IRN"].Capacity.Sum() / capacity, 0.85, 0.99);
        var ports = world.Data.Infrastructure.Types.FindIndex(t => t.Id == "ports");
        var condition = world.Infrastructure!["IRN"].Condition[ports];
        Finish(world, "USA", "IRN", CovertOps.Sabotage, "ports");
        Assert.True(world.Infrastructure["IRN"].Condition[ports] < condition);
    }

    [Fact]
    public void BribedMinisterFeedsDossierUntilHeLeaves()
    {
        var world = New("USA");
        var c = world.Intelligence!["USA"];
        var op = Finish(world, "USA", "IRN", CovertOps.Bribe);
        var mole = c.Moles["IRN"];
        Assert.Equal(op.Person, mole.Person);
        Assert.False(CovertOps.Start(world, "USA", "IRN", CovertOps.Bribe)); // второй не нужен
        c.Dossiers.Clear();
        world.Intelligence["IRN"].Counter = 0;
        for (var i = 0; i < 3; i++)
        {
            world.Date = world.Date.AddMonths(1);
            CovertEffects.Month(world);
        }
        Assert.True(c.Dossiers.ContainsKey("IRN"));
        // Контрразведка раскрыла: министр в отставке, отношения хуже.
        var before = DiplomacyModel.Relations(world, "USA", "IRN");
        world.Intelligence["IRN"].Counter = 100;
        for (var i = 0; i < 600 && c.Moles.Count > 0; i++)
        {
            world.Date = world.Date.AddDays(1);
            CovertEffects.Month(world);
        }
        Assert.Empty(c.Moles);
        Assert.NotEqual(mole.Person, world.Government!["IRN"].Ministers[mole.Post].Id);
        Assert.True(DiplomacyModel.Relations(world, "USA", "IRN") < before);
    }

    [Fact]
    public void CoupChangesPowerAndExposedCoupBreaksEverything()
    {
        var world = New("USA");
        var leader = world.Government!["BLR"].Leader.Name;
        Finish(world, "USA", "BLR", CovertOps.Coup);
        Assert.NotEqual(leader, world.Government["BLR"].Leader.Name);
        Assert.Contains(world.Politics!["BLR"].Changes, x => x.Kind is "military_coup" or "palace_coup");

        world = New("RUS");
        world.Diplomacy!.Sanctions.RemoveAll(s => s.By == "KAZ" && s.Target == "RUS");
        world.Diplomacy.Treaties.Add(new Treaty("KAZ", "RUS", "investment", world.Date));
        Finish(world, "RUS", "KAZ", CovertOps.Coup, exposed: true);
        Assert.Equal("full", DiplomacyModel.SanctionLevel(world, "KAZ", "RUS"));
        Assert.DoesNotContain(world.Diplomacy.Treaties, t => t.Involves("RUS") && t.Involves("KAZ"));
        Assert.True(CovertOps.HasPretext(world, "KAZ", "RUS"));
        Assert.False(CovertOps.HasPretext(world, "RUS", "KAZ"));
        Assert.Contains(world.News!.Items, n => n.Source == "spy_scandal");
    }

    [Theory]
    [InlineData(CovertOps.StealTech, "foreign_spies_caught")]
    [InlineData(CovertOps.Protests, "foreign_meddling")]
    [InlineData(CovertOps.Sabotage, "foreign_saboteurs")]
    public void PlayerDecidesWhenForeignAgentsAreCaught(string kind, string expected)
    {
        var world = New("USA");
        Finish(world, "CHN", "USA", kind, exposed: true);
        var pending = Assert.Single(world.Events!["USA"].Pending);
        Assert.Equal(expected, pending.Event);
        Assert.Equal("CHN", pending.Partner);
        Assert.Contains(pending.Why, x => x.Contains("Сорвана операция"));
        Assert.Contains(world.Intelligence!["USA"].Caught, x => x.Country == "CHN" && x.Operation != null);
        var before = DiplomacyModel.Relations(world, "USA", "CHN");
        var option = world.Data.Events.Event(expected)!.Options.First(o => o.Relations is { Value: < 0 });
        Assert.True(EventModel.Decide(world, "USA", pending.Id, option.Id));
        Assert.True(DiplomacyModel.Relations(world, "USA", "CHN") < before);
    }

    [Fact]
    public void AiRunsOperationsButNoCoupAgainstThePlayer()
    {
        var sim = GameSetup.NewGame(TestData.Game, 5).Simulation;
        var world = sim.World;
        PoliticsActions.PlayAs(world, "BLR");
        world.Intelligence!["USA"].Networks["BLR"] = 95;
        world.Intelligence["USA"].Operations.Clear();
        Assert.Contains("игрока", CovertOps.CanStart(world, "USA", "BLR", world.Data.Operations.Operation(CovertOps.Coup)!).Reason);
        sim.RunUntil(world.Date.AddYears(1));
        var running = world.Intelligence.Countries.Where(c => c.Key != "BLR").Sum(c => CovertOps.Running(c.Value));
        Assert.True(running + world.Intelligence.Counts.Where(x => x.Key.EndsWith(":finished", StringComparison.Ordinal)).Sum(x => x.Value) >= 5);
        foreach (var (id, c) in world.Intelligence.Countries)
            Assert.All(c.Operations.Where(CovertOps.IsCovert), o => Assert.False(id != "BLR" && DiplomacyModel.Allies(world, id, o.Target) && o.Since == world.Date));

        // Сохранение: операции, кроты и поводы к войне на месте, и мир идёт дальше так же.
        world.Intelligence["USA"].Moles["CHN"] = new Mole { Post = "finance", Person = world.Government!["CHN"].Ministers["finance"].Id, Name = "Имя", Since = world.Date };
        world.Intelligence.Pretexts.Add(new WarPretext("POL", "BLR", world.Date.AddMonths(12)));
        using var stream = new MemoryStream();
        SaveGame.Write(world, stream);
        stream.Position = 0;
        var loaded = SaveGame.Read(TestData.Game, stream);
        var other = GameSetup.Resume(loaded);
        Assert.Equal(SaveGame.Hash(world), SaveGame.Hash(loaded));
        sim.RunUntil(world.Date.AddMonths(4));
        other.RunUntil(loaded.Date.AddMonths(4));
        Assert.Equal(SaveGame.Hash(world), SaveGame.Hash(loaded));
    }

    [Fact]
    public void SnapshotShowsOperations()
    {
        var world = New("IND");
        var c = world.Intelligence!["IND"];
        c.Service = 100;
        c.Networks["CHN"] = 60;
        c.Networks["BRA"] = 5;
        Assert.True(CovertOps.Start(world, "IND", "CHN", CovertOps.StealTech));
        var s = IntelligenceSnapshot.Capture(world)!;
        Assert.Equal(CovertOps.Kinds.Count, s.Targets["CHN"].Covert.Count);
        Assert.Empty(s.Targets["BRA"].Covert);
        Assert.Contains(s.Operations, o => o.Target == "CHN" && o.Choice.Length > 0);
        var sabotage = s.Targets["CHN"].Covert.First(o => o.Id == CovertOps.Sabotage);
        Assert.True(sabotage.Can && sabotage.Choices.Count > 3 && sabotage.CostUsd > 0);
        Assert.Contains("70", s.Targets["CHN"].Covert.First(o => o.Id == CovertOps.Coup).Reason);
    }
}
