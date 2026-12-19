using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Text;
using Politeconomy.Sim.Voice;

namespace Politeconomy.Game;

/// <summary>
/// Голос игры: читает текст встроенным нейросетевым голосом Piper (<see cref="BuiltinVoice"/>, этап 10.3) или
/// синтезатором речи системы (в Windows — голоса из «Параметров», запасной вариант), без интернета, и проигрывает
/// заранее записанные фразы из game/audio/voice/&lt;id&gt;.ogg, если они есть. Читает за раз одно: новая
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
    BuiltinVoice? _builtin;
    bool _builtinSpeaking;
    Control? _owner;

    /// <summary>Что голос читал последним (и для дымового теста, где голосов системы нет).</summary>
    public IReadOnlyList<string> LastLines { get; private set; } = [];
    /// <summary>Игрок нажал «Прослушать», а русского голоса нет: показать подсказку <see cref="Hint"/>.</summary>
    public event Action? VoiceMissing;

    /// <summary>Последняя заранее записанная фраза, которую просили сказать.</summary>
    public string? LastLine { get; private set; }

    /// <param name="dataDirectory">Папка data: встроенные голоса лежат рядом, в voices.</param>
    public void Setup(GameData data, string? dataDirectory)
    {
        _data = data;
        _player = new AudioStreamPlayer { Bus = "Master" };
        AddChild(_player);
        _builtin = new BuiltinVoice(dataDirectory, data.Voice.BuiltinVoices);
    }

    public override void _ExitTree()
    {
        _builtin?.Dispose();
        _builtin = null;
    }

    /// <summary>Встроенные голоса Piper, модели которых есть (без них — пусто, читает голос системы).</summary>
    public BuiltinVoice? Builtin => _builtin;

    /// <summary>Есть ли в системе синтез речи вообще (в Godot без него — пустой список голосов).</summary>
    public static bool Supported => DisplayServer.HasFeature(DisplayServer.Feature.TextToSpeech);

    /// <summary>Встроенные голоса (первыми), затем голоса системы; список читается один раз.</summary>
    public IReadOnlyList<VoiceInfo> Voices => _voices ??=
        [.. (_builtin?.Available ?? []).Select(VoiceInfo.Of), .. ReadVoices()];

    public IReadOnlyList<VoiceInfo> Russian => VoicePicker.Russian(Voices);

    /// <summary>Голоса для настроек: встроенные первыми, затем русские голоса системы.</summary>
    public IReadOnlyList<VoiceInfo> Choices => [.. Russian.Where(v => v.Builtin != null), .. Russian.Where(v => v.Builtin == null)];

    /// <summary>Каким голосом прочитана последняя фраза (null — ничем).</summary>
    public VoiceInfo? LastVoice { get; private set; }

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
    /// role — кто говорит (<see cref="VoiceSpeakers"/>: голос за кадром, ведущий, министр); force — читать, даже если
    /// озвучка выключена (кнопка «Прослушать»). false — читать нечем (нет русского голоса) или озвучка выключена.
    /// </summary>
    public bool Say(Control? owner, IEnumerable<string> lines, bool? female, bool force = false, string role = VoiceSpeakers.Narrator)
    {
        if (!force && !GameSettings.Voice)
            return false;
        Stop();
        LastLines = lines.Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
        var choice = VoicePicker.Pick(Voices, GameSettings.VoiceId, female, _data.Voice, _data.VoiceBalance, role);
        LastVoice = choice?.Voice;
        if (choice == null || LastLines.Count == 0)
        {
            if (force && choice == null)
                VoiceMissing?.Invoke();
            return false;
        }
        _owner = owner;
        if (choice.Voice.Builtin is { } builtin && _builtin != null)
        {
            // Встроенный голос: строки — кусками по концам предложений, первый звучит через доли секунды.
            var chunks = LastLines.SelectMany(l => Narration.Chunks(l, _data.VoiceBalance.ChunkLength));
            _builtin.Speak(builtin, chunks, GameSettings.VoiceRate(_data.VoiceBalance));
            _builtinSpeaking = true;
            return true;
        }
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
        var role = line.Speaker;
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
        return Say(owner, [Speech.Say(line.Text)], null, force, role);
    }

    /// <summary>Говорит ли голос сейчас (встроенный или запись; голос системы сам за собой следит).</summary>
    public bool Speaking => _player.Playing || (_builtinSpeaking && (_builtin?.Busy ?? false));

    public void Stop()
    {
        _owner = null;
        _builtinSpeaking = false;
        _builtin?.Cancel();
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
        // Встроенный голос: следующий готовый кусок — сразу, как отзвучал прежний.
        if (_builtinSpeaking && !_player.Playing && _builtin != null)
        {
            if (_builtin.TryNext(out var clip))
            {
                _player.Stream = BuiltinVoice.Stream(clip);
                _player.VolumeDb = Mathf.LinearToDb(Math.Max(GameSettings.VoiceVolume, 0.001f));
                _player.Play();
            }
            else if (!_builtin.Busy)
                _builtinSpeaking = false;
        }
    }
}
