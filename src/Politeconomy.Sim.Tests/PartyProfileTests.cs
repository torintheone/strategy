using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Politics;

namespace Politeconomy.Sim.Tests;

public class PartyProfileTests
{
    static readonly Lazy<WorldSnapshot> Start = new(() => WorldSnapshot.Capture(GameSetup.NewGame(TestData.Game, 7).Simulation.World, 1, true, 1));

    static GameData Data => TestData.Game;
    static CountrySnapshot France => Start.Value.Countries["FRA"];

    [Fact]
    public void StandsFollowThePosition()
    {
        var axes = Data.Parties.Axes;
        Assert.Equal([axes[0].LowAnswer, axes[1].CenterAnswer, axes[2].HighAnswer], PartyProfile.Stands(Data, [-40, 5, 60]));
    }

    [Fact]
    public void LawsMatchThePartyVoters()
    {
        var current = France.Laws!.Current;
        foreach (var party in France.Politics!.Parties)
        {
            var yes = PartyProfile.Laws(Data, current, party, true, 3);
            var no = PartyProfile.Laws(Data, current, party, false, 3);
            Assert.All(yes, v => Assert.True(v.Support >= PartyProfile.For && v.Variant.Id != current[v.Law.Id]));
            Assert.All(no, v => Assert.True(v.Support <= 1 - PartyProfile.For));
            Assert.All(yes.Zip(yes.Skip(1)), p => Assert.True(p.First.Support >= p.Second.Support));
            Assert.Equal(yes.Count, yes.Select(v => v.Law.Id).Distinct().Count());
        }
        Assert.Contains(France.Politics.Parties, p => PartyProfile.Laws(Data, current, p, true, 3).Count > 0);
    }

    [Fact]
    public void FiguresAreStableAndChangeWithYears()
    {
        var party = France.Politics!.Parties.First(p => p.Seats > 0);
        var now = PartyProfile.Figures(Data, France, party, 2026);
        Assert.Equal(Data.Parties.Figures.Count, now.Count);
        Assert.Equal(now, PartyProfile.Figures(Data, France, party, 2026));
        Assert.Equal(now.Count, now.Select(f => f.Name).Distinct().Count());
        Assert.All(now, f => Assert.InRange(f.Age, 25, 80));
        var later = PartyProfile.Figures(Data, France, party, 2036);
        Assert.All(now.Zip(later), p => Assert.NotEqual(p.First.Seed, p.Second.Seed));
        Assert.DoesNotContain(PartyProfile.Figures(Data, France, party with { Seats = 0 }, 2026), f => f.Role.Contains("фракции"));
    }

    [Fact]
    public void ElectionNewsNamesPartiesInFull()
    {
        var world = GameSetup.NewGame(Data, 7).Simulation.World;
        Elections.HoldParliament(world, world["DEU"]);
        var text = world.Journal.Last(e => e.Country == "DEU" && e.Kind == "election").Text;
        var winner = world.Politics!["DEU"].Parties.MaxBy(p => world.Politics["DEU"].Elections[^1].Votes[p.Id])!;
        Assert.Contains(winner.Name, text);
    }
}
