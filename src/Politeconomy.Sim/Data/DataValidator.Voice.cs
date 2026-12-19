using Politeconomy.Sim.Voice;

namespace Politeconomy.Sim.Data;

public static partial class DataValidator
{
    /// <summary>Озвучка (voice.json и раздел voice в balance.json).</summary>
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
        foreach (var id in VoiceLines.Used.Where(id => !ids.Contains(id)))
            add(file, $"нет фразы {id}: игра её произносит");
        if (data.Voice.FemaleNames.Count == 0 || data.Voice.MaleNames.Count == 0)
            add(file, "нужны имена женских и мужских голосов");
        foreach (var name in data.Voice.FemaleNames.Intersect(data.Voice.MaleNames, StringComparer.Ordinal))
            add(file, $"имя голоса {name} и в женских, и в мужских");
        foreach (var name in data.Voice.FemaleNames.Concat(data.Voice.MaleNames).Where(n => n != n.ToLowerInvariant() || n.Contains(' ')))
            add(file, $"имя голоса «{name}»: одно слово строчными буквами");
        foreach (var system in new[] { "windows", "linux", "macos" }.Where(s => data.Voice.Hints.All(h => h.System != s)))
            add(file, $"нет подсказки для {system}");
        var builtinIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var v in data.Voice.BuiltinVoices)
        {
            if (string.IsNullOrWhiteSpace(v.Id) || v.Id.Any(c => c is not (>= 'a' and <= 'z')))
                add(file, $"встроенный голос «{v.Id}»: id — только строчные латинские буквы (это имя папки)");
            if (!builtinIds.Add(v.Id))
                add(file, $"встроенный голос {v.Id} повторяется");
            if (string.IsNullOrWhiteSpace(v.Name) || string.IsNullOrWhiteSpace(v.Model) || string.IsNullOrWhiteSpace(v.License))
                add(file, $"встроенный голос {v.Id}: нужны имя, модель и лицензия");
            if (!v.Url.StartsWith("https://github.com/", StringComparison.Ordinal) || !v.Url.EndsWith(v.Model + ".tar.bz2", StringComparison.Ordinal))
                add(file, $"встроенный голос {v.Id}: url — архив sherpa-onnx на GitHub с моделью {v.Model}");
            if (v.Roles.Count == 0 || v.Roles.Any(r => !VoiceSpeakers.Roles.Contains(r)))
                add(file, $"встроенный голос {v.Id}: роли — из {string.Join(", ", VoiceSpeakers.Roles)}");
        }
        if (data.Voice.BuiltinVoices.Count > 0)
            foreach (var role in VoiceSpeakers.Roles.Where(r => data.Voice.BuiltinVoices.All(v => !v.Roles.Contains(r))))
                add(file, $"роль {role} не читает ни один встроенный голос");

        var b = data.VoiceBalance;
        if (!(b.RateMin > 0 && b.RateMin <= b.Rate && b.Rate <= b.RateMax && b.RateMax <= 3))
            add("balance.json", "voice: нужно 0 < rate_min ≤ rate ≤ rate_max ≤ 3");
        if (b.FemalePitch is <= 0 or > 2 || b.MalePitch is <= 0 or > 2)
            add("balance.json", "voice: высота голоса — от 0 до 2");
        if (b.ReportLines < 0)
            add("balance.json", "voice: report_lines не меньше 0");
        if (b.ChunkLength < 40)
            add("balance.json", "voice: chunk_length не меньше 40");
    }
}
