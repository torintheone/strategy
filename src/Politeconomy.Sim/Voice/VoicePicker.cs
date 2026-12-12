using Politeconomy.Sim.Data;

namespace Politeconomy.Sim.Voice;

/// <summary>Голос синтезатора, установленный в системе: id, название и язык («ru-RU», «ru_RU», «rus»).</summary>
public sealed record VoiceInfo(string Id, string Name, string Language);

/// <summary>Чем читать фразу: голос и высота (1 — без изменений).</summary>
public sealed record VoiceChoice(VoiceInfo Voice, double Pitch);

/// <summary>
/// Выбор голоса системы. Читаем только русскими голосами: другой голос прочтёт русский текст неверно или промолчит.
/// Если игрок выбрал голос в настройках — им; иначе — голосом того же пола, что говорящий (ведущая — женским,
/// министр — по полу министра), по названию голоса. Если голоса нужного пола нет, берётся другой русский голос
/// и меняется высота. MODEL.md, «Озвучка».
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
        var words = voice.Name.ToLowerInvariant().Split(Separators, StringSplitOptions.RemoveEmptyEntries);
        if (words.Any(w => file.FemaleNames.Contains(w, StringComparer.Ordinal)))
            return true;
        if (words.Any(w => file.MaleNames.Contains(w, StringComparer.Ordinal)))
            return false;
        return null;
    }

    /// <summary>
    /// Голос для фразы: female — пол говорящего (null — неважно), chosen — id голоса, выбранного в настройках
    /// (null или пусто — «автоматически»). Нет русского голоса — null.
    /// </summary>
    public static VoiceChoice? Pick(IEnumerable<VoiceInfo> voices, string? chosen, bool? female, VoiceFile file, VoiceBalance balance)
    {
        var russian = Russian(voices);
        if (russian.Count == 0)
            return null;
        var voice = string.IsNullOrEmpty(chosen) ? null : russian.FirstOrDefault(v => v.Id == chosen);
        if (voice == null && female is { } want)
            voice = russian.FirstOrDefault(v => Female(file, v) == want);
        voice ??= russian.FirstOrDefault(v => Female(file, v) == null) ?? russian[0];
        var pitch = 1.0;
        if (female is { } speaker && Female(file, voice) is { } sounds && sounds != speaker)
            pitch = speaker ? balance.FemalePitch : balance.MalePitch;
        return new VoiceChoice(voice, pitch);
    }
}
