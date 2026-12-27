using Godot;
using Politeconomy.Sim.Audio;
using Politeconomy.Sim.Data;

namespace Politeconomy.Game;

/// <summary>
/// Фоновая музыка (часть 8.3): записи классики из game/audio/music/&lt;id&gt;.ogg по настроению — меню, мирное время,
/// кризис, война, ночь выборов (<see cref="MusicMoods"/>). Смена настроения — плавный переход за Crossfade секунд;
/// запись доиграла — пауза и следующая того же настроения. Вернулось прежнее настроение — его запись продолжается с того же
/// места (D-399). Записи, которых нет, пропускаются. Шина «Music». Проигрыватель один на всю игру и живёт рядом со сценой, а не
/// в ней: загрузка, новая игра и смена стиля перезапускают сцену, а музыка не прерывается.
/// </summary>
public partial class MusicPlayer : Node
{
    const string Folder = "res://audio/music/";

    MusicFile _music = null!;
    MusicBalance _balance = null!;
    static MusicPlayer? _shared;

    readonly AudioStreamPlayer[] _players = new AudioStreamPlayer[2];
    readonly string?[] _playerMoods = new string?[2];
    /// <summary>Последняя запись каждого настроения и место, где её прервали (null — доиграла до конца).</summary>
    readonly Dictionary<string, (string Track, float? Position)> _heard = new(StringComparer.Ordinal);
    int _current;
    float _fade = 1;
    float _level = 1;
    double _wait = -1;
    readonly RandomNumberGenerator _random = new();

    /// <summary>Звучит реплика: музыка играет на доле <see cref="MusicBalance.VoiceLevel"/> громкости.</summary>
    public bool UnderVoice { get; set; }

    /// <summary>Какое настроение звучит и какая запись (null — записи этого настроения нет).</summary>
    public string? Mood { get; private set; }
    public string? Track { get; private set; }
    /// <summary>Сколько раз сменилось настроение — для дымового теста.</summary>
    public int MoodChanges { get; private set; }
    /// <summary>Сколько раз запись начиналась с самого начала — для дымового теста.</summary>
    public int FreshStarts { get; private set; }

    /// <summary>Общий проигрыватель: при первом запуске сцены создаётся, после перезапуска — тот же самый.</summary>
    public static MusicPlayer Shared(SceneTree tree, GameData data)
    {
        if (_shared == null || !IsInstanceValid(_shared))
        {
            _shared = new MusicPlayer { Name = "Music" };
            _shared.CreatePlayers();
            tree.Root.CallDeferred(Node.MethodName.AddChild, _shared); // корень ещё собирает сцену
        }
        _shared._music = data.Music;
        _shared._balance = data.MusicBalance;
        return _shared;
    }

    void CreatePlayers()
    {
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
        if (mood == Mood || !IsInsideTree())
            return;
        if (Mood != null && Track != null && _players[_current].Playing)
            _heard[Mood] = (Track, _players[_current].GetPlaybackPosition());
        Mood = mood;
        MoodChanges++;
        var other = 1 - _current;
        if (_players[other].Playing && _playerMoods[other] == mood)
        {
            // Прежняя запись этого настроения ещё не затихла — она снова набирает громкость.
            _current = other;
            Track = _heard[mood].Track;
            _wait = -1;
            _fade = 1 - _fade;
            return;
        }
        PlayNext(crossfade: true);
    }

    void PlayNext(bool crossfade)
    {
        _wait = -1;
        var heard = _heard.TryGetValue(Mood!, out var last);
        var next = heard && last.Position != null && Has(last.Track)
            ? _music.Tracks.FirstOrDefault(t => t.Id == last.Track)
            : MusicMoods.Next(_music, Mood!, heard ? last.Track : null, _random.RandiRange(0, 99), Has);
        var from = heard && next?.Id == last.Track ? last.Position ?? 0 : 0;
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
        player.VolumeDb = crossfade ? -80 : Mathf.LinearToDb(_level);
        player.Play(from);
        _playerMoods[_current] = Mood;
        _heard[Mood!] = (next.Id, null);
        if (from <= 0)
            FreshStarts++;
        _fade = crossfade && _balance.Crossfade > 0 ? 0 : 1;
    }

    /// <summary>Перед выходом из игры: замолчать и отпустить записи.</summary>
    public void Silence()
    {
        SetProcess(false);
        foreach (var player in _players)
        {
            player.Stop();
            player.Stream = null;
        }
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
        var level = UnderVoice ? (float)_balance.VoiceLevel : 1;
        if (_fade >= 1 && Mathf.IsEqualApprox(_level, level))
            return;
        // Под реплику музыка затихает и возвращается плавно, примерно за полсекунды.
        _level = Mathf.MoveToward(_level, level, (float)delta * 1.5f);
        _fade = Math.Min(1, _fade + (float)(delta / Math.Max(_balance.Crossfade, 0.01)));
        var incoming = _players[_current];
        var outgoing = _players[1 - _current];
        if (incoming.Playing)
            incoming.VolumeDb = Mathf.LinearToDb(Math.Max(_fade * _level, 0.0001f));
        if (outgoing.Playing)
        {
            outgoing.VolumeDb = Mathf.LinearToDb(Math.Max((1 - _fade) * _level, 0.0001f));
            if (_fade >= 1)
                outgoing.Stop();
        }
    }
}
