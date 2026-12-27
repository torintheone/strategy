using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Statistics;

namespace Politeconomy.Sim.Tests;

public class CharactersTests
{
    static readonly Lazy<WorldSnapshot> Start = new(() =>
    {
        var sim = GameSetup.NewGame(TestData.Game, 7).Simulation;
        sim.World.PlayerCountry = "FRA";
        return WorldSnapshot.Capture(sim.World, 1, true, 1);
    });

    [Fact]
    public void GovernmentIsTheLeaderAndEveryMinister()
    {
        var data = TestData.Game;
        var rows = CharactersModel.Government(data, Start.Value, "FRA");
        Assert.Equal(1 + data.Government.Posts.Count, rows.Count);
        Assert.Equal(Start.Value.Countries["FRA"].Government!.Leader.Id, rows[0].Person.Id);
        Assert.Equal(data.Government.Posts[0].Name, rows[1].Role);
        Assert.Equal(rows.Count, rows.Select(r => r.Person.Id).Distinct().Count());
    }

    [Fact]
    public void PartyLeadersAreLeadersOfEveryParty()
    {
        var rows = CharactersModel.PartyLeaders(Start.Value, "FRA");
        Assert.Equal(Start.Value.Countries["FRA"].Politics!.Parties.Count, rows.Count);
        Assert.Contains(rows, r => r.Party!.Head && r.Person.Id == Start.Value.Countries["FRA"].Government!.Leader.Id);
        Assert.All(rows.Zip(rows.Skip(1)), p => Assert.True(p.First.Poll >= p.Second.Poll));
        Assert.All(rows, r => Assert.Equal("Лидер: " + r.Party!.Name, r.Role));
    }

    [Fact]
    public void WorldLeadersFromTheMostPowerful()
    {
        var rows = CharactersModel.WorldLeaders(Start.Value, "FRA");
        Assert.DoesNotContain(rows, r => r.Country == "FRA");
        Assert.True(rows.Count > 150);
        Assert.Contains(rows.Take(3), r => r.Country == "USA");
        Assert.All(rows, r => Assert.False(string.IsNullOrEmpty(r.Role)));
    }

    [Fact]
    public void TenureAndViewsInWords()
    {
        Assert.Equal("меньше месяца", CharactersModel.Tenure(new DateOnly(2026, 1, 10), new DateOnly(2026, 2, 1)));
        Assert.Equal("8 месяцев", CharactersModel.Tenure(new DateOnly(2025, 5, 1), new DateOnly(2026, 1, 15)));
        Assert.Equal("3 года", CharactersModel.Tenure(new DateOnly(2022, 6, 1), new DateOnly(2026, 1, 1)));
        Assert.Equal(["за рынок", "за свободы"], CharactersModel.ViewWords([40, -30, 5]));
        Assert.Empty(CharactersModel.ViewWords([0, 10, -10]));
    }
}
