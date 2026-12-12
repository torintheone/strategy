using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Save;

namespace Politeconomy.Sim.Tests;

public sealed class SaveSlotsTests(Xunit.Abstractions.ITestOutputHelper output) : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), $"politeconomy-slots-{Guid.NewGuid():N}");
    DateTime _now = new(2026, 12, 12, 10, 0, 0);

    SaveSlots Slots() => new(_dir, () => _now = _now.AddMinutes(1));

    static World NewWorld(string? player = "BRA")
    {
        var world = WorldFactory.Create(TestData.Game, 7);
        world.PlayerCountry = player;
        return world;
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void ManualSaveIsListedAndLoadsTheSameWorld()
    {
        var world = NewWorld();
        new Simulation(world, [new RandomWalkSystem()]).StepDays(40);
        var slots = Slots();
        var saved = slots.Save(world, SlotKind.Manual, "  Бразилия,\n первый год ");

        var slot = Assert.Single(slots.List());
        Assert.Equal(saved.Path, slot.Path);
        Assert.Equal("Бразилия, первый год", slot.Name);
        Assert.Equal("BRA", slot.PlayerCountry);
        Assert.Equal(world.Date, slot.Date);
        Assert.True(slot.Compatible);
        Assert.Equal(SaveGame.Hash(world), SaveGame.Hash(SaveSlots.Load(TestData.Game, slot)));
    }

    [Fact]
    public void OverwriteReplacesSlotAndNewestComesFirst()
    {
        var world = NewWorld();
        var slots = Slots();
        var first = slots.Save(world, SlotKind.Manual, "первое");
        slots.Save(world, SlotKind.Manual, "второе");
        new Simulation(world, [new RandomWalkSystem()]).StepDays(10);
        slots.Save(world, SlotKind.Manual, "первое заново", overwrite: first.Path);

        var list = slots.List();
        Assert.Equal(["первое заново", "второе"], list.Select(s => s.Name));
        Assert.Equal(world.Date, list[0].Date);
        Assert.Equal(first.Path, list[0].Path);
    }

    [Fact]
    public void AutosavesRotateOverOldest()
    {
        var world = NewWorld();
        var slots = Slots();
        for (var i = 0; i < SaveSlots.AutoSlots + 2; i++)
        {
            slots.Save(world, SlotKind.Auto);
            world.Date = world.Date.AddMonths(1);
        }
        var autos = slots.List().Where(s => s.Kind == SlotKind.Auto).ToList();
        Assert.Equal(SaveSlots.AutoSlots, autos.Count);
        // Остались три последних месяца.
        Assert.Equal(world.Date.AddMonths(-1), autos[0].Date);
        Assert.Equal(world.Date.AddMonths(-SaveSlots.AutoSlots), autos[^1].Date);
    }

    [Fact]
    public void QuickSaveKeepsOneSlot()
    {
        var world = NewWorld();
        var slots = Slots();
        slots.Save(world, SlotKind.Quick);
        world.Date = world.Date.AddDays(5);
        slots.Save(world, SlotKind.Quick);
        var quick = Assert.Single(slots.List());
        Assert.Equal(world.Date, quick.Date);
        Assert.Equal(quick, slots.Quick());
    }

    [Fact]
    public void AutosaverSavesOnceAtEachNewMonth()
    {
        var world = NewWorld();
        var slots = Slots();
        var autosaver = new Autosaver(slots, world.Date);
        var simulation = new Simulation(world, [new RandomWalkSystem()]);
        var saves = new List<DateOnly>();
        for (var i = 0; i < 70; i++)
        {
            simulation.StepDay();
            if (autosaver.AfterDay(world) is { } pending)
                saves.Add(pending.Commit().Date);
        }
        Assert.Equal(2, saves.Count);
        Assert.All(saves, d => Assert.Equal(1, d.Day));
    }

    [Fact]
    public void OldVersionAndBrokenFilesDoNotBreakTheList()
    {
        var world = NewWorld(null);
        var slots = Slots();
        var slot = slots.Save(world, SlotKind.Manual, "старое");
        var meta = Path.ChangeExtension(slot.Path, null) + ".meta.json";
        File.WriteAllText(meta, File.ReadAllText(meta).Replace($"\"version\": {SaveGame.FormatVersion}", "\"version\": 1"));
        File.WriteAllText(Path.Combine(_dir, "broken.meta.json"), "{ не json");
        File.WriteAllText(Path.Combine(_dir, "broken.save"), "");

        var listed = Assert.Single(slots.List());
        Assert.False(listed.Compatible);
        Assert.Null(listed.PlayerCountry);
        Assert.Null(slots.Latest());

        slots.Delete(listed);
        Assert.Empty(slots.List());
        Assert.False(File.Exists(slot.Path));
    }

    [Fact]
    public void SavingAFullWorldIsQuickOnTheSimulationThread()
    {
        var world = GameSetup.NewGame(TestData.Game, 3).Simulation.World;
        var slots = Slots();
        slots.Prepare(world, SlotKind.Auto); // прогрев
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var pending = slots.Prepare(world, SlotKind.Auto);
        var prepare = watch.Elapsed.TotalMilliseconds;
        pending.Commit();
        var commit = watch.Elapsed.TotalMilliseconds - prepare;
        output.WriteLine($"снятие {prepare:F0} мс, запись {commit:F0} мс, файл {new FileInfo(pending.Slot.Path).Length / 1024} КБ");
        Assert.True(prepare < 1000, $"снятие сохранения {prepare:F0} мс");
        Assert.Equal(SaveGame.Hash(world), SaveGame.Hash(SaveSlots.Load(TestData.Game, Assert.Single(slots.List()))));
    }
}
