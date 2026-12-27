using Politeconomy.Sim.Audio;
using Politeconomy.Sim.Engine;

namespace Politeconomy.Game;

/// <summary>
/// Музыка и звуки (часть 8.3): настроение музыки по снимку мира (в меню до начала партии — тема меню), звук открытия экрана
/// и окна события. Звуки окон (толпа, аплодисменты, машинка) — рядом с фразами озвучки в <see cref="CheckDialogs"/>.
/// </summary>
public partial class Main
{
    MusicPlayer _music = null!;
    SoundBoard _sounds = null!;
    bool _screenWasOpen;
    bool _eventWasOpen;

    void BuildAudio()
    {
        _music = MusicPlayer.Shared(GetTree(), _data);
        _sounds = new SoundBoard { Name = "Sounds" };
        AddChild(_sounds);
        _sounds.Setup();
    }

    void UpdateAudio(WorldSnapshot snapshot)
    {
        _music.SetMood(MoodNow(snapshot));
        _music.UnderVoice = _narrator.Speaking;
        var screen = ScreenOpen;
        var dialog = _eventDialog.Visible;
        if ((screen && !_screenWasOpen) || (dialog && !_eventWasOpen))
            _sounds.Play(Sounds.Open);
        _screenWasOpen = screen;
        _eventWasOpen = dialog;
    }

    /// <summary>Тема меню — только до начала партии: меню, открытое во время игры, музыку не меняет (D-399).</summary>
    string MoodNow(WorldSnapshot snapshot) =>
        MenuOpen && !_menu.InGame ? MusicMoods.Menu : MusicMoods.Of(snapshot, _data.MusicBalance);

    /// <summary>
    /// Музыка и звуки в дымовом тесте (звуковой карты в CI нет — проверяется выбор): у России в войне звучит тема войны,
    /// и играет одна из её записей, в меню до начала партии — тема меню, меню во время партии музыку не трогает, а прерванная
    /// запись продолжается, а не начинается заново; все звуки игры есть файлами и проигрываются; нажатие кнопки щёлкает.
    /// </summary>
    bool SmokeAudio(WorldSnapshot snapshot)
    {
        var mood = MusicMoods.Of(snapshot, _data.MusicBalance);
        _music.SetMood(mood);
        var (track, changes) = (_music.Track, _music.MoodChanges);
        _menu.Open(inGame: true); // само окно, без паузы: здесь проверяется только музыка
        UpdateAudio(snapshot);
        var kept = _music.Mood == mood && _music.MoodChanges == changes;
        _menu.Visible = false;
        UpdateAudio(snapshot);
        kept &= _music.Track == track && _music.MoodChanges == changes;
        _menu.Open(inGame: false);
        var menu = MoodNow(snapshot) == MusicMoods.Menu;
        _menu.Visible = false;
        // Быстрый возврат (прежняя запись ещё затихает) и возврат после другой темы — оба без начала заново.
        _music.SetMood(MusicMoods.Menu);
        menu &= _music.Mood == MusicMoods.Menu;
        _music.SetMood(MusicMoods.Calm);
        var starts = _music.FreshStarts;
        _music.SetMood(MusicMoods.Menu);
        _music.SetMood(mood);
        var resumed = _music.FreshStarts == starts && _music.Track == track;
        var sounds = Sounds.Used.All(_sounds.Has);
        var before = _sounds.Played;
        var button = new Godot.Button();
        _uiRoot.AddChild(button);
        button.EmitSignal(Godot.BaseButton.SignalName.Pressed);
        var clicked = _sounds.Played == before + 1 && _sounds.Last == Sounds.Click;
        button.QueueFree();
        Godot.GD.Print($"Музыка: настроение {mood}, запись {_music.Track ?? "нет файла"}, смен {_music.MoodChanges}, меню не трогает {kept}, продолжается {resumed}; звуков {_sounds.Played}");
        return mood == MusicMoods.War && menu && kept && resumed && _music.Mood == MusicMoods.War && _music.Track != null && sounds && clicked;
    }
}
