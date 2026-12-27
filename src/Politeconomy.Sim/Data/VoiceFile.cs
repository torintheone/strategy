namespace Politeconomy.Sim.Data;

// Озвучка. Поля описаны в data/README.md, смысл — в MODEL.md, «Озвучка».

/// <summary>data/voice.json: реплики, записанные заранее, — что сказано, кто говорит и где звучит.</summary>
public sealed record VoiceFile(IReadOnlyList<VoiceLineRecord> Lines)
{
    public VoiceLineRecord? Line(string id) => Lines.FirstOrDefault(l => l.Id == id);
}

/// <summary>
/// Записанная реплика: id (имя файла записи game/audio/voice/&lt;id&gt;.ogg), текст, кто говорит
/// (<see cref="Voice.VoiceSpeakers"/>) и где в игре звучит.
/// </summary>
public sealed record VoiceLineRecord(string Id, string Text, string Speaker, string Place);
