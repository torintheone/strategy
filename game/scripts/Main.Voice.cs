using Politeconomy.Game.UI;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;
using Politeconomy.Sim.Voice;

namespace Politeconomy.Game;

/// <summary>
/// Озвучка (этап 8.2): голос игры создаётся до интерфейса — его получают телевыпуск, события, экран «Ведомства» и
/// настройки. Фразы в окнах (итоги выборов, протест, газета…) произносятся в <see cref="CheckDialogs"/> и рядом.
/// </summary>
public partial class Main
{
    Narrator _narrator = null!;

    void BuildNarrator()
    {
        _narrator = new Narrator { Name = "Narrator" };
        AddChild(_narrator);
        _narrator.Setup(_data);
        // «Прослушать» без русского голоса — подсказка, как его установить.
        _narrator.VoiceMissing += () => _toasts.Push(_narrator.Hint);
    }

    /// <summary>
    /// Озвучка в дымовом тесте (голосов системы в нём нет, поэтому проверяется, что и когда голос взялся бы читать):
    /// телевыпуск читается постранично, событие — докладом, доклад министра — по кнопке; фразы в окнах есть в данных;
    /// переключатель в настройках работает, под ним — подсказка или число голосов; весь текст без знаков, которые
    /// голос прочтёт неверно.
    /// </summary>
    bool SmokeVoice(WorldSnapshot snapshot)
    {
        var was = GameSettings.Voice;
        GameSettings.Voice = true;
        CloseDialogs();
        var ok = true;
        if (snapshot.News.LastBroadcast("RUS") is { } show)
        {
            _broadcastDialog.Show(show);
            ok &= _narrator.LastLines.SequenceEqual(Narration.BroadcastPage(show, 0));
            _broadcastDialog.Next();
            ok &= _narrator.LastLines.SequenceEqual(Narration.BroadcastPage(show, 1));
            _broadcastDialog.Visible = false;
        }
        else
            ok = false;
        var post = _data.Government.Posts.First(p => p.Id == "finance");
        var minister = snapshot.Countries["RUS"].Government?.Minister("finance");
        var report = Narration.Report(post, minister, MinistryReport.Lines(_data, post, snapshot.Countries["RUS"], snapshot, minister), _data.VoiceBalance);
        ok &= report.Count >= 2 && _narrator.Say(_ministries, report, minister?.Female, force: true) == _narrator.Russian.Count > 0
              && _narrator.LastLines.SequenceEqual(report);
        _narrator.SayLine(null, VoiceLines.Welcome);
        ok &= _narrator.LastLine == VoiceLines.Welcome && _narrator.LastLines.Count == 1;
        ok &= VoiceLines.Used.All(id => Narration.Line(_data.Voice, id) != null);
        ok &= !_settings.VoiceEnabled.Disabled && _settings.VoiceHint.Text.Length > 0 && _narrator.Hint.Length > 0;
        GameSettings.Voice = false;
        ok &= !_narrator.SayLine(null, VoiceLines.Protest);
        GameSettings.Voice = was;
        _narrator.Stop();
        return ok;
    }
}
