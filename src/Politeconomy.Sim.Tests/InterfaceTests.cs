using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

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

    [Theory]
    [InlineData(-80, "враждебные")]
    [InlineData(-10, "ровные")]
    [InlineData(23, "хорошие")]
    [InlineData(100, "очень близкие")]
    public void RelationsHaveWords(double value, string text) =>
        Assert.Equal(text, TestData.Game.Interface.Dossier.RelationsLevel(value).Text);

    static PartnerSnapshot Partner(string? accepts = null, bool canVisit = true, string? sanction = null, WarOption? war = null, double relations = 20) =>
        new("BOL", relations, 0.005, [], [], TestData.Game.Diplomacy.Treaties.ToDictionary(t => t.Id, t => (t.Id == accepts, t.Id == accepts ? "" : "Отказ.")),
            canVisit, sanction, War: war);

    [Fact]
    public void DossierOffersTheTreatyTheyAccept()
    {
        var actions = DossierText.Actions(TestData.Game, Partner(accepts: "visa_free"));
        Assert.Equal(["visit", "propose:visa_free", "aid"], actions.Select(a => a.Command));
        Assert.All(actions, a => Assert.True(a.Enabled));
    }

    [Fact]
    public void DossierExplainsRefusals()
    {
        var actions = DossierText.Actions(TestData.Game, Partner(canVisit: false, sanction: "partial"));
        Assert.False(actions[0].Enabled);
        Assert.False(actions[1].Enabled);
        Assert.Equal("Отказ.", actions[1].Text);
        Assert.Equal("lift", actions[2].Command);
        Assert.Contains("раскритикуют", DossierText.Actions(TestData.Game, Partner(relations: -40))[0].Text);
    }

    [Fact]
    public void DossierAtWarLeadsToTalks() =>
        Assert.Equal("open:wars", Assert.Single(DossierText.Actions(TestData.Game, Partner(war: new WarOption(false, "", 1, 1, [], [], false, 7, null)))).Command);
}
