using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Events;
using Politeconomy.Sim.News;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Text;
using Politeconomy.Sim.Voice;

namespace Politeconomy.Sim.Tests;

public class VoiceTests
{
    static VoiceFile File => TestData.Game.Voice;
    static VoiceBalance Balance => TestData.Game.VoiceBalance;

    static void Spoken(IEnumerable<string> lines) =>
        Assert.All(lines, l =>
        {
            Assert.False(string.IsNullOrWhiteSpace(l));
            Assert.True(l.IndexOfAny(['%', '$', Fmt.Minus, Fmt.Nbsp]) < 0, l);
        });

    [Fact]
    public void OnlyRussianVoicesAreUsed()
    {
        VoiceInfo[] voices =
        [
            new("en1", "Microsoft David Desktop", "en-US"),
            new("ru1", "Microsoft Irina Desktop", "ru-RU"),
            new("ru2", "Microsoft Pavel", "ru_RU"),
            new("ru3", "RHVoice Umka", "rus"),
        ];
        Assert.Equal(["ru1", "ru2", "ru3"], VoicePicker.Russian(voices).Select(v => v.Id).Order());
        Assert.Null(VoicePicker.Pick([voices[0]], null, true, File, Balance));
        Assert.True(VoicePicker.Female(File, voices[1]));
        Assert.False(VoicePicker.Female(File, voices[2]));
        Assert.Null(VoicePicker.Female(File, voices[3]));
        // «female» не путается с «male»: имя голоса делится на слова.
        Assert.True(VoicePicker.Female(File, new VoiceInfo("x", "Russian+female", "ru")));
    }

    [Fact]
    public void VoiceFollowsTheSpeakersSexAndTheChosenVoice()
    {
        VoiceInfo irina = new("ru1", "Microsoft Irina Desktop", "ru-RU"), pavel = new("ru2", "Microsoft Pavel", "ru-RU");
        Assert.Equal(irina, VoicePicker.Pick([pavel, irina], null, true, File, Balance)!.Voice);
        Assert.Equal(pavel, VoicePicker.Pick([pavel, irina], null, false, File, Balance)!.Voice);
        // Выбранный в настройках голос читает всё; мужчину женским голосом — ниже.
        var chosen = VoicePicker.Pick([pavel, irina], "ru1", false, File, Balance)!;
        Assert.Equal(irina, chosen.Voice);
        Assert.Equal(Balance.MalePitch, chosen.Pitch);
        // Выбранного голоса больше нет — как «автоматически».
        Assert.Equal(pavel, VoicePicker.Pick([pavel, irina], "gone", false, File, Balance)!.Voice);
        // Единственный голос — женский: ведущего-мужчину он прочтёт ниже, ведущую — как есть.
        Assert.Equal(Balance.MalePitch, VoicePicker.Pick([irina], null, false, File, Balance)!.Pitch);
        Assert.Equal(1, VoicePicker.Pick([irina], null, true, File, Balance)!.Pitch);
        Assert.Equal(1, VoicePicker.Pick([irina], null, null, File, Balance)!.Pitch);
    }

    static VoiceInfo Builtin(string id) => VoiceInfo.Of(File.BuiltinVoices.Single(v => v.Id == id));

    [Fact]
    public void BuiltinVoicesReadByRoleAndSex()
    {
        VoiceInfo dmitri = Builtin("dmitri"), denis = Builtin("denis"), irina = Builtin("irina");
        VoiceInfo systemIrina = new("ru1", "Microsoft Irina Desktop", "ru-RU"), pavel = new("ru2", "Microsoft Pavel", "ru-RU");
        VoiceInfo[] all = [pavel, systemIrina, dmitri, denis, irina];
        // Ведущий и голос за кадром — Дмитрий, министр — Денис, женщины — Ирина; голоса системы не нужны.
        Assert.Equal(dmitri, VoicePicker.Pick(all, null, false, File, Balance, VoiceSpeakers.Anchor)!.Voice);
        Assert.Equal(dmitri, VoicePicker.Pick(all, null, null, File, Balance)!.Voice);
        Assert.Equal(denis, VoicePicker.Pick(all, null, false, File, Balance, VoiceSpeakers.Minister)!.Voice);
        Assert.Equal(irina, VoicePicker.Pick(all, null, true, File, Balance, VoiceSpeakers.Anchor)!.Voice);
        Assert.Equal(irina, VoicePicker.Pick(all, null, true, File, Balance, VoiceSpeakers.Minister)!.Voice);
        // Без встроенного женского голоса женщину читает женский голос системы, а без него — встроенный мужской
        // без смены высоты.
        Assert.Equal(systemIrina, VoicePicker.Pick([pavel, systemIrina, dmitri, denis], null, true, File, Balance, VoiceSpeakers.Minister)!.Voice);
        var noWoman = VoicePicker.Pick([pavel, dmitri, denis], null, true, File, Balance, VoiceSpeakers.Minister)!;
        Assert.Equal(denis, noWoman.Voice);
        Assert.Equal(1, noWoman.Pitch);
        // Выбранный в настройках — для всех; встроенные голоса — русские, пол по данным.
        Assert.Equal(denis, VoicePicker.Pick(all, "piper:denis", true, File, Balance, VoiceSpeakers.Anchor)!.Voice);
        Assert.Equal(dmitri, VoicePicker.Pick([dmitri], null, false, File, Balance, VoiceSpeakers.Minister)!.Voice);
        Assert.False(VoicePicker.Female(File, dmitri));
        Assert.True(VoicePicker.Female(File, irina));
    }

    [Fact]
    public void LongLinesAreCutAtSentenceEnds()
    {
        const string text = "Инфляция выросла до восьми процентов. Безработица снизилась, а рост ускорился! Что дальше? Решать вам.";
        var chunks = Narration.Chunks(text, 50);
        Assert.Equal(["Инфляция выросла до восьми процентов.", "Безработица снизилась, а рост ускорился!", "Что дальше? Решать вам."], chunks);
        Assert.Equal(text.Replace(" ", ""), string.Concat(chunks).Replace(" ", ""));
        // Без знаков — по пробелам; без пробелов — ровно по длине; короткая строка — как есть.
        Assert.All(Narration.Chunks(string.Join(' ', Enumerable.Repeat("слово", 40)), 50), c => Assert.InRange(c.Length, 1, 50));
        Assert.Equal(3, Narration.Chunks(new string('а', 120), 50).Count);
        Assert.Equal(["Коротко."], Narration.Chunks(" Коротко. ", 50));
    }

    [Fact]
    public void BroadcastPagesAreReadAsShown()
    {
        var world = GameSetup.NewGame(TestData.Game, 1).Simulation.World;
        PoliticsActions.PlayAs(world, "FRA");
        world.News = new WorldNews();
        NewsModel.Publish(world, "FRA", "economy", "Безработица выросла до 8,4%", 80, source: "unemployment");
        NewsModel.Publish(world, "DEU", "politics", $"Рост {Fmt.Signed(-2.1, 1)}%", 70, source: "growth");
        var show = BroadcastModel.Air(world, "FRA")!;
        var pages = Enumerable.Range(0, show.Stories.Count + 2).Select(p => Narration.BroadcastPage(show, p)).ToList();
        Assert.Equal([show.Opening], pages[0]);
        Assert.Equal([show.Closing], pages[^1]);
        // Все страницы вместе — весь выпуск по порядку.
        Assert.Equal(show.Script(), pages.SelectMany(p => p));
        Spoken(pages.SelectMany(p => p));
    }

    [Fact]
    public void MinisterReportAndEventAreReadable()
    {
        var sim = GameSetup.NewGame(TestData.Game, 3).Simulation;
        var world = sim.World;
        PoliticsActions.PlayAs(world, "BRA");
        EventModel.Fire(world, world["BRA"], TestData.Game.Events.Event("record_harvest")!);
        var snapshot = WorldSnapshot.Capture(world, 1, true, 0);
        var country = snapshot.Countries["BRA"];
        var post = TestData.Game.Government.Posts.First(p => p.Id == "finance");
        var minister = country.Government!.Minister("finance");
        var lines = MinistryReport.Lines(TestData.Game, post, country, snapshot, minister);
        var report = Narration.Report(post, minister, lines, Balance);
        Assert.Contains(minister!.Name, report[0]);
        Assert.StartsWith(post.Ministry, report[0]);
        // Представление, не больше report_lines строк и совет министра.
        Assert.InRange(report.Count, 2, Balance.ReportLines + 2);
        Assert.Contains(report, l => l.StartsWith("Совет министра: ", StringComparison.Ordinal));
        Spoken(report);

        var e = snapshot.Events!.Pending.Single();
        var spoken = Narration.Event(e);
        Assert.Equal(Speech.Say(e.Title), spoken[0]);
        Assert.Contains(spoken, l => l.Contains(e.Reporter!.Name));
        Spoken(spoken);
    }

    [Fact]
    public void EveryPhraseTheGameSaysIsInTheData()
    {
        foreach (var id in VoiceLines.Used)
            Assert.NotNull(Narration.Line(File, id));
        Assert.All(File.Lines, l => Assert.Contains(l.Speaker, VoiceSpeakers.All));
        Assert.Contains("Параметры", Narration.Hint(File, "windows"));
        Assert.Equal(Narration.Hint(File, "windows"), Narration.Hint(File, "beos"));
    }

    [Fact]
    public void ValidatorCatchesBrokenVoiceData()
    {
        var d = TestData.Game;
        var broken = new VoiceFile([new("Bad Id", "", "robot", "")], ["anna"], ["anna"], [],
            [new("Olga", "", "x", true, ["singer"], "", "https://example.com/x.tar.bz2")]);
        var data = DataTests.Copy(d, d.Countries, d.Politics, voice: broken);
        var problems = DataValidator.Validate(data);
        Assert.Contains(problems, p => p.Message.Contains("Bad Id"));
        Assert.Contains(problems, p => p.Message.Contains("robot"));
        Assert.Contains(problems, p => p.Message.Contains("нет фразы welcome"));
        Assert.Contains(problems, p => p.Message.Contains("anna"));
        Assert.Contains(problems, p => p.Message.Contains("macos"));
        Assert.Contains(problems, p => p.Message.Contains("«Olga»"));
        Assert.Contains(problems, p => p.Message.Contains("singer") || p.Message.Contains("роли"));
        Assert.Contains(problems, p => p.Message.Contains("архив sherpa-onnx"));
        Assert.Contains(problems, p => p.Message.Contains("роль anchor"));
    }
}
