using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Save;
using Politeconomy.Sim.Society;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Tests;

/// <summary>Экран «Население»: ступени достатка, источники дохода, причины настроения (IncomeSpread, IncomeDetails, PeopleText).</summary>
public class PopulationTests
{
    static readonly Lazy<Simulation> Year = new(() =>
    {
        var sim = GameSetup.NewGame(TestData.Game, 3).Simulation;
        sim.RunUntil(sim.World.Date.AddMonths(14));
        return sim;
    });

    static World World => Year.Value.World;

    [Fact]
    public void SpreadReproducesInequality()
    {
        double[] sizes = [30, 60, 10], incomes = [5000, 12000, 40000];
        var spread = IncomeSpread.Calibrate(sizes, incomes, 45);
        Assert.Equal(45, IncomeSpread.Gini(sizes, incomes, spread), 0.1);
        // Все получают одинаково, разброса почти нет — неравенства почти нет.
        Assert.True(IncomeSpread.Gini([1, 1], [100, 100], 0.001) < 0.1);
    }

    [Fact]
    public void QuantileAndLevelsAgree()
    {
        double[] sizes = [30, 60, 10], incomes = [5000, 12000, 40000];
        var median = IncomeSpread.Quantile(sizes, incomes, 0.5, 0.5);
        Assert.Equal(0.5, IncomeSpread.Below(sizes, incomes, 0.5, median), 1e-6);
        var levels = IncomeSpread.Levels(sizes, incomes, 0.5, [median / 2, median, median * 3]);
        Assert.Equal(1, levels.Sum(), 1e-9);
        Assert.Equal(0.5, levels[0] + levels[1], 1e-6);
        Assert.True(IncomeSpread.Gap(sizes, incomes, 0.9) > IncomeSpread.Gap(sizes, incomes, 0.4));
    }

    [Fact]
    public void IncomeIsTheSumOfItsSources()
    {
        foreach (var country in World.Countries)
        {
            var s = World.Society![country.Id];
            for (var k = 0; k < ClassIds.Count; k++)
                Assert.Equal(s.Income[k], s.Wages[k] + s.Profits[k] + s.Benefits[k] - s.Taxes[k] + s.Family[k], 0.5);
        }
    }

    [Fact]
    public void RicherCountriesHaveFewerPoor()
    {
        double Poor(string id) => World[id].Stat("poverty_pct");
        Assert.True(Poor("DEU") < 3, $"Германия {Poor("DEU")}");
        Assert.True(Poor("ETH") > 50, $"Эфиопия {Poor("ETH")}");
        Assert.InRange(Poor("BRA"), 5, 45);
        Assert.True(World["BRA"].Stat("income_gap") > World["DEU"].Stat("income_gap"));
        Assert.All(World.Countries, c => Assert.Equal(1, World.Society![c.Id].Levels.Sum(), 1e-6));
    }

    /// <summary>Причины настроения складываются в цель удовлетворённости: 50 плюс все вклады.</summary>
    [Fact]
    public void MoodCausesExplainSatisfaction()
    {
        var s = World.Society!["BRA"];
        var average = Enumerable.Range(0, ClassIds.Count).Sum(k => s.Mood[k * MoodCauses.Count + MoodCauses.Inflation] * s.Size[k]) / s.Total;
        Assert.Equal(-s.MoodInflation, average, 0.1);
        var laws = Enumerable.Range(0, ClassIds.Count).Sum(k => s.Mood.Skip(k * MoodCauses.Count + MoodCauses.Laws).Take(MoodCauses.Count - MoodCauses.Laws).Sum() * s.Size[k]) / s.Total;
        Assert.Equal(s.MoodLaws, laws, 0.4);
        Assert.Equal(MoodCauses.Count, PeopleText.Causes.Count);
    }

    [Fact]
    public void HistoryRemembersLastYear()
    {
        var s = World.Society!["BRA"];
        Assert.Equal([2026, 2027], s.Years.Select(y => y.Year));
        Assert.True(s.IncomeAgo[ClassIds.Clerks] > 0);
        Assert.NotEqual(s.IncomeAgo[ClassIds.Clerks], Math.Round(s.Income[ClassIds.Clerks]));
    }

    [Fact]
    public void DetailsSurviveSavingAndAppearInOldSaves()
    {
        var path = Path.Combine(Path.GetTempPath(), $"population-{Guid.NewGuid():N}.save");
        try
        {
            SaveGame.Write(World, path);
            var loaded = GameSetup.Load(TestData.Game, path).World;
            var (a, b) = (World.Society!["BRA"], loaded.Society!["BRA"]);
            Assert.Equal(a.Wages, b.Wages);
            Assert.Equal(a.Mood, b.Mood);
            Assert.Equal(a.Years.Count, b.Years.Count);

            // В сохранении прежней версии подробностей не было: они появляются при загрузке.
            (b.Years, b.Wages, b.Levels) = ([], new double[ClassIds.Count], []);
            IncomeDetails.Ensure(loaded);
            Assert.Single(b.Years);
            Assert.Equal(a.Wages[ClassIds.Clerks], b.Wages[ClassIds.Clerks], a.Wages[ClassIds.Clerks] * 0.05);
            Assert.Equal(TestData.Game.Classes.Levels.Count, b.Levels.Length);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void HundredPeopleAreAlwaysHundred()
    {
        Assert.Equal([33, 33, 34], PeopleText.OfHundred([1, 1, 1.01]));
        Assert.Equal([0, 100], PeopleText.OfHundred([0.001, 5]));
        Assert.Equal([0, 0], PeopleText.OfHundred([0, 0]));
        foreach (var country in World.Countries)
            Assert.Equal(100, PeopleText.OfHundred(World.Society![country.Id].Levels).Sum());
    }

    [Fact]
    public void WishesAreLawsTheClassWouldLike()
    {
        var laws = LawsSnapshot.Capture(World.Date, World.Laws!["BRA"]);
        for (var k = 0; k < ClassIds.Count; k++)
        {
            var wishes = PeopleText.Wishes(TestData.Game, laws, k, 3);
            Assert.NotEmpty(wishes);
            Assert.All(wishes, w =>
            {
                Assert.NotEqual(laws.Current[w.Law.Id], w.Variant.Id);
                Assert.True(LawText.AttitudeShifts(TestData.Game, w.Law, laws.Current[w.Law.Id], w.Variant.Id)[k] > 0);
            });
        }
    }
}
