namespace Politeconomy.Sim.Data;

// Озвучка. Поля описаны в data/README.md, смысл — в MODEL.md, «Озвучка».

/// <summary>
/// data/voice.json: фразы для заранее записанного голоса (где звучат и кто говорит), имена голосов, по которым
/// узнаётся женский или мужской голос системы, и подсказки, как установить русский голос.
/// </summary>
public sealed record VoiceFile(
    IReadOnlyList<VoiceLineRecord> Lines,
    IReadOnlyList<string> FemaleNames,
    IReadOnlyList<string> MaleNames,
    IReadOnlyList<VoiceHintRecord> Hints);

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
/// женским), сколько строк доклада министра читать (ReportLines). MODEL.md, «Озвучка».
/// </summary>
public sealed class VoiceBalance
{
    public double Rate { get; init; } = 1;
    public double RateMin { get; init; } = 0.7;
    public double RateMax { get; init; } = 1.6;
    public double FemalePitch { get; init; } = 1.3;
    public double MalePitch { get; init; } = 0.75;
    public int ReportLines { get; init; } = 8;
}
