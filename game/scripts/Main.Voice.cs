using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Voice;

namespace Politeconomy.Game;

/// <summary>
/// Озвучка: голос игры создаётся до интерфейса — его получают телевыпуск, события и настройки. Реплики в окнах (итоги
/// выборов, протест, газета…) звучат в <see cref="CheckDialogs"/> и рядом.
/// </summary>
public partial class Main
{
    Narrator _narrator = null!;

    void BuildNarrator()
    {
        _narrator = new Narrator { Name = "Narrator" };
        AddChild(_narrator);
        _narrator.Setup(_data);
    }

    /// <summary>
    /// Озвучка в дымовом тесте: у каждой реплики есть запись; событие называет свою категорию, телевыпуск — приветствие
    /// и прощание, а между ними молчит; закрытое окно обрывает реплику; выключенная озвучка молчит, но «Прослушать» работает.
    /// </summary>
    bool SmokeVoice(WorldSnapshot snapshot)
    {
        var was = GameSettings.Voice;
        GameSettings.Voice = true;
        CloseDialogs();
        var ok = _data.Voice.Lines.All(l => Narrator.Has(l.Id));
        Godot.GD.Print($"Озвучка: записей {_data.Voice.Lines.Count(l => Narrator.Has(l.Id))} из {_data.Voice.Lines.Count}");
        if (snapshot.News.LastBroadcast("RUS") is { } show)
        {
            _broadcastDialog.Show(show);
            ok &= _narrator.LastLine == VoiceLines.BroadcastOpen(show.Id) && _narrator.Speaking;
            _broadcastDialog.Next();
            ok &= !_narrator.Speaking;
            for (var page = 2; page < _broadcastDialog.Pages; page++)
                _broadcastDialog.Next();
            ok &= _narrator.LastLine == VoiceLines.BroadcastClose && _narrator.Speaking;
            _broadcastDialog.Visible = false;
            _narrator._Process(0);
            ok &= !_narrator.Speaking;
        }
        else
            ok = false;
        _eventDialog.Show(new PendingEventSnapshot(-1, "earthquake", "Катастрофа", "#b5651d", "Проверка голоса", "", snapshot.Date, snapshot.Date.AddDays(30),
            "", null, [], [], null, "RUS"));
        ok &= _narrator.LastLine == VoiceLines.Event("disaster");
        _eventDialog.Visible = false;
        GameSettings.Voice = false;
        ok &= !_narrator.SayLine(null, VoiceLines.Protest) && _narrator.SayLine(null, VoiceLines.TakePower, force: true);
        ok &= !_settings.VoiceEnabled.Disabled;
        GameSettings.Voice = was;
        _narrator.Stop();
        return ok;
    }
}
