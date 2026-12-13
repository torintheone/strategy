using Godot;
using Politeconomy.Sim.Audio;
using Politeconomy.Sim.Data;

namespace Politeconomy.Game;

/// <summary>
/// Фоновая музыка (часть 8.3): записи классики из game/audio/music/&lt;id&gt;.ogg по настроению — меню, мирное время,
/// кризис, война, ночь выборов (<see cref="MusicMoods"/>). Смена настроения — плавный переход за Crossfade секунд;
/// запись доиграла — пауза и следующая того же настроения. Записи, которых нет, пропускаются. Шина «Music».
/// </summary>
public partial class MusicPlayer : Node
{
    const string Folder = "res://audio/music/";

    MusicFile _music = null!;
    MusicBalance _balance = null!;
    readonly AudioStreamPlayer[] _players = new AudioStreamPlayer[2];
    int _current;
    float _fade = 1;
    double _wait = -1;
    readonly RandomNumberGenerator _random = new();

    /// <summary>Какое настроение звучит и какая запись (null — записи этого настроения нет).</summary>
    public string? Mood { get; private set; }
    public string? Track { get; private set; }
    /// <summary>Сколько раз сменилось настроение — для дымового теста.</summary>
    public int MoodChanges { get; private set; }

    public void Setup(GameData data)
    {
        _music = data.Music;
        _balance = data.MusicBalance;
        _random.Randomize();
        for (var i = 0; i < 2; i++)
        {
            _players[i] = new AudioStreamPlayer { Bus = "Music", VolumeDb = -80 };
            AddChild(_players[i]);
            _players[i].Finished += OnFinished;
        }
    }

    public static bool Has(string id) => ResourceLoader.Exists(Folder + id + ".ogg");

    /// <summary>Настроение изменилось — новая запись этого настроения плавно сменяет прежнюю.</summary>
    public void SetMood(string mood)
    {
        if (mood == Mood)
            return;
        Mood = mood;
        MoodChanges++;
        PlayNext(crossfade: true);
    }

    void PlayNext(bool crossfade)
    {
        _wait = -1;
        var next = MusicMoods.Next(_music, Mood!, Track, _random.RandiRange(0, 99), Has);
        Track = next?.Id;
        if (next == null || ResourceLoader.Load<AudioStream>(Folder + next.Id + ".ogg") is not { } stream)
        {
            _fade = 0;
            _current = 1 - _current; // прежняя запись затихает, новой нет
            return;
        }
        _current = 1 - _current;
        var player = _players[_current];
        player.Stream = stream;
        player.VolumeDb = crossfade ? -80 : 0;
        player.Play();
        _fade = crossfade && _balance.Crossfade > 0 ? 0 : 1;
    }

    void OnFinished()
    {
        if (_players[_current].Playing)
            return; // доиграла прежняя, затухавшая
        var pause = _balance.Pause;
        _wait = pause.Count == 2 ? _random.RandfRange((float)pause[0], (float)pause[1]) : 0;
    }

    public override void _Process(double delta)
    {
        if (_wait >= 0)
        {
            _wait -= delta;
            if (_wait < 0)
                PlayNext(crossfade: false);
        }
        if (_fade >= 1)
            return;
        _fade = Math.Min(1, _fade + (float)(delta / Math.Max(_balance.Crossfade, 0.01)));
        var incoming = _players[_current];
        var outgoing = _players[1 - _current];
        if (incoming.Playing)
            incoming.VolumeDb = Mathf.LinearToDb(Math.Max(_fade, 0.0001f));
        if (outgoing.Playing)
        {
            outgoing.VolumeDb = Mathf.LinearToDb(Math.Max(1 - _fade, 0.0001f));
            if (_fade >= 1)
                outgoing.Stop();
        }
    }
}
