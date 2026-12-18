using Godot;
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
    string? _dataDirectory;

    void BuildNarrator()
    {
        _narrator = new Narrator { Name = "Narrator" };
        AddChild(_narrator);
        _narrator.Setup(_data, _dataDirectory);
        // «Прослушать» без русского голоса — подсказка, как его установить.
        _narrator.VoiceMissing += () => _toasts.Push(_narrator.Hint);
    }

    Task<bool>? _smokeBuiltin;

    /// <summary>
    /// Встроенные голоса в дымовом тесте (10.3): каждый, чья модель лежит в voices, готовит фразу — речь длиннее
    /// полсекунды и не тишина. Голоса загружаются секунды, поэтому проверка идёт в фоне с первого шага. Сколько
    /// голосов нашлось, пишется в журнал: CI скачивает все и сверяет число.
    /// </summary>
    void StartSmokeBuiltinVoice()
    {
        var builtin = _narrator.Builtin;
        var voices = builtin?.Available ?? [];
        GD.Print($"Встроенные голоса: {voices.Count}");
        _smokeBuiltin = Task.Run(() => voices.All(v =>
        {
            var clip = builtin!.Render(v, "Добрый вечер. В эфире «Итоги месяца».", 1);
            var ok = clip != null && clip.Pcm.Length > clip.SampleRate && clip.Pcm.Any(b => b != 0);
            if (!ok)
                GD.PrintErr($"Встроенный голос {v.Id} не прочёл фразу: {builtin.LastError}");
            return ok;
        }));
    }

    bool SmokeBuiltinVoice()
    {
        if (_smokeBuiltin == null || !_smokeBuiltin.Wait(TimeSpan.FromSeconds(30)) || !_smokeBuiltin.Result)
            return false;
        var builtin = _narrator.Builtin?.Available ?? [];
        if (builtin.Count == 0)
            return true;
        // Автоматически ведущего-мужчину читает встроенный голос, а чтение идёт кусками на фоне.
        var was = (GameSettings.Voice, GameSettings.VoiceId);
        (GameSettings.Voice, GameSettings.VoiceId) = (true, "");
        var ok = _narrator.Say(null, ["Первая фраза. Вторая фраза."], false, role: VoiceSpeakers.Anchor)
                 && _narrator.LastVoice?.Builtin != null && _narrator.Speaking;
        _narrator.Stop();
        ok &= !_narrator.Speaking;
        (GameSettings.Voice, GameSettings.VoiceId) = was;
        return ok;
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
        ok &= report.Count >= 2 && _narrator.Say(_ministries, report, minister?.Female, force: true, role: VoiceSpeakers.Minister) == _narrator.Russian.Count > 0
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
