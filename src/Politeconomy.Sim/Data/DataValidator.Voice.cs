using Politeconomy.Sim.Voice;

namespace Politeconomy.Sim.Data;

public static partial class DataValidator
{
    /// <summary>Озвучка (voice.json): реплики в порядке, и у каждой категории событий есть своя.</summary>
    static void ValidateVoice(GameData data, Action<string, string> add)
    {
        const string file = "voice.json";
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in data.Voice.Lines)
        {
            if (string.IsNullOrWhiteSpace(line.Id) || line.Id.Any(c => !(c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_')))
                add(file, $"фраза «{line.Id}»: id — только строчные латинские буквы, цифры и _ (это имя файла записи)");
            if (!ids.Add(line.Id))
                add(file, $"фраза {line.Id} повторяется");
            if (string.IsNullOrWhiteSpace(line.Text) || string.IsNullOrWhiteSpace(line.Place))
                add(file, $"фраза {line.Id}: нет текста или места в игре");
            if (!VoiceSpeakers.All.Contains(line.Speaker))
                add(file, $"фраза {line.Id}: неизвестный говорящий «{line.Speaker}»");
        }
        foreach (var id in VoiceLines.Used.Concat(data.Events.Categories.Select(c => VoiceLines.Event(c.Id))).Where(id => !ids.Contains(id)))
            add(file, $"нет фразы {id}: игра её произносит");
    }
}
