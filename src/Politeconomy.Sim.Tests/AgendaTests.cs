using Politeconomy.Sim.Agenda;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Save;

namespace Politeconomy.Sim.Tests;

public class AgendaTests
{
    static Simulation Play(string country, ulong seed = 1)
    {
        var sim = GameSetup.NewGame(TestData.Game, seed).Simulation;
        PoliticsActions.PlayAs(sim.World, country);
        return sim;
    }

    static void Set(World world, string country, string stat, double value) =>
        world[country].Stats[stat] = world[country].Stats[stat] with { Value = value };

    static AgendaTaskRecord Record(string id) => TestData.Game.Agenda.Task(id)!;

    [Fact]
    public void TargetMovesByStepRoundsAndStopsAtTheLimit()
    {
        // Инфляция 8%: сдвиг — четверть (2 п. п.), цель 6%; 3,5% — уже у предела (3%), задачи нет.
        Assert.Equal(6, AgendaModel.Target(Record("inflation"), 8));
        Assert.Equal(3, AgendaModel.Target(Record("inflation"), 4.2));
        Assert.Null(AgendaModel.Target(Record("inflation"), 3.5));
        // Рост 0,3%: шаг 1 п. п., округление вверх до 0,5 — 1,5%.
        Assert.Equal(1.5, AgendaModel.Target(Record("growth"), 0.3));
        // Дефицит −3,4% ВВП: цель −1,5% (шаг 1,5 п. п., округление в сторону цели).
        Assert.Equal(-1.5, AgendaModel.Target(Record("deficit"), -3.4));
    }

    [Fact]
    public void PlayerGetsTasksAndHintsAndNobodyElseDoes()
    {
        var sim = GameSetup.NewGame(TestData.Game, 1).Simulation;
        sim.RunUntil(new DateOnly(2026, 1, 5));
        Assert.Empty(sim.World.Agenda!.Tasks);

        PoliticsActions.PlayAs(sim.World, "DEU");
        sim.RunUntil(new DateOnly(2026, 2, 5));
        var agenda = sim.World.Agenda!;
        var b = TestData.Game.AgendaBalance;
        Assert.Equal("DEU", agenda.Country);
        Assert.InRange(agenda.Tasks.Count, b.MinTasks, b.MaxTasks);
        // Задачи от разных людей, цель в нужную сторону, срок впереди.
        Assert.Equal(agenda.Tasks.Count, agenda.Tasks.Select(t => t.Post).Distinct().Count());
        foreach (var t in agenda.Tasks)
        {
            var record = Record(t.Template);
            Assert.True(record.Up ? t.Target > t.Start : t.Target < t.Start, t.Template);
            Assert.True(t.Deadline > sim.World.Date);
        }
        Assert.Contains(sim.World.Journal, j => j.Country == "DEU" && j.Kind == "agenda" && j.Text.Contains("просит"));
        // Первая проверка подсказок только запоминает значения.
        Assert.NotEmpty(agenda.Marks);

        // Другая страна — повестка с чистого листа.
        PoliticsActions.PlayAs(sim.World, "BRA");
        sim.RunUntil(new DateOnly(2026, 3, 5));
        Assert.Equal("BRA", agenda.Country);
        Assert.All(agenda.Tasks, t => Assert.True(t.Since >= new DateOnly(2026, 2, 5)));

        // Наблюдатель — повестки нет.
        PoliticsActions.EndReign(sim.World);
        sim.RunUntil(new DateOnly(2026, 4, 5));
        Assert.Empty(agenda.Tasks);
        Assert.Null(AgendaSnapshot.Capture(sim.World));
    }

    [Fact]
    public void DoneTaskRewardsFailedTaskCosts()
    {
        var sim = Play("DEU");
        sim.RunUntil(new DateOnly(2026, 1, 5));
        var world = sim.World;
        var agenda = world.Agenda!;
        var g = world.Government!["DEU"];
        var done = agenda.Tasks[0];
        var record = Record(done.Template);
        var failed = agenda.Tasks[1];
        var failedRecord = Record(failed.Template);
        // Показатель первой задачи дошёл до цели, у второй вышел срок.
        Set(world, "DEU", record.Stat, done.Target);
        failed.Deadline = new DateOnly(2026, 2, 1);
        Set(world, "DEU", failedRecord.Stat, failed.Start);
        var popularity = g.Leader.Popularity;
        var minister = record.FromParty ? null : g.Minister(done.Post);
        var loyalty = minister?.Loyalty ?? 0;
        world.Date = new DateOnly(2026, 2, 3);
        AgendaModel.Day(world);

        Assert.Equal(AgendaStatus.Done, done.Status);
        Assert.Equal(1, done.Progress);
        Assert.Equal(AgendaStatus.Failed, failed.Status);
        Assert.Equal(1, agenda.Completed);
        Assert.Equal(1, agenda.Failed);
        Assert.Contains(done, agenda.Done);
        Assert.DoesNotContain(done, agenda.Tasks);
        var expected = Math.Clamp(popularity + record.Reward.Popularity, 1, 99);
        expected = Math.Clamp(expected - TestData.Game.AgendaBalance.FailPopularity, 1, 99);
        Assert.Equal(expected, g.Leader.Popularity, 6);
        if (minister != null && minister.Id == done.PosterId && g.Minister(failed.Post)?.Id != minister.Id)
            Assert.True(minister.Loyalty > loyalty);
        Assert.Contains(world.Journal, j => j.Kind == "agenda" && j.Text.StartsWith("Задача повестки выполнена"));
        Assert.Contains(world.Journal, j => j.Kind == "agenda" && j.Text.StartsWith("Задача повестки не выполнена"));
        // Освободились места — пришли новые задачи.
        Assert.InRange(agenda.Tasks.Count, TestData.Game.AgendaBalance.MinTasks, TestData.Game.AgendaBalance.MaxTasks);
    }

    [Fact]
    public void MinisterNoticesOilPriceJump()
    {
        var sim = Play("SAU");
        sim.RunUntil(new DateOnly(2026, 1, 13));
        var world = sim.World;
        var agenda = world.Agenda!;
        Assert.True(agenda.Marks.ContainsKey("oil_up_exporter"));
        var before = agenda.Hints.Count;
        world.Economy!.OilPrice = agenda.Marks["oil_up_exporter"] * 1.4;
        world.Date = new DateOnly(2026, 1, 26);
        // Напоминаний о сроке и выборов в первый месяц нет — подсказка о нефти.
        foreach (var t in agenda.Tasks)
            t.Reminded = true;
        world.Politics!["SAU"].NextElection = null;
        world.Politics!["SAU"].NextPresident = null;
        AgendaModel.Day(world);
        var hint = Assert.Single(agenda.Hints.Skip(before));
        Assert.Equal("finance", hint.Post);
        Assert.Contains("40%", hint.Text);
        Assert.Equal(world.Date, agenda.Hinted["oil_up_exporter"]);
        // Через две недели та же цена — подсказка не повторяется.
        world.Date = new DateOnly(2026, 2, 12);
        AgendaModel.Day(world);
        Assert.DoesNotContain(agenda.Hints.Skip(before + 1), h => h.Text.Contains("Нефть"));
    }

    [Fact]
    public void AgendaSurvivesSaveAndLoad()
    {
        var sim = Play("TUR");
        sim.RunUntil(new DateOnly(2026, 3, 1));
        var stream = new MemoryStream();
        SaveGame.Write(sim.World, stream);
        stream.Position = 0;
        var loaded = SaveGame.Read(TestData.Game, stream);
        Assert.Equal(sim.World.Agenda!.Tasks.Select(t => (t.Template, t.Target, t.Deadline)),
            loaded.Agenda!.Tasks.Select(t => (t.Template, t.Target, t.Deadline)));
        Assert.Equal(sim.World.Agenda.Marks, loaded.Agenda.Marks);
        Assert.Equal(sim.World.Agenda.Rng, loaded.Agenda.Rng);
        Assert.Equal(SaveGame.Hash(sim.World), SaveGame.Hash(loaded));
    }

    [Fact]
    public void OldSavesWithoutAgendaGetOne()
    {
        var world = GameSetup.NewGame(TestData.Game, 1).Simulation.World;
        world.Agenda = null;
        GameSetup.Resume(world);
        Assert.NotNull(world.Agenda);
    }

    [Fact]
    public void EveryTaskReadsWell()
    {
        var data = TestData.Game;
        foreach (var record in data.Agenda.Tasks)
        {
            var task = new AgendaTask { Template = record.Id, Start = 50, Target = 52, Deadline = new DateOnly(2027, 3, 1) };
            var text = Text.AgendaText.Request(data, record, task);
            Assert.DoesNotContain("{", text);
            Assert.Contains("марта 2027", text);
            Assert.StartsWith("Награда — ", Text.AgendaText.Reward(data, record.Reward));
        }
    }
}
