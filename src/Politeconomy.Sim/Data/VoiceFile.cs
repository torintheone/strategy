namespace Politeconomy.Sim.Data;

// Озвучка. Поля описаны в data/README.md, смысл — в MODEL.md, «Озвучка».

/// <summary>
/// data/voice.json: фразы для заранее записанного голоса (где звучат и кто говорит), имена голосов, по которым
/// узнаётся женский или мужской голос системы, подсказки, как установить русский голос, и встроенные
/// нейросетевые голоса Piper (этап 10.3).
/// </summary>
public sealed record VoiceFile(
    IReadOnlyList<VoiceLineRecord> Lines,
    IReadOnlyList<string> FemaleNames,
    IReadOnlyList<string> MaleNames,
    IReadOnlyList<VoiceHintRecord> Hints,
    IReadOnlyList<BuiltinVoiceRecord>? Builtin = null)
{
    public IReadOnlyList<BuiltinVoiceRecord> BuiltinVoices => Builtin ?? [];
}

/// <summary>
/// Встроенный голос Piper: id (папка voices/&lt;id&gt;), имя в настройках, файл модели без «.onnx», пол, кого читает
/// (<see cref="Voice.VoiceSpeakers"/> и «minister»), лицензия записей и откуда скачан архив. Модели лежат рядом с
/// папкой data — в репозиторий не входят, их кладёт tools/fetch_voices.py (и CI в архив игры).
/// </summary>
public sealed record BuiltinVoiceRecord(string Id, string Name, string Model, bool Female, IReadOnlyList<string> Roles, string License, string Url);

/// <summary>
/// Заранее записанная фраза: id (имя файла записи game/audio/voice/&lt;id&gt;.ogg), текст, кто говорит
/// (<see cref="Voice.VoiceSpeakers"/>) и где в игре звучит. Пока записи нет, фразу читает синтезатор.
/// </summary>
public sealed record VoiceLineRecord(string Id, string Text, string Speaker, string Place);

/// <summary>Подсказка, как установить русский голос, для системы: windows, linux или macos.</summary>
public sealed record VoiceHintRecord(string System, string Text);

/// <summary>
/// Озвучка из data/balance.json (раздел voice): скорость речи по умолчанию и пределы ползунка, высота голоса, когда
/// пол голоса системы не совпадает с полом говорящего (FemalePitch — женщине мужским голосом, MalePitch — мужчине
/// женским), сколько строк доклада министра читать (ReportLines), на куски какой длины встроенный голос делит строку
/// (ChunkLength). MODEL.md, «Озвучка».
/// </summary>
public sealed class VoiceBalance
{
    public double Rate { get; init; } = 1;
    public double RateMin { get; init; } = 0.7;
    public double RateMax { get; init; } = 1.6;
    public double FemalePitch { get; init; } = 1.3;
    public double MalePitch { get; init; } = 0.75;
    public int ReportLines { get; init; } = 8;
    public int ChunkLength { get; init; } = 160;
}
