using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Laws;
using Politeconomy.Sim.Military;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Save;

namespace Politeconomy.Sim.Tests;

/// <summary>Решения на войне: приказы по направлениям, главный удар, мобилизация, военное положение, сводка ставки, экран.</summary>
public class WarCommandTests
{
    /// <summary>Россия нападает на Украину; игрок — player; до начала боёв — приказы setup.</summary>
    static (Simulation Sim, War War) Start(string player, Action<World, War>? setup = null)
    {
        var sim = TestData.WithoutAi(3);
        var world = sim.World;
        world.PlayerCountry = player;
        var war = WarModel.Declare(world, "RUS", "UKR")!;
        setup?.Invoke(world, war);
        return (sim, war);
    }

    static double Progress(World world, War war, string holder) =>
        war.Front.Where(kv => world.RegionById(kv.Key)!.Controller == holder).Sum(kv => kv.Value);

    static void Months(Simulation sim, int months) => sim.RunUntil(sim.World.Date.AddMonths(months));

    [Fact]
    public void DefendingStopsAttackAndSavesSoldiers()
    {
        var (a, warA) = Start("RUS");
        var (b, warB) = Start("RUS", (w, war) => Assert.True(WarCommand.Order(w, "RUS", war.Id, "UKR", WarCommand.Defend)));
        Assert.Equal(WarCommand.Defend, WarCommand.Stance(warB, 1, "UKR"));
        Months(a, 3);
        Months(b, 3);
        Assert.True(Progress(a.World, warA, "UKR") > 0, "без приказа Россия наступает");
        Assert.Equal(0, Progress(b.World, warB, "UKR"));
        Assert.True(warB.AttackerLosses < warA.AttackerLosses * 0.8, $"{warB.AttackerLosses} против {warA.AttackerLosses}");
        Assert.True(b.World.War!.Armies["RUS"].Exhaustion < a.World.War!.Armies["RUS"].Exhaustion);
    }

    [Fact]
    public void WithdrawingLetsEnemyAdvanceButSavesSoldiers()
    {
        var (a, warA) = Start("UKR");
        var (b, warB) = Start("UKR", (w, war) => Assert.True(WarCommand.Order(w, "UKR", war.Id, "RUS", WarCommand.Withdraw)));
        Months(a, 2);
        Months(b, 2);
        Assert.True(Progress(b.World, warB, "UKR") > Progress(a.World, warA, "UKR"));
        Assert.True(warB.DefenderLosses < warA.DefenderLosses);
        // Приказ противнику не отдать, и чужой войной не командовать.
        Assert.False(WarCommand.Order(b.World, "UKR", warB.Id, "POL", WarCommand.Defend));
        Assert.False(WarCommand.Order(b.World, "RUS", warB.Id, "UKR", WarCommand.Defend));
    }

    [Fact]
    public void MainStrikeConcentratesForces()
    {
        var (a, warA) = Start("RUS");
        var world = a.World;
        // Спорный регион Украины на фронте: туда наступают и без приказа, с главным ударом — быстрее.
        var region = WarCommand.FrontOf(world, warA, 1).First(r => warA.Goal.Contains(r.Id) && r.Controller == "UKR").Id;
        var (b, warB) = Start("RUS", (w, war) => Assert.True(WarCommand.SetStrike(w, "RUS", war.Id, region)));
        Assert.False(WarCommand.SetStrike(b.World, "RUS", warB.Id, b.World.Regions.First(r => r.Controller == "RUS").Id));
        Assert.Equal(region, WarCommand.StrikeOf(warB, 1));
        Months(a, 1);
        Months(b, 1);
        Assert.True(warB.Front.GetValueOrDefault(region) > warA.Front.GetValueOrDefault(region) || b.World.RegionById(region)!.Controller == "RUS",
            $"{region}: {warB.Front.GetValueOrDefault(region)} / {warA.Front.GetValueOrDefault(region)}; " + string.Join(", ", warA.Front.Select(kv => $"{kv.Key}={kv.Value:0}")));
    }

    [Fact]
    public void MobilizationHasAPrice()
    {
        var (a, _) = Start("RUS");
        var (b, _) = Start("RUS", (w, _) => Assert.True(WarCommand.Mobilize(w, "RUS", 2)));
        var (c, _) = Start("RUS", (w, _) => Assert.True(WarCommand.Mobilize(w, "RUS", 0)));
        Months(a, 4);
        Months(b, 4);
        Months(c, 4);
        var (partial, general, none) = (a.World.War!.Armies["RUS"], b.World.War!.Armies["RUS"], c.World.War!.Armies["RUS"]);
        Assert.True(general.Soldiers > partial.Soldiers && partial.Soldiers > none.Soldiers);
        Assert.True(none.Soldiers <= none.Base);
        Assert.True(general.Fled > partial.Fled && partial.Fled > 0 && none.Fled == 0);
        Assert.True(general.Output < partial.Output);
        Assert.True(general.Mood[0] < partial.Mood[0]);
        Assert.Equal(2, WarCommand.Mobilization(b.World, "RUS"));
        Assert.False(WarCommand.Mobilize(b.World, "UKR", 2)); // не игрок
    }

    [Fact]
    public void MartialLawOnlyInWarAndLiftedAfter()
    {
        var sim = TestData.WithoutAi(3);
        var world = sim.World;
        world.PlayerCountry = "UKR";
        var law = TestData.Game.Law(WarCommand.MartialLaw);
        Assert.True(law.Wartime);
        Assert.False(LawActions.Propose(world, "UKR", law.Id, WarCommand.Martial));
        var war = WarModel.Declare(world, "RUS", "UKR")!;
        Assert.True(LawActions.Propose(world, "UKR", law.Id, WarCommand.Martial));
        // Закон принят — выборы на войне откладываются.
        var laws = world.Laws!["UKR"];
        laws.Bills.Clear();
        laws.Current[law.Id] = WarCommand.Martial;
        LawModel.Recompute(world.Data, laws, world.Date);
        Assert.True(WarCommand.IsMartial(world, "UKR"));
        var p = world.Politics!["UKR"];
        p.NextElection = world.Date;
        Assert.True(WarCommand.PostponeElections(world, "UKR", p));
        Assert.True(p.NextElection > world.Date.AddMonths(5));
        // Конец войны — закон снимается сам.
        WarModel.End(world, war, "Перемирие.");
        WarCommand.Month(world);
        Assert.False(WarCommand.IsMartial(world, "UKR"));
        Assert.False(WarCommand.PostponeElections(world, "UKR", p));
    }

    [Fact]
    public void HeadquartersReportsWeekly()
    {
        var (sim, war) = Start("UKR");
        sim.RunUntil(sim.World.Date.AddDays(15));
        var reports = sim.World.News!.Items.Where(n => n.Source == "war_hq").ToList();
        Assert.InRange(reports.Count, 2, 3);
        Assert.All(reports, r => Assert.StartsWith("Сводка ставки", r.Text));
        Assert.Contains("соотношение сил", WarHq.Summary(sim.World, war, "UKR", 2));
    }

    [Fact]
    public void WarRoomShowsDirectionsAndSurvivesSave()
    {
        var (sim, war) = Start("RUS", (w, war) =>
        {
            WarCommand.Order(w, "RUS", war.Id, "UKR", WarCommand.Defend);
            WarCommand.Mobilize(w, "RUS", 2);
        });
        Months(sim, 1);
        var world = sim.World;
        var room = WarRoomSnapshot.Capture(world)!;
        Assert.True(room.AtWar);
        Assert.Equal(2, room.Mobilization);
        Assert.True(room.MobilizationChosen && room.OutputLoss > 0 && room.MoodLoss > 0);
        var front = Assert.Single(room.Wars);
        Assert.Equal("UKR", front.Enemy);
        Assert.Contains(front.Directions, d => d.Enemy == "UKR" && d.Stance == WarCommand.Defend);
        Assert.NotEmpty(front.Targets);
        Assert.NotEmpty(front.Threatened);

        using var stream = new MemoryStream();
        SaveGame.Write(world, stream);
        stream.Position = 0;
        var loaded = SaveGame.Read(TestData.Game, stream);
        Assert.Equal(SaveGame.Hash(world), SaveGame.Hash(loaded));
        Assert.Equal(WarCommand.Defend, WarCommand.Stance(loaded.War!.Wars.Single(), 1, "UKR"));
        Assert.Equal(2, loaded.War.Armies["RUS"].Mobilization);
    }
}
