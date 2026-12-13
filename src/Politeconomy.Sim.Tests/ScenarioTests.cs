using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Save;
using Politeconomy.Sim.Scenarios;

namespace Politeconomy.Sim.Tests;

public class ScenarioTests
{
    static Simulation Start(string scenario, string country, ulong seed = 1)
    {
        var sim = GameSetup.NewGame(TestData.Game, seed).Simulation;
        Assert.True(ScenarioModel.Start(sim.World, scenario, country));
        return sim;
    }

    static void Set(World world, string country, string stat, double value) =>
        world[country].Stats[stat] = world[country].Stats[stat] with { Value = value };

    [Fact]
    public void ThreeScenariosFromTheSpec()
    {
        var scenarios = TestData.Game.Scenarios.Scenarios;
        Assert.Equal(ScenarioGoals.All, scenarios.Select(s => s.Goal).ToList());
        Assert.All(scenarios, s => Assert.True(s.Countries.Count >= 4));
        Assert.All(scenarios, s => Assert.All(s.Countries, c => Assert.True(s.Hints?.ContainsKey(c))));
        var growth = scenarios.Single(s => s.Goal == ScenarioGoals.Growth);
        Assert.Equal((2.0, 15), (growth.Target, growth.Years));
    }

    [Fact]
    public void StartMakesThePlayerTheLeaderAndRemembersTheGoal()
    {
        var world = Start("double_gdp", "IDN").World;
        Assert.Equal("IDN", world.PlayerCountry);
        Assert.Equal("IDN", world.Reign!.Country);
        var goal = world.Goal!;
        Assert.True(goal.Active);
        Assert.Equal(world.Date.AddYears(15), goal.Deadline);
        Assert.True(goal.StartValue > 0);
        Assert.Equal(1, goal.Value, 6);
        Assert.Contains("gdp_per_capita_usd", goal.Start.Keys);
        Assert.Contains(world.Journal, j => j.Kind == "scenario" && j.Country == "IDN");
    }

    [Fact]
    public void OnlyListedCountriesAndKnownScenarios()
    {
        var world = GameSetup.NewGame(TestData.Game, 1).Simulation.World;
        Assert.False(ScenarioModel.Start(world, "double_gdp", "USA"));
        Assert.False(ScenarioModel.Start(world, "no_such", "IDN"));
        Assert.Null(world.Goal);
        Assert.Null(world.PlayerCountry);
    }

    [Fact]
    public void DebtCrisisStartsWithMarketPanic()
    {
        var world = Start("debt_crisis", "GRC").World;
        var pending = Assert.Single(world.Events!["GRC"].Pending);
        Assert.Equal("scenario_debt_crisis", pending.Event);
        Assert.Equal(world["GRC"].Stats["gov_debt_pct_gdp"].Value, world.Goal!.StartValue, 6);
        // Любой ответ на панику дорожает займы на три года.
        Assert.True(Events.EventModel.Decide(world, "GRC", pending.Id, "calm"));
        Assert.True(Laws.LawModel.Effect(world, "GRC", "spread") >= 3 - 1e-9);
    }

    [Fact]
    public void GrowthIsWonWhenRealIncomeDoubles()
    {
        var world = Start("double_gdp", "IDN").World;
        world.Economy!["IDN"].RealGdp *= 2.01;
        ScenarioModel.Day(world);
        Assert.Equal(ScenarioStatus.Won, world.Goal!.Status);
        Assert.Equal(1, world.Goal.Progress);
        Assert.Equal(world.Date, world.Goal.Ended);
        Assert.NotEmpty(world.Goal.End);
        // Решённая цель больше не меняется.
        world.Economy!["IDN"].RealGdp /= 4;
        ScenarioModel.Day(world);
        Assert.Equal(ScenarioStatus.Won, world.Goal.Status);
    }

    [Fact]
    public void GrowthIsLostAtTheDeadline()
    {
        var world = Start("double_gdp", "IDN").World;
        world.Economy!["IDN"].RealGdp *= 1.5;
        ScenarioModel.Day(world);
        Assert.True(world.Goal!.Active);
        Assert.InRange(world.Goal.Progress, 0.55, 0.62);
        world.Date = world.Goal.Deadline;
        ScenarioModel.Day(world);
        Assert.Equal(ScenarioStatus.Lost, world.Goal.Status);
        Assert.Contains("Срок вышел", world.Goal.Reason);
    }

    [Fact]
    public void LosingPowerFailsTheGoal()
    {
        var world = Start("double_gdp", "BRA").World;
        world.Defeat = new Defeat(world.Date, "BRA", "А", "Б", "В");
        ScenarioModel.Day(world);
        Assert.Equal(ScenarioStatus.Lost, world.Goal!.Status);
        Assert.Contains("выборы", world.Goal.Reason);

        world = Start("double_gdp", "BRA").World;
        PoliticsActions.EndReign(world);
        ScenarioModel.Day(world);
        Assert.Equal("Вы оставили пост.", world.Goal!.Reason);
    }

    [Fact]
    public void ElectionWonKeepsPower()
    {
        var world = Start("win_election", "ITA").World;
        var p = world.Politics!.Countries["ITA"];
        p.Elections.Add(new ElectionResult { Date = world.Date, PowerChanged = false });
        ScenarioModel.Day(world);
        Assert.Equal(ScenarioStatus.Won, world.Goal!.Status);

        world = Start("win_election", "ITA").World;
        world.Politics!.Countries["ITA"].Elections.Add(new ElectionResult { Date = world.Date, PowerChanged = true });
        ScenarioModel.Day(world);
        Assert.Equal(ScenarioStatus.Lost, world.Goal!.Status);
    }

    [Fact]
    public void DebtCrisisIsJudgedAtTheDeadline()
    {
        var world = Start("debt_crisis", "ITA").World;
        var start = world.Goal!.StartValue;
        world.Date = world.Goal.Deadline;
        Set(world, "ITA", "gov_debt_pct_gdp", start - 5);
        ScenarioModel.Day(world);
        Assert.Equal(ScenarioStatus.Won, world.Goal.Status);

        world = Start("debt_crisis", "ITA").World;
        world.Date = world.Goal!.Deadline;
        Set(world, "ITA", "gov_debt_pct_gdp", world.Goal.StartValue + 5);
        ScenarioModel.Day(world);
        Assert.Equal(ScenarioStatus.Lost, world.Goal.Status);

        world = Start("debt_crisis", "ITA").World;
        Set(world, "ITA", "defaults", world.Goal!.StartDefaults + 1);
        ScenarioModel.Day(world);
        Assert.Equal(ScenarioStatus.Lost, world.Goal.Status);
        Assert.Contains("дефолт", world.Goal.Reason);
    }

    [Fact]
    public void GoalIsSavedAndRunsDeterministically()
    {
        var a = Start("double_gdp", "TUR");
        var b = Start("double_gdp", "TUR");
        a.RunUntil(a.World.Date.AddMonths(3));
        b.RunUntil(b.World.Date.AddMonths(3));
        Assert.Equal(SaveGame.Hash(a.World), SaveGame.Hash(b.World));
        using var stream = new MemoryStream();
        SaveGame.Write(a.World, stream);
        stream.Position = 0;
        var loaded = GameSetup.Resume(SaveGame.Read(TestData.Game, stream));
        Assert.Equal(a.World.Goal!.StartValue, loaded.World.Goal!.StartValue);
        Assert.Equal(a.World.Goal.Deadline, loaded.World.Goal.Deadline);
        a.RunUntil(a.World.Date.AddMonths(2));
        loaded.RunUntil(a.World.Date);
        Assert.Equal(SaveGame.Hash(a.World), SaveGame.Hash(loaded.World));
        Assert.True(a.World.Goal.Value > 0.9);
        Assert.NotNull(ScenarioSnapshot.Capture(a.World));
    }

    // Часть 9.4: «разумный игрок» отвечает на события сразу и тратит очки штаба, а в Италии выигрывает выборы,
    // которые без игрока правящие проигрывают (как Politeconomy.Tools scenarios --player: мир с зерном по умолчанию).
    static (Simulation Sim, ScenarioGoal Goal) Italy()
    {
        var sim = GameSetup.NewGame(TestData.Game).Simulation;
        Assert.True(ScenarioModel.Start(sim.World, "win_election", "ITA"));
        return (sim, sim.World.Goal!);
    }

    [Fact]
    public void ReasonablePlayerWinsTheItalianElection()
    {
        var (sim, goal) = Italy();
        var world = sim.World;
        var spent = false;
        while (goal.Active && world.Date < goal.Deadline)
        {
            sim.RunUntil(world.Date.AddDays(1));
            ScenarioBot.Day(world);
            Assert.Empty(world.Events!.Countries["ITA"].Pending);
            var p = world.Politics!.Countries["ITA"];
            spent |= p.Campaign is { } c && c.Points < CampaignModel.PointsPerMonth(world.Data.PoliticsBalance, p.Party(c.Party)!);
        }
        Assert.True(spent);
        Assert.Equal(ScenarioStatus.Won, goal.Status);
    }

    [Fact]
    public void WithoutThePlayerTheItalianElectionIsLost()
    {
        var (sim, goal) = Italy();
        var world = sim.World;
        while (goal.Active && world.Date < goal.Deadline)
        {
            sim.RunUntil(world.Date.AddDays(1));
            foreach (var pending in world.Events!.Countries["ITA"].Pending.ToList())
                Events.EventModel.Decide(world, "ITA", pending.Id,
                    Events.EventModel.DefaultOption(world, world["ITA"], world.Data.Events.Event(pending.Event)!).Id);
        }
        Assert.Equal(ScenarioStatus.Lost, goal.Status);
    }
}
