using Politeconomy.Sim.Data;

namespace Politeconomy.Sim.Voice;

/// <summary>
/// Голос: установленный в системе (id, название, язык «ru-RU», «ru_RU», «rus») или встроенный Piper — тогда
/// <see cref="Builtin"/> — его запись из voice.json, а id — «piper:&lt;id&gt;».
/// </summary>
public sealed record VoiceInfo(string Id, string Name, string Language, BuiltinVoiceRecord? Builtin = null)
{
    public const string BuiltinPrefix = "piper:";

    public static VoiceInfo Of(BuiltinVoiceRecord voice) => new(BuiltinPrefix + voice.Id, voice.Name, "ru", voice);
}

/// <summary>Чем читать фразу: голос и высота (1 — без изменений).</summary>
public sealed record VoiceChoice(VoiceInfo Voice, double Pitch);

/// <summary>
/// Выбор голоса. Читаем только русскими голосами: другой голос прочтёт русский текст неверно или промолчит.
/// Если игрок выбрал голос в настройках — им. Иначе, если есть встроенные голоса Piper: голос того же пола, что
/// говорящий, — встроенный для этой роли, встроенный любой, голос системы; если такого пола нет нигде — встроенный
/// для роли (ведущий и голос за кадром — один, министры — другой). Без встроенных — голос системы того же пола, по
/// названию голоса; если голоса нужного пола нет, берётся другой русский голос и меняется высота (у встроенных
/// высота не меняется). MODEL.md, «Озвучка».
/// </summary>
public static class VoicePicker
{
    public static bool IsRussian(VoiceInfo voice)
    {
        var lang = voice.Language.Trim().ToLowerInvariant();
        return lang == "ru" || lang == "rus" || lang.StartsWith("ru-", StringComparison.Ordinal) || lang.StartsWith("ru_", StringComparison.Ordinal);
    }

    public static IReadOnlyList<VoiceInfo> Russian(IEnumerable<VoiceInfo> voices) =>
        voices.Where(IsRussian).OrderBy(v => v.Name, StringComparer.Ordinal).ToList();

    static readonly char[] Separators = [' ', '-', '_', '(', ')', '+', '.', ',', ';', ':', '/'];

    /// <summary>Пол голоса по его названию: true — женский, false — мужской, null — не узнать.</summary>
    public static bool? Female(VoiceFile file, VoiceInfo voice)
    {
        if (voice.Builtin is { } builtin)
            return builtin.Female;
        var words = voice.Name.ToLowerInvariant().Split(Separators, StringSplitOptions.RemoveEmptyEntries);
        if (words.Any(w => file.FemaleNames.Contains(w, StringComparer.Ordinal)))
            return true;
        if (words.Any(w => file.MaleNames.Contains(w, StringComparer.Ordinal)))
            return false;
        return null;
    }

    /// <summary>
    /// Голос для фразы: female — пол говорящего (null — неважно), chosen — id голоса, выбранного в настройках
    /// (null или пусто — «автоматически»), role — кто говорит (<see cref="VoiceSpeakers"/>). Нет русского голоса — null.
    /// </summary>
    public static VoiceChoice? Pick(IEnumerable<VoiceInfo> voices, string? chosen, bool? female, VoiceFile file, VoiceBalance balance,
        string role = VoiceSpeakers.Narrator)
    {
        var russian = Russian(voices);
        if (russian.Count == 0)
            return null;
        var voice = string.IsNullOrEmpty(chosen) ? null : russian.FirstOrDefault(v => v.Id == chosen);
        var builtin = russian.Where(v => v.Builtin != null).ToList();
        if (voice == null && builtin.Count > 0)
        {
            var forRole = builtin.Where(v => v.Builtin!.Roles.Contains(role, StringComparer.Ordinal)).ToList();
            if (female is { } sex)
                voice = forRole.FirstOrDefault(v => v.Builtin!.Female == sex) ?? builtin.FirstOrDefault(v => v.Builtin!.Female == sex)
                    ?? russian.FirstOrDefault(v => v.Builtin == null && Female(file, v) == sex);
            voice ??= forRole.FirstOrDefault() ?? builtin[0];
        }
        if (voice == null && female is { } want)
            voice = russian.FirstOrDefault(v => Female(file, v) == want);
        voice ??= russian.FirstOrDefault(v => Female(file, v) == null) ?? russian[0];
        var pitch = 1.0;
        if (voice.Builtin == null && female is { } speaker && Female(file, voice) is { } sounds && sounds != speaker)
            pitch = speaker ? balance.FemalePitch : balance.MalePitch;
        return new VoiceChoice(voice, pitch);
    }
}
