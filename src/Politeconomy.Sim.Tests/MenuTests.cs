using Politeconomy.Sim.Data;
using Politeconomy.Sim.Tutorial;

namespace Politeconomy.Sim.Tests;

public class MenuTests
{
    static readonly TutorialFacts Nothing = new(false, false, false, false, [], false);

    [Fact]
    public void TutorialStartsAtWelcomeAndWaitsForButton()
    {
        var guide = new TutorialGuide(TestData.Game.Menu.Tutorial);
        Assert.False(guide.Update(Nothing));
        Assert.Equal("welcome", guide.Current!.Id);
        Assert.True(guide.Next());
        Assert.Equal("pick_country", guide.Current!.Id);
        // Шаг с действием кнопкой не пропустить.
        Assert.False(guide.Next());
        Assert.Equal("pick_country", guide.Current!.Id);
    }

    [Fact]
    public void ActionsDoneEarlierSkipSteps()
    {
        var guide = new TutorialGuide(TestData.Game.Menu.Tutorial);
        guide.Next();
        // Игрок сразу выбрал страну и запустил время: «выберите», «возглавьте» и «запустите» засчитаны.
        Assert.True(guide.Update(Nothing with { Playing = true, Running = true }));
        Assert.Equal("map_modes", guide.Current!.Id);
        // Бюджет открывали раньше, когда подсказка была ещё про режимы карты, — шаг засчитан.
        Assert.True(guide.Update(Nothing with { Playing = true, MapModeChanged = true, Screens = ["budget"] }));
        Assert.Equal("laws", guide.Current!.Id);
        // Другой экран не засчитывается.
        Assert.False(guide.Update(Nothing with { Screens = ["budget", "science"] }));
        guide.Update(Nothing with { Screens = ["laws", "government"] });
        guide.Update(Nothing with { NewsSeen = true });
        Assert.Equal("events", guide.Current!.Id);
        guide.Next();
        guide.Next();
        Assert.True(guide.Finished);
        Assert.Null(guide.Current);
    }

    [Fact]
    public void SkipEndsTutorial()
    {
        var guide = new TutorialGuide(TestData.Game.Menu.Tutorial);
        guide.Skip();
        Assert.True(guide.Finished);
        Assert.False(guide.Update(Nothing with { Playing = true }));
    }

    [Fact]
    public void TriggersAreChecked()
    {
        Assert.True(TutorialTriggers.IsKnown("screen:budget"));
        Assert.False(TutorialTriggers.IsKnown("screen:casino"));
        Assert.False(TutorialTriggers.IsKnown("dance"));
        var data = TestData.Game;
        var broken = data.Menu with { Tutorial = [.. data.Menu.Tutorial, new TutorialStepRecord("welcome", "", "Текст", "screen:casino")] };
        var problems = DataValidator.Validate(DataTests.Copy(data, data.Countries, data.Politics, broken)).Select(p => p.ToString()).ToList();
        Assert.Contains(problems, p => p.Contains("welcome повторяется"));
        Assert.Contains(problems, p => p.Contains("screen:casino"));
        Assert.Contains(problems, p => p.Contains("until: next"));
    }

    [Fact]
    public void CreditsListEverySourceFromLicenses()
    {
        var licenses = File.ReadAllText(Path.Combine(TestData.Game.Directory, "..", "LICENSES-ASSETS.md"));
        var credits = string.Join("\n", TestData.Game.Menu.Credits.SelectMany(s => s.Lines).Select(l => $"{l.Name} {l.Author} {l.License}"));
        foreach (var name in new[] { "Natural Earth", "Всемирный банк", "МВФ", "GeoNames", "mledoze/countries", "mapshaper", "IBM Plex Sans", "PT Serif", "Godot" })
        {
            Assert.Contains(name, licenses);
            Assert.Contains(name, credits);
        }
    }
}
