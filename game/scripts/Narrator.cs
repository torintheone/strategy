using Godot;
using Politeconomy.Sim.Data;

namespace Politeconomy.Game;

/// <summary>
/// Голос игры: проигрывает реплики, записанные заранее, — game/audio/voice/&lt;id&gt;.ogg, тексты в data/voice.json.
/// Говорит за раз одно: новая реплика прерывает прежнюю; когда окно, к которому она относится, закрыли, голос замолкает.
/// Звучит, если в настройках включена «Озвучка». MODEL.md, «Озвучка».
/// </summary>
public partial class Narrator : Node
{
    const string RecordingsPath = "res://audio/voice/";

    GameData _data = null!;
    AudioStreamPlayer _player = null!;
    Control? _owner;

    /// <summary>Последняя реплика, которую сказал голос.</summary>
    public string? LastLine { get; private set; }

    public void Setup(GameData data)
    {
        _data = data;
        _player = new AudioStreamPlayer { Bus = "Master" };
        AddChild(_player);
    }

    /// <summary>Есть ли запись реплики.</summary>
    public static bool Has(string id) => ResourceLoader.Exists(RecordingsPath + id + ".ogg");

    /// <summary>Говорит ли голос сейчас: музыка на это время тише.</summary>
    public bool Speaking => _player.Playing;

    /// <summary>
    /// Сказать реплику: owner — окно, пока оно открыто, голос говорит (null — без окна); force — даже если озвучка
    /// выключена («Прослушать» в настройках). false — озвучка выключена или записи нет.
    /// </summary>
    public bool SayLine(Control? owner, string id, bool force = false)
    {
        if (!force && !GameSettings.Voice)
            return false;
        if (_data.Voice.Line(id) == null || !Has(id) || ResourceLoader.Load<AudioStream>(RecordingsPath + id + ".ogg") is not { } stream)
            return false;
        LastLine = id;
        _owner = owner;
        _player.Stream = stream;
        SetVolume(GameSettings.VoiceVolume);
        _player.Play();
        return true;
    }

    /// <summary>Громкость голоса от 0 до 1 — сразу, даже посреди реплики.</summary>
    public void SetVolume(float volume) => _player.VolumeDb = Mathf.LinearToDb(Math.Max(volume, 0.001f));

    public void Stop()
    {
        _owner = null;
        _player.Stop();
    }

    /// <summary>Перед выходом из игры: замолчать и отпустить запись.</summary>
    public void Silence()
    {
        Stop();
        _player.Stream = null;
    }

    public override void _Process(double delta)
    {
        // Окно, к которому относилась реплика, закрыли — голос замолкает.
        if (_owner != null && (!IsInstanceValid(_owner) || !_owner.IsVisibleInTree()))
            Stop();
    }
}
