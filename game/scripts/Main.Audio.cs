using Politeconomy.Sim.Audio;
using Politeconomy.Sim.Engine;

namespace Politeconomy.Game;

/// <summary>
/// Музыка и звуки (часть 8.3): настроение музыки по снимку мира (в главном меню — тема меню), звук открытия экрана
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
        _music = new MusicPlayer { Name = "Music" };
        AddChild(_music);
        _music.Setup(_data);
        _sounds = new SoundBoard { Name = "Sounds" };
        AddChild(_sounds);
        _sounds.Setup();
    }

    void UpdateAudio(WorldSnapshot snapshot)
    {
        _music.SetMood(MenuOpen ? MusicMoods.Menu : MusicMoods.Of(snapshot, _data.MusicBalance));
        var screen = ScreenOpen;
        var dialog = _eventDialog.Visible;
        if ((screen && !_screenWasOpen) || (dialog && !_eventWasOpen))
            _sounds.Play(Sounds.Open);
        _screenWasOpen = screen;
        _eventWasOpen = dialog;
    }

    /// <summary>
    /// Музыка и звуки в дымовом тесте (звуковой карты в CI нет — проверяется выбор): у России в войне звучит тема войны,
    /// и играет одна из её записей, в меню — тема меню; все звуки игры есть файлами и проигрываются; нажатие кнопки щёлкает.
    /// </summary>
    bool SmokeAudio(WorldSnapshot snapshot)
    {
        var mood = MusicMoods.Of(snapshot, _data.MusicBalance);
        _music.SetMood(MusicMoods.Menu);
        var menu = _music.Mood == MusicMoods.Menu;
        _music.SetMood(mood);
        var sounds = Sounds.Used.All(_sounds.Has);
        var before = _sounds.Played;
        var button = new Godot.Button();
        _uiRoot.AddChild(button);
        button.EmitSignal(Godot.BaseButton.SignalName.Pressed);
        var clicked = _sounds.Played == before + 1 && _sounds.Last == Sounds.Click;
        button.QueueFree();
        Godot.GD.Print($"Музыка: настроение {mood}, запись {_music.Track ?? "нет файла"}, смен {_music.MoodChanges}; звуков {_sounds.Played}");
        return mood == MusicMoods.War && menu && _music.Mood == MusicMoods.War && _music.Track != null && sounds && clicked;
    }
}
