using Politeconomy.Sim.Ai;
using Politeconomy.Sim.Diplomacy;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Intelligence;
using Politeconomy.Sim.Laws;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Save;

namespace Politeconomy.Sim.Tests;

/// <summary>Разведка: служба, сети, контрразведка, сбор сведений, проверка министров, снимок и сохранение.</summary>
public class IntelligenceTests
{
    static Simulation New(string? player)
    {
        var sim = TestData.WithoutAi(3);
        if (player != null)
            PoliticsActions.PlayAs(sim.World, player);
        return sim;
    }

    static void Months(World world, int months)
    {
        for (var i = 0; i < months; i++)
        {
            world.Date = world.Date.AddMonths(1);
            IntelligenceModel.Month(world);
        }
    }

    [Fact]
    public void EveryCountryStartsWithAServiceAndDoesNotTouchWorldRandom()
    {
        var world = New(null).World;
        var state = world.Random.State;
        Assert.Equal(world.Countries.Count, world.Intelligence!.Countries.Count);
        Assert.All(world.Intelligence.Countries.Values, c =>
        {
            Assert.InRange(c.Service, 0, 100);
            Assert.InRange(c.Counter, 0, 100);
            Assert.True(c.Targets.Count <= IntelligenceModel.Slots(world, c));
        });
        Assert.True(world.Intelligence["USA"].Service > world.Intelligence["EST"].Service);
        Assert.True(world.Intelligence["USA"].Targets.Count >= 3);
        Months(world, 6);
        Assert.Equal(state, world.Random.State);
        // Без решений игрока поправок к модели нет: мир живёт как без разведки.
        Assert.All(world.Intelligence.Countries.Values, c => Assert.Empty(c.Effects));
        Assert.False(double.IsFinite(world["POL"].Stat(IntelligenceModel.NetworkStat)), "без игрока показателя сети нет");
    }

    [Fact]
    public void PriorityNetworkGrowsAndOthersFade()
    {
        var world = New("DEU").World;
        var c = world.Intelligence!["DEU"];
        c.Targets.Clear();
        c.Networks.Clear();
        c.Networks["BRA"] = 30;
        world.Intelligence["POL"].Counter = world.Intelligence["BRA"].Counter = 0;
        Assert.True(IntelligenceModel.SetPriority(world, "DEU", "POL", true));
        Assert.False(IntelligenceModel.SetPriority(world, "DEU", "POL", true));
        Assert.False(IntelligenceModel.SetPriority(world, "DEU", "DEU", true));
        Assert.False(IntelligenceModel.SetPriority(world, "FRA", "POL", true)); // не игрок
        Months(world, 6);
        Assert.True(c.Network("POL") > 10, $"сеть {c.Network("POL")}");
        Assert.True(c.Network("BRA") < 30);
        Assert.Equal(c.Network("POL"), world["POL"].Stat(IntelligenceModel.NetworkStat), 6);
        // Приоритетов не больше, чем тянет служба.
        foreach (var id in new[] { "FRA", "ITA", "ESP", "AUT", "CZE" })
            IntelligenceModel.SetPriority(world, "DEU", id, true);
        Assert.Equal(IntelligenceModel.Slots(world, c), c.Targets.Count);
    }

    [Fact]
    public void GrowthDependsOnOpennessCounterAndFocus()
    {
        var world = New("DEU").World;
        var c = world.Intelligence!["DEU"];
        double Growth() => IntelligenceModel.Growth(world, "DEU", "CAN", border: false);
        var normal = Growth();
        IntelligenceModel.SetFocus(world, "DEU", IntelligenceModel.Agents);
        Assert.True(Growth() > normal);
        IntelligenceModel.SetFocus(world, "DEU", IntelligenceModel.Balanced);
        world.Intelligence["CAN"].Counter = 100;
        var guarded = Growth();
        world.Intelligence["CAN"].Counter = 0;
        Assert.True(Growth() > guarded);
        var open = Growth();
        world["CAN"].Stats["democracy_index"] = world["CAN"].Stats["democracy_index"] with { Value = 0 };
        Assert.True(Growth() < open);
        Assert.False(IntelligenceModel.SetFocus(world, "DEU", "нет такого"));
        Assert.Equal(IntelligenceModel.Balanced, c.Focus);
    }

    [Fact]
    public void FundingCostsMoneyAndStrengthensService()
    {
        var world = New("POL").World;
        var before = world.Intelligence!["POL"].Service;
        var spending = LawModel.Effect(world, "POL", "spending.police");
        Assert.True(IntelligenceModel.SetFunding(world, "POL", 3));
        Assert.True(world.Intelligence["POL"].Service > before);
        Assert.Equal(spending + 0.3, LawModel.Effect(world, "POL", "spending.police"), 6);
        Assert.False(IntelligenceModel.SetFunding(world, "POL", 9));
        // Страной снова правит ИИ — финансирование обычное.
        PoliticsActions.PlayAs(world, "DEU");
        Months(world, 1);
        Assert.Equal(1, world.Intelligence["POL"].Funding);
        Assert.Equal(spending, LawModel.Effect(world, "POL", "spending.police"), 6);
    }

    [Fact]
    public void CollectingGivesADossierDeeperWithABiggerNetwork()
    {
        var world = New("POL").World;
        var c = world.Intelligence!["POL"];
        c.Networks["BLR"] = 5;
        Assert.False(IntelligenceOps.StartCollect(world, "POL", "BLR")); // сеть мала
        c.Networks["BLR"] = 15;
        Assert.True(IntelligenceOps.StartCollect(world, "POL", "BLR"));
        Assert.False(IntelligenceOps.StartCollect(world, "POL", "BLR")); // уже идёт
        var (small, large) = (DossierWriter.Write(world, "POL", "BLR", 15), DossierWriter.Write(world, "POL", "BLR", 60));
        Assert.Equal(3, small.Sections.Count);
        Assert.Equal(7, large.Sections.Count);
        Assert.All(large.Sections, s => Assert.NotEmpty(s.Lines));
        // Диктатура приукрашивает цифры, демократия — нет.
        Assert.Contains(small.Sections[1].Lines, l => l.Contains("власти сообщают"));
        Assert.Equal(0, DossierWriter.OfficialSpin(world, "DEU"));

        // Сбор кончается чем-то одним из трёх: досье, неудача или провал с ухудшением отношений.
        c.Networks["BLR"] = 95;
        world.Intelligence["BLR"].Counter = 0;
        for (var tries = 0; tries < 6 && !c.Dossiers.ContainsKey("BLR"); tries++)
        {
            Months(world, 3);
            IntelligenceOps.StartCollect(world, "POL", "BLR");
            c.Networks["BLR"] = 95;
        }
        Assert.True(c.Dossiers.ContainsKey("BLR"));
        Assert.Contains(world.Journal, j => j.Country == "POL" && j.Kind == "intelligence");
    }

    [Fact]
    public void ExposedAgentsSpoilRelations()
    {
        var world = New("POL").World;
        var c = world.Intelligence!["POL"];
        Assert.True(IntelligenceOps.ExposeRisk(world, "POL", "RUS") > 0);
        var exposed = false;
        for (var i = 0; i < 40 && !exposed; i++)
        {
            c.Networks["CZE"] = 12;
            world.Intelligence["CZE"].Counter = 100;
            c.Operations.Clear();
            Assert.True(IntelligenceOps.StartCollect(world, "POL", "CZE"));
            c.Operations[0].Until = world.Date = world.Date.AddDays(1);
            var before = DiplomacyModel.Relations(world, "POL", "CZE");
            IntelligenceOps.Month(world);
            exposed = c.Network("CZE") < 12;
            if (exposed)
                Assert.True(DiplomacyModel.Relations(world, "POL", "CZE") < before);
        }
        Assert.True(exposed);
        Assert.Contains(world.News!.Items, n => n.Source == "spy_exposed");
    }

    [Fact]
    public void WarPlansInDossierAreTheAisOwn()
    {
        var world = New("GUY").World;
        // Венесуэла спорит с Гайаной за Эссекибо: разведка узнаёт ту же оценку, по которой решает её правительство.
        Assert.Contains("GUY", AiWar.Candidates(world, "VEN"));
        var plan = AiWar.Weigh(world, world["VEN"], world.Ai!["VEN"], "GUY");
        var text = string.Join(" ", DossierWriter.Write(world, "GUY", "VEN", 20).Sections[0].Lines);
        if (plan is { Attacks: true })
            Assert.Contains("Готовит нападение на нас", text);
        else
            Assert.Contains("Считает нас целью", text);
        Assert.Contains("Нападать на нас не собирается", string.Join(" ", DossierWriter.Write(world, "GUY", "PRT", 20).Sections[0].Lines));
    }

    [Fact]
    public void VettingFindsAnEmbellishingMinister()
    {
        var world = New("BRA").World;
        var c = world.Intelligence!["BRA"];
        var g = world.Government!["BRA"];
        Assert.False(IntelligenceOps.StartVet(world, "BRA", IntelligenceModel.DirectorPost));
        (g.Ministers["finance"].Competence, g.Ministers["finance"].Corruption) = (10, 95);
        (g.Ministers["health"].Competence, g.Ministers["health"].Corruption, g.Ministers["health"].Traits) = (90, 5, []);
        MinisterCheck Check(string post)
        {
            // Удача проверки — не наверняка: ищем день, когда она удалась.
            for (var i = 0; i < 30; i++)
            {
                Assert.True(IntelligenceOps.StartVet(world, "BRA", post));
                Assert.False(IntelligenceOps.CanVet(world, "BRA", "labor").Allowed); // по одной
                c.Operations[0].Until = world.Date = world.Date.AddDays(1);
                IntelligenceOps.Month(world);
                if (c.Checks[post].Found)
                    return c.Checks[post];
            }
            throw new InvalidOperationException("проверка ни разу не удалась");
        }
        var bad = Check("finance");
        Assert.True(bad.Spin > 0.2);
        Assert.NotEmpty(bad.Lines);
        Assert.Equal(0, Check("health").Spin);
        Assert.False(IntelligenceOps.CanVet(world, "BRA", "finance").Allowed); // недавно проверяли
        // Министра сменили во время проверки — она прекращается.
        Assert.True(IntelligenceOps.StartVet(world, "BRA", "labor"));
        g.Ministers["labor"] = new Government.Character { Id = 999_999, Name = "Новый Человек" };
        Months(world, 2);
        Assert.False(c.Checks.ContainsKey("labor"));
        Assert.Empty(c.Operations);
    }

    [Fact]
    public void SnapshotAndSaveKeepIntelligence()
    {
        var sim = New("USA");
        var world = sim.World;
        IntelligenceModel.SetFunding(world, "USA", 2);
        world.Intelligence!["USA"].Networks["CHN"] = 45;
        world.Intelligence["USA"].Dossiers["CHN"] = DossierWriter.Write(world, "USA", "CHN", 45);
        IntelligenceOps.StartVet(world, "USA", "finance");
        sim.RunUntil(world.Date.AddMonths(1));
        var s = IntelligenceSnapshot.Capture(world)!;
        Assert.Equal(197, s.Targets.Count);
        Assert.Equal(17, s.Ministers.Count);
        Assert.NotNull(s.Director);
        Assert.NotNull(s.Targets["CHN"].Dossier);
        Assert.NotNull(s.Ministers.First(m => m.Post == "finance").Until);

        using var stream = new MemoryStream();
        SaveGame.Write(world, stream);
        stream.Position = 0;
        var loaded = SaveGame.Read(TestData.Game, stream);
        Assert.Equal(SaveGame.Hash(world), SaveGame.Hash(loaded));
        // Сохранение прошлых версий без разведки: она создаётся при загрузке.
        loaded.Intelligence = null;
        GameSetup.Resume(loaded);
        Assert.Equal(world.Countries.Count, loaded.Intelligence!.Countries.Count);
    }
}
