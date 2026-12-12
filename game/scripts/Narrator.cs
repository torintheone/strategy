using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Text;
using Politeconomy.Sim.Voice;

namespace Politeconomy.Game;

/// <summary>
/// Голос игры: читает текст синтезатором речи системы (в Windows — голоса из «Параметров», без интернета) и
/// проигрывает заранее записанные фразы из game/audio/voice/&lt;id&gt;.ogg, если они есть. Читает за раз одно: новая
/// фраза прерывает прежнюю; когда окно, которое читается, закрыли, голос замолкает. Читать ли само (телевыпуск,
/// события, фразы в окнах) — переключатель «Озвучка» в настройках; кнопки «Прослушать» читают всегда.
/// MODEL.md, «Озвучка».
/// </summary>
public partial class Narrator : Node
{
    const string RecordingsPath = "res://audio/voice/";

    GameData _data = null!;
    AudioStreamPlayer _player = null!;
    IReadOnlyList<VoiceInfo>? _voices;
    Control? _owner;

    /// <summary>Что голос читал последним (и для дымового теста, где голосов системы нет).</summary>
    public IReadOnlyList<string> LastLines { get; private set; } = [];
    /// <summary>Игрок нажал «Прослушать», а русского голоса нет: показать подсказку <see cref="Hint"/>.</summary>
    public event Action? VoiceMissing;

    /// <summary>Последняя заранее записанная фраза, которую просили сказать.</summary>
    public string? LastLine { get; private set; }

    public void Setup(GameData data)
    {
        _data = data;
        _player = new AudioStreamPlayer { Bus = "Master" };
        AddChild(_player);
    }

    /// <summary>Есть ли в системе синтез речи вообще (в Godot без него — пустой список голосов).</summary>
    public static bool Supported => DisplayServer.HasFeature(DisplayServer.Feature.TextToSpeech);

    /// <summary>Все голоса системы; список читается один раз.</summary>
    public IReadOnlyList<VoiceInfo> Voices => _voices ??= ReadVoices();

    public IReadOnlyList<VoiceInfo> Russian => VoicePicker.Russian(Voices);

    /// <summary>Подсказка, как установить русский голос, для этой системы.</summary>
    public string Hint => Narration.Hint(_data.Voice, OS.GetName() switch { "Windows" => "windows", "macOS" => "macos", _ => "linux" });

    static IReadOnlyList<VoiceInfo> ReadVoices()
    {
        if (!Supported)
            return [];
        var list = new List<VoiceInfo>();
        foreach (var voice in DisplayServer.TtsGetVoices())
            list.Add(new VoiceInfo(voice.TryGetValue("id", out var id) ? id.AsString() : "",
                voice.TryGetValue("name", out var name) ? name.AsString() : "", voice.TryGetValue("language", out var lang) ? lang.AsString() : ""));
        return list;
    }

    /// <summary>
    /// Прочесть строки: owner — окно, пока оно открыто, голос читает; female — пол говорящего (null — неважно);
    /// force — читать, даже если озвучка выключена (кнопка «Прослушать»). false — читать нечем (нет русского голоса)
    /// или озвучка выключена.
    /// </summary>
    public bool Say(Control? owner, IEnumerable<string> lines, bool? female, bool force = false)
    {
        if (!force && !GameSettings.Voice)
            return false;
        Stop();
        LastLines = lines.Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
        var choice = VoicePicker.Pick(Voices, GameSettings.VoiceId, female, _data.Voice, _data.VoiceBalance);
        if (choice == null || LastLines.Count == 0)
        {
            if (force && choice == null)
                VoiceMissing?.Invoke();
            return false;
        }
        _owner = owner;
        var volume = Mathf.RoundToInt(GameSettings.Volume("Master") * GameSettings.VoiceVolume * 100);
        var rate = GameSettings.VoiceRate(_data.VoiceBalance);
        foreach (var line in LastLines)
            DisplayServer.TtsSpeak(line, choice.Voice.Id, volume, (float)choice.Pitch, (float)rate);
        return true;
    }

    /// <summary>Заранее записанная фраза: запись, если она есть, иначе — синтезатор.</summary>
    public bool SayLine(Control? owner, string id, bool force = false)
    {
        if (!force && !GameSettings.Voice)
            return false;
        LastLine = id;
        if (Narration.Line(_data.Voice, id) is not { } line)
            return false;
        var path = RecordingsPath + id + ".ogg";
        if (ResourceLoader.Exists(path) && ResourceLoader.Load<AudioStream>(path) is { } stream)
        {
            Stop();
            LastLines = [line.Text];
            _owner = owner;
            _player.Stream = stream;
            _player.VolumeDb = Mathf.LinearToDb(Math.Max(GameSettings.VoiceVolume, 0.001f));
            _player.Play();
            return true;
        }
        return Say(owner, [Speech.Say(line.Text)], null, force);
    }

    public void Stop()
    {
        _owner = null;
        if (_player.Playing)
            _player.Stop();
        if (Supported && DisplayServer.TtsIsSpeaking())
            DisplayServer.TtsStop();
    }

    public override void _Process(double delta)
    {
        // Окно, которое читалось, закрыли — голос замолкает.
        if (_owner != null && (!IsInstanceValid(_owner) || !_owner.IsVisibleInTree()))
            Stop();
    }
}
