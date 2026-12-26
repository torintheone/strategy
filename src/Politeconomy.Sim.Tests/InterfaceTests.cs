using Politeconomy.Sim.Data;

namespace Politeconomy.Sim.Tests;

public class InterfaceTests
{
    [Theory]
    [InlineData("approval_pct", 57.6, "good")]
    [InlineData("approval_pct", 29.9, "bad")]
    [InlineData("inflation_pct", 4, "bad")]
    [InlineData("inflation_pct", 2.5, "neutral")]
    [InlineData("budget_balance_pct_gdp", -7.4, "bad")]
    [InlineData("budget_balance_pct_gdp", 0, "good")]
    [InlineData("gov_debt_pct_gdp", 250, "bad")]
    public void StatusWordsFollowTheValue(string indicator, double value, string tone) =>
        Assert.Equal(tone, TestData.Game.Interface.Status.Single(s => s.Indicator == indicator).LevelOf(value).Tone);

    [Fact]
    public void ScreenKeysDoNotRepeat()
    {
        var keys = TestData.Game.Interface.Sections.SelectMany(s => s.Screens).Select(s => s.Key).ToList();
        Assert.Equal(keys.Count, keys.Distinct().Count());
    }
}
