using Politeconomy.Sim.Ai;
using Politeconomy.Sim.Diplomacy;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Events;
using Politeconomy.Sim.Military;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Save;

namespace Politeconomy.Sim.Tests;

/// <summary>Вокруг фронта: командующий, помощь чужой войне и блокада, учения и базы, приказы ИИ, военные события, экран.</summary>
public class WarSupportTests
{
    static Simulation New(string? player)
    {
        var sim = TestData.WithoutAi(3);
        sim.World.PlayerCountry = player;
        return sim;
    }

    static void Months(Simulation sim, int months) => sim.RunUntil(sim.World.Date.AddMonths(months));

    static double Progress(World world, War war, string holder) =>
        war.Front.Where(kv => world.RegionById(kv.Key)!.Controller == holder).Sum(kv => kv.Value);

    [Fact]
    public void EveryArmyHasACommanderWithItsOwnRandom()
    {
        var a = New(null).World;
        var b = New(null).World;
        Assert.All(a.Countries, c => Assert.NotNull(CommanderModel.Of(a, c.Id)));
        var x = CommanderModel.Of(a, "RUS")!;
        Assert.Equal(x.Person.Name, CommanderModel.Of(b, "RUS")!.Person.Name);
        Assert.InRange(x.Talent, 5, 95);
        Assert.True(x.Person.Id >= CommanderModel.IdBase);
        // В мире никто не опасен: известность на старте ниже порога.
        Assert.All(a.Countries, c => Assert.Equal(0, CommanderModel.Danger(a, c.Id)));
    }

    [Fact]
    public void TalentedCommanderWinsBattles()
    {
        War Run(Simulation sim, double talent)
        {
            CommanderModel.Of(sim.World, "RUS")!.Person.Competence = talent;
            var war = WarModel.Declare(sim.World, "RUS", "UKR")!;
            Months(sim, 3);
            return war;
        }
        var (good, bad) = (New("RUS"), New("RUS"));
        var (warGood, warBad) = (Run(good, 95), Run(bad, 5));
        Assert.True(Progress(good.World, warGood, "UKR") > Progress(bad.World, warBad, "UKR") || warGood.Front.Count == 0,
            $"{Progress(good.World, warGood, "UKR")} / {Progress(bad.World, warBad, "UKR")}");
        Assert.True(CommanderModel.Factor(good.World, "RUS") > 1.15 && CommanderModel.Factor(bad.World, "RUS") < 0.85);
    }

    [Fact]
    public void FamousDisloyalGeneralIsACoupThreat()
    {
        var world = New(null).World;
        var p = world.Politics!["RUS"];
        var before = PowerModel.Estimate(world, world["RUS"], p).MilitaryCoup;
        var c = CommanderModel.Of(world, "RUS")!;
        (c.Person.Popularity, c.Person.Loyalty, c.Ambition) = (95, 10, 90);
        Assert.True(CommanderModel.Danger(world, "RUS") > 0.5);
        Assert.True(PowerModel.Estimate(world, world["RUS"], p).MilitaryCoup > before);
        // Известный честолюбец теряет лояльность сам.
        CommanderModel.Month(world);
        Assert.True(c.Loyalty < 10 + 2);
        // При перевороте он сам возглавляет хунту, у армии — новый командующий.
        PowerModel.MilitaryCoup(world, world["RUS"], p);
        Assert.Equal(c.Person.Name, world.Government!["RUS"].Leader.Name);
        Assert.NotSame(c, CommanderModel.Of(world, "RUS"));
    }

    [Fact]
    public void CapturedRegionsMakeCommanderFamous()
    {
        var world = New(null).World;
        var war = WarModel.Declare(world, "RUS", "UKR")!;
        var (rus, ukr) = (CommanderModel.Of(world, "RUS")!, CommanderModel.Of(world, "UKR")!);
        var (fr, fu) = (rus.Fame, ukr.Fame);
        CommanderModel.Captured(world, war, 1);
        Assert.True(rus.Fame > fr && ukr.Fame < fu);
        Assert.Equal(1, rus.Captured);
        Assert.Equal(1, ukr.Lost);
    }

    [Fact]
    public void PlayerReplacesAndRewardsCommander()
    {
        var world = New("RUS").World;
        var old = CommanderModel.Of(world, "RUS")!;
        old.Person.Popularity = 80;
        var security = world.Politics!["RUS"].Groups.First(g => g.Id == "security");
        var memory = security.Memory;
        Assert.False(CommanderModel.Appoint(world, "RUS", 0)); // кандидатов ещё нет
        Assert.True(CommanderModel.Candidates(world, "RUS"));
        var army = world.War!.Armies["RUS"];
        Assert.Equal(3, army.Candidates.Count);
        var pick = army.Candidates[1];
        Assert.True(CommanderModel.Appoint(world, "RUS", 1));
        Assert.Same(pick, CommanderModel.Of(world, "RUS"));
        Assert.Empty(army.Candidates);
        Assert.True(security.Memory < memory, "отставка героя задела силовиков");
        CommanderModel.Candidates(world, "RUS");
        Assert.False(CommanderModel.Appoint(world, "RUS", 0)); // не чаще раза в три месяца
        Assert.True(CommanderModel.Appoint(world, "RUS", null));
        var loyalty = pick.Loyalty;
        Assert.True(CommanderModel.Reward(world, "RUS"));
        Assert.True(pick.Loyalty > loyalty);
        Assert.False(CommanderModel.Reward(world, "RUS"));
        Assert.False(CommanderModel.Candidates(world, "UKR")); // не игрок
    }

    [Fact]
    public void ArmsAndVolunteersHelpAForeignWar()
    {
        var (a, b) = (New("USA"), New("USA"));
        var warA = WarModel.Declare(a.World, "RUS", "UKR")!;
        var warB = WarModel.Declare(b.World, "RUS", "UKR")!;
        var relations = DiplomacyModel.Relations(b.World, "USA", "RUS");
        Assert.True(WarSupport.Start(b.World, "USA", warB.Id, "UKR", WarSupport.Arms));
        Assert.True(DiplomacyModel.Relations(b.World, "USA", "RUS") < relations);
        Assert.Contains(b.World.News!.Items, n => n.Source == "war_support");
        Assert.False(WarSupport.Start(b.World, "USA", warB.Id, "UKR", WarSupport.Arms)); // уже идёт
        Assert.False(WarSupport.CanAid(b.World, "USA", warB, "RUS", WarSupport.Volunteers).Allowed); // другой стороне — нельзя
        Assert.False(WarSupport.CanAid(b.World, "RUS", warB, "UKR", WarSupport.Arms).Allowed); // сам воюет
        var side = WarModel.SideStrength(b.World, warB, 2);
        Assert.True(WarSupport.Start(b.World, "USA", warB.Id, "UKR", WarSupport.Volunteers));
        Assert.True(WarModel.SideStrength(b.World, warB, 2) > side);
        var soldiers = b.World.War!.Armies["USA"].Soldiers;
        Months(a, 2);
        Months(b, 2);
        Assert.True(b.World.War!.Armies["UKR"].Equipment > a.World.War!.Armies["UKR"].Equipment);
        Assert.True(b.World.War.Armies["USA"].Losses > a.World.War.Armies["USA"].Losses);
        Assert.True(b.World.War.Armies["USA"].Effects.GetValueOrDefault("spending.defense") > 0);
        Assert.True(WarSupport.Stop(b.World, "USA", warB.Id, WarSupport.Volunteers));
        // Война кончилась — помощь прекращается сама.
        WarModel.End(b.World, warB, "Перемирие.");
        WarSupport.Month(b.World);
        Assert.Empty(b.World.War.Aid);
        Assert.True(soldiers > 0);
    }

    [Fact]
    public void BlockadeNeedsAStrongFleetAndHurtsTheEnemy()
    {
        var sim = New("USA");
        var world = sim.World;
        var war = WarModel.Declare(world, "RUS", "UKR")!;
        Assert.False(WarSupport.CanAid(world, "MDA", war, "UKR", WarSupport.Blockade).Allowed);
        Assert.True(WarSupport.Start(world, "USA", war.Id, "UKR", WarSupport.Blockade));
        Months(sim, 1);
        Assert.True(world.War!.Armies["RUS"].Effects.GetValueOrDefault("spread") > world.Data.WarBalance.WarSpread);
        Assert.True(world.War.Armies["RUS"].Effects["potential_growth"] < world.Data.WarBalance.WarGrowth);
    }

    [Fact]
    public void ExercisesPressANeighbour()
    {
        var sim = New("POL");
        var world = sim.World;
        var morale = world.War!.Armies["POL"].Morale;
        var relations = DiplomacyModel.Relations(world, "POL", "BLR");
        Assert.False(WarSupport.CanExercise(world, "POL", "DEU").Allowed); // союзник
        Assert.False(WarSupport.CanExercise(world, "POL", "PRT").Allowed); // не граничим
        Assert.True(WarSupport.StartExercise(world, "POL", "BLR"));
        Assert.True(DiplomacyModel.Relations(world, "POL", "BLR") < relations);
        Assert.False(WarSupport.CanExercise(world, "POL", "UKR").Allowed); // одни учения за раз
        Months(sim, 1);
        Assert.True(world.War.Armies["POL"].Morale > morale);
        Assert.True(world.War.Armies["BLR"].Effects.GetValueOrDefault("spread") > 0);
        Months(sim, 2);
        Assert.Null(WarSupport.ActiveExercise(world, "POL"));
        Assert.False(WarSupport.CanExercise(world, "POL", "BLR").Allowed); // перезарядка у той же границы
    }

    [Fact]
    public void BaseAtAllyCostsMoneyAndStrengthensItsDefence()
    {
        var sim = New("USA");
        var world = sim.World;
        Assert.False(WarSupport.CanBase(world, "USA", "CHN").Allowed);
        var (ok, reason) = WarSupport.CanBase(world, "USA", "POL");
        Assert.True(ok, reason);
        var war = WarModel.Declare(world, "BLR", "POL")!;
        Assert.Contains("USA", war.Defenders);
        var before = WarModel.SideStrength(world, war, 2);
        Assert.True(WarSupport.OpenBase(world, "USA", "POL"));
        Assert.True(WarModel.SideStrength(world, war, 2) > before);
        Months(sim, 1);
        Assert.True(world.War!.Armies["USA"].Effects.GetValueOrDefault("spending.defense") >= world.Data.WarSupportBalance.BaseCost);
        Assert.True(WarSupport.CloseBase(world, "USA", "POL"));
        Assert.False(WarSupport.HasBase(world, "USA", "POL"));
    }

    [Fact]
    public void AiCommandsItsWar()
    {
        var sim = New("DEU");
        var world = sim.World;
        var war = WarModel.Declare(world, "RUS", "UKR")!;
        Months(sim, 1);
        var ratio = WarModel.SideStrength(world, war, 2) / WarModel.SideStrength(world, war, 1);
        var b = world.Data.WarSupportBalance;
        Assert.Equal(WarCommand.Attack, WarCommand.Stance(war, 2, "RUS")); // ещё не устала — наступает
        // Слабая и уставшая сторона переходит к обороне, потерявшая землю — к всеобщей мобилизации.
        world.War!.Armies["UKR"].Exhaustion = 60;
        WarAi.Month(world);
        Assert.Equal(ratio < b.AiDefendRatio ? WarCommand.Defend : WarCommand.Attack, WarCommand.Stance(war, 2, "RUS"));
        foreach (var r in world.Regions.Where(r => r.Owner == "UKR").OrderByDescending(r => r.Info.Population).Take(4).ToList())
            world.TransferControl(r.Id, "RUS");
        WarAi.Month(world);
        Assert.Equal(2, world.War.Armies["UKR"].Mobilization);
        Assert.Null(WarCommand.StrikeOf(war, 1));
        // Сторону игрока ИИ не командует.
        var mine = New("UKR");
        var war2 = WarModel.Declare(mine.World, "RUS", "UKR")!;
        Months(mine, 1);
        Assert.DoesNotContain(war2.Orders.Keys, k => k.StartsWith("UKR:", StringComparison.Ordinal));
        Assert.Null(mine.World.War!.Armies["UKR"].Mobilization);
    }

    static AiTurn Turn(World world, string country) => new(world, world[country], world.Ai![country]);

    static World AiWorld(string? player)
    {
        var world = New(player).World;
        AiModel.Ensure(world);
        return world;
    }

    [Fact]
    public void AiProclaimsMartialLawOnlyWhenTheWarGoesBadly()
    {
        var world = AiWorld("DEU");
        AiDefense.Consider(Turn(world, "UKR"));
        Assert.Null(world.Laws!["UKR"].BillFor(WarCommand.MartialLaw)); // войны нет
        WarModel.Declare(world, "RUS", "UKR");
        world.War!.Armies["RUS"].Exhaustion = 0;
        AiDefense.Consider(Turn(world, "RUS"));
        Assert.Null(world.Laws["RUS"].BillFor(WarCommand.MartialLaw)); // не устала, земли не заняты
        world.War.Armies["UKR"].Exhaustion = 60;
        AiDefense.Consider(Turn(world, "UKR"));
        Assert.Equal(WarCommand.Martial, world.Laws["UKR"].BillFor(WarCommand.MartialLaw)!.Variant);
        Assert.Contains(world.Ai!["UKR"].Decisions, d => d.Text.Contains("Военное положение") && d.Why.Length > 0);
    }

    [Fact]
    public void AiHoldsExercisesNearAHostileNeighbour()
    {
        var world = AiWorld("UKR");
        // Бросок — раз в месяц: перебираем месяцы, пока не выпадет.
        for (var month = 0; month < 600 && world.War!.Exercises.Count == 0; month++)
        {
            AiDefense.Consider(Turn(world, "RUS"));
            world.Date = world.Date.AddMonths(1);
        }
        var x = Assert.Single(world.War!.Exercises);
        Assert.Equal("RUS", x.Country);
        Assert.True(DiplomacyModel.Relations(world, "RUS", x.Target) < world.Data.WarSupportBalance.AiExerciseBelow);
        // Учения у границы игрока — в его журнале.
        if (x.Target == "UKR")
            Assert.Contains(world.Journal, e => e.Text.Contains("учения у границы"));
        // Мирный сосед без врагов учений не проводит.
        Assert.DoesNotContain(world.War.Exercises, e => e.Country == "PRT");
    }

    [Fact]
    public void AiPowerOpensABaseAtAThreatenedAlly()
    {
        var world = AiWorld("BRA");
        AiDefense.Consider(Turn(world, "USA"));
        var opened = Assert.Single(world.War!.Bases);
        Assert.Equal("USA", opened.Country);
        Assert.True(DiplomacyModel.Allies(world, "USA", opened.Host));
        AiDefense.Consider(Turn(world, "USA")); // не чаще раза в пять лет
        Assert.Single(world.War.Bases);
        AiDefense.Consider(Turn(world, "PRT")); // не держава
        Assert.Single(world.War.Bases);
    }

    [Fact]
    public void MilitaryEventsFireAndAct()
    {
        var data = TestData.Game;
        var military = data.Events.Events.Where(e => e.Category == "military" || e.When.Any(c => c.War == true || c.Commander != null || c.Front != null || c.Partner?.War == true)).ToList();
        Assert.True(military.Count >= 20, $"военных событий {military.Count}");

        var sim = New("RUS");
        var world = sim.World;
        WarModel.Declare(world, "RUS", "UKR");
        Months(sim, 4);
        var holds = military.Where(e => EventConditions.Holds(world, world["RUS"], e.When, new EventConditions.Match())).Select(e => e.Id).ToList();
        Assert.Contains("prisoner_exchange", holds);

        // Отставка командующего по событию.
        var c = CommanderModel.Of(world, "RUS")!;
        c.Ambition = 60;
        var instance = EventModel.Fire(world, world["RUS"], data.Events.Event("general_wants_money")!)!;
        Assert.Contains(instance.Why, w => w.StartsWith("Командующий", StringComparison.Ordinal));
        Assert.True(EventModel.Decide(world, "RUS", instance.Id, "fire"));
        Assert.NotSame(c, CommanderModel.Of(world, "RUS"));

        // Союзник просит войск: вариант «добровольцы» начинает помощь его войне.
        var other = New("POL");
        var w2 = other.World;
        var war = WarModel.Declare(w2, "RUS", "UKR")!;
        var ask = data.Events.Event("ally_asks_troops")!;
        var forced = ask with { When = [new Data.EventCondition(Partner: new Data.EventPartner(War: true, RelationsMin: -100))] };
        var fired = EventModel.Fire(w2, w2["POL"], forced)!;
        Assert.NotNull(fired.Partner);
        Assert.True(EventModel.Decide(w2, "POL", fired.Id, "volunteers"));
        Assert.Contains(w2.War!.Aid, x => x.Donor == "POL" && x.Kind == WarSupport.Volunteers && war.IsMain(x.Recipient));
    }

    [Fact]
    public void WarRoomShowsCommanderAidAndSurvivesSave()
    {
        var sim = New("USA");
        var world = sim.World;
        var war = WarModel.Declare(world, "RUS", "UKR")!;
        WarSupport.Start(world, "USA", war.Id, "UKR", WarSupport.Arms);
        WarSupport.OpenBase(world, "USA", "POL");
        CommanderModel.Candidates(world, "USA");
        Months(sim, 1);
        var room = WarRoomSnapshot.Capture(world)!;
        Assert.NotNull(room.Commander);
        Assert.Equal(3, room.Candidates.Count);
        var foreign = Assert.Single(room.ForeignWars, f => f.Id == war.Id);
        Assert.Contains(foreign.Aid, x => x == WarSupport.Arms);
        Assert.Contains(room.Bases, x => x.Host == "POL" && x.Open);
        Assert.Contains(room.Neighbors, x => x.Id == "MEX");

        using var stream = new MemoryStream();
        SaveGame.Write(world, stream);
        stream.Position = 0;
        var loaded = SaveGame.Read(TestData.Game, stream);
        Assert.Equal(SaveGame.Hash(world), SaveGame.Hash(loaded));
        Assert.Equal(CommanderModel.Of(world, "USA")!.Person.Name, CommanderModel.Of(loaded, "USA")!.Person.Name);
        Assert.Single(loaded.War!.Aid);
        Assert.Single(loaded.War.Bases);
    }
}
