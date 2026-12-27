using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Tests;

/// <summary>Меню по правой кнопке: что в нём для своей и чужой страны, для противника, до начала игры и в море.</summary>
public class MapMenuTests
{
    static readonly Lazy<(WorldSnapshot Before, WorldSnapshot Playing, WorldSnapshot War)> Worlds = new(() =>
    {
        var sim = GameSetup.NewGame(TestData.Game, 1).Simulation;
        WorldSnapshot Shot() => WorldSnapshot.Capture(sim.World, 1, true, 0);
        var before = Shot();
        Politics.PoliticsActions.PlayAs(sim.World, "BRA");
        var playing = Shot();
        Military.WarModel.DeclareByPlayer(sim.World, "BRA", "BOL");
        return (before, playing, Shot());
    });

    static MenuView Menu(WorldSnapshot world, string country, string? region = null) => MapMenu.ForCountry(TestData.Game, world, country, region);

    static IEnumerable<MenuItem> All(IEnumerable<MenuItem> items) => items.SelectMany(i => (i.Items == null ? [] : All(i.Items)).Prepend(i));

    static string RegionOf(string country) => TestData.Game.Regions.Regions.First(r => r.Country == country).Id;

    [Fact]
    public void EveryRowLeadsSomewhere()
    {
        var w = Worlds.Value;
        var menus = new[]
        {
            Menu(w.Before, "BOL"), Menu(w.Playing, "BRA", RegionOf("BRA")), Menu(w.War, "BOL", RegionOf("BOL")), MapMenu.ForMap(TestData.Game, w.Playing),
        }.Concat(TestData.Game.Countries.Countries.Select(c => Menu(w.Playing, c.Id)));
        foreach (var item in menus.SelectMany(m => All(m.Items)))
        {
            Assert.False(string.IsNullOrWhiteSpace(item.Text));
            Assert.True(item.Items is { Count: > 0 } ^ item.Command.Length > 0, item.Text);
            if (!item.Enabled)
                Assert.False(string.IsNullOrWhiteSpace(item.Note), item.Text + ": не сказано, почему нельзя");
        }
    }

    [Fact]
    public void ForeignCountryOffersActions()
    {
        var menu = Menu(Worlds.Value.Playing, "ARG", RegionOf("ARG"));
        var commands = All(menu.Items).Select(i => i.Command).ToList();
        foreach (var command in new[] { "card", "do:visit", "do:aid", "do:sanction:partial", "do:sanction:full", "do:declare", "war:exercise:ARG", "compare", "about:government" })
            Assert.Contains(command, commands);
        Assert.Equal(TestData.Game.Diplomacy.Treaties.Count, commands.Count(c => c.StartsWith("do:propose:") || c.StartsWith("do:cancel:")));
        Assert.DoesNotContain(commands, c => c == "play" || c.StartsWith("build:"));
        Assert.Contains("Отношения", menu.Line);
    }

    [Fact]
    public void OwnCountryLeadsToEveryScreen()
    {
        var region = RegionOf("BRA");
        var commands = All(Menu(Worlds.Value.Playing, "BRA", region).Items).Select(i => i.Command).ToList();
        Assert.Contains("build:" + region, commands);
        Assert.All(TestData.Game.Interface.Sections.SelectMany(s => s.Screens), s => Assert.Contains("open:" + s.Id, commands));
        Assert.DoesNotContain(commands, c => c.StartsWith("do:"));
    }

    [Fact]
    public void EnemyCanBeStruckOrOfferedPeace()
    {
        var world = Worlds.Value.War;
        var target = world.WarRoom!.Wars[0].Targets[0].Id;
        var commands = Menu(world, "BOL", target).Items.Select(i => i.Command).ToList();
        Assert.Contains(commands, c => c.StartsWith("war:") && c.Contains("strike:"));
        Assert.Contains(commands, c => c.StartsWith("do:ceasefire:"));
        Assert.DoesNotContain(commands, c => c == "do:visit");
    }

    [Fact]
    public void BeforeTheGameOneCanTakeTheCountry() =>
        Assert.Contains(Menu(Worlds.Value.Before, "BOL").Items, i => i.Command == "play");
}
