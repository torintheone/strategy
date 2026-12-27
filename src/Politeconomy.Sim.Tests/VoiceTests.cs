using Politeconomy.Sim.Data;
using Politeconomy.Sim.Voice;

namespace Politeconomy.Sim.Tests;

public class VoiceTests
{
    static VoiceFile Voice => TestData.Game.Voice;

    [Fact]
    public void EveryLineTheGameSaysIsInTheDataAndRecorded()
    {
        var folder = Path.Combine(TestData.Game.Directory, "..", "game", "audio", "voice");
        foreach (var id in VoiceLines.Used.Concat(TestData.Game.Events.Categories.Select(c => VoiceLines.Event(c.Id))))
            Assert.NotNull(Voice.Line(id));
        Assert.All(Voice.Lines, l => Assert.True(File.Exists(Path.Combine(folder, l.Id + ".ogg")), l.Id));
        // Лишних записей, которые никто не произносит, нет.
        Assert.Equal(Voice.Lines.Select(l => l.Id).Order(StringComparer.Ordinal),
            Directory.GetFiles(folder, "*.ogg").Select(f => Path.GetFileNameWithoutExtension(f)).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void BroadcastOpeningsAlternate()
    {
        Assert.NotEqual(VoiceLines.BroadcastOpen(1), VoiceLines.BroadcastOpen(2));
        Assert.Equal(VoiceLines.BroadcastOpen(1), VoiceLines.BroadcastOpen(3));
        Assert.Contains(VoiceLines.BroadcastOpen(1), VoiceLines.Used);
        Assert.Contains(VoiceLines.BroadcastOpen(2), VoiceLines.Used);
    }

    [Fact]
    public void ValidatorCatchesBrokenVoiceData()
    {
        var d = TestData.Game;
        var broken = new VoiceFile([new("Bad Id", "", "robot", ""), new("protest", "а", "anchor", "б"), new("protest", "а", "anchor", "б")]);
        var problems = DataValidator.Validate(DataTests.Copy(d, d.Countries, d.Politics, voice: broken));
        Assert.Contains(problems, p => p.Message.Contains("Bad Id"));
        Assert.Contains(problems, p => p.Message.Contains("robot"));
        Assert.Contains(problems, p => p.Message.Contains("protest повторяется"));
        Assert.Contains(problems, p => p.Message.Contains("нет фразы welcome"));
        Assert.Contains(problems, p => p.Message.Contains("нет фразы event_disaster"));
    }
}
