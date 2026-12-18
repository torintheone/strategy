using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.News;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Voice;

/// <summary>
/// Что читает голос: страница телевыпуска, доклад министра, событие, заранее записанная фраза. Текст — тот же, что
/// на экране, пропущенный через <see cref="Speech.Say"/> (проценты, минусы и доллары словами). MODEL.md, «Озвучка».
/// </summary>
public static class Narration
{
    /// <summary>Страница выпуска: 0 — приветствие, затем по сюжету (вступление ведущего и сюжет), последняя — прощание.</summary>
    public static IReadOnlyList<string> BroadcastPage(Broadcast show, int page)
    {
        if (page <= 0)
            return [show.Opening];
        if (page <= show.Stories.Count)
        {
            var story = show.Stories[page - 1];
            return story.Lead.Length > 0 ? [story.Lead, story.Speech] : [story.Speech];
        }
        return [show.Closing];
    }

    /// <summary>
    /// Доклад министра: кто докладывает, затем первые <see cref="VoiceBalance.ReportLines"/> строк доклада, совет министра
    /// читается всегда.
    /// </summary>
    public static IReadOnlyList<string> Report(PostRecord post, CharacterSnapshot? minister, IReadOnlyList<string> lines, VoiceBalance balance)
    {
        var result = new List<string>
        {
            Speech.Say(minister != null ? $"{post.Ministry}. Докладывает {post.Name.ToLowerInvariant()} {minister.Name}" : $"{post.Ministry}. Пост министра свободен"),
        };
        const string advice = "Совет министра: ";
        var body = lines.Where(l => !l.StartsWith(advice, StringComparison.Ordinal)).Take(Math.Max(0, balance.ReportLines));
        result.AddRange(body.Select(Speech.Say));
        result.AddRange(lines.Where(l => l.StartsWith(advice, StringComparison.Ordinal)).Select(Speech.Say));
        return result;
    }

    /// <summary>Событие: заголовок, кто докладывает, что случилось и какие есть решения.</summary>
    public static IReadOnlyList<string> Event(PendingEventSnapshot e)
    {
        var result = new List<string> { Speech.Say(e.Title) };
        if (e.Reporter is { } reporter)
            result.Add(Speech.Say($"Докладывает {e.ReporterPost.ToLowerInvariant()} {reporter.Name}"));
        result.Add(Speech.Say(e.Text));
        if (e.Options.Count > 0)
            result.Add(Speech.Say("Можно: " + string.Join("; ", e.Options.Where(o => o.Enabled).Select(o => o.Name.TrimEnd('.')))));
        return result;
    }

    /// <summary>
    /// Строка, разбитая на куски не длиннее maxLength по концам предложений (а слишком длинное предложение — по
    /// точкам с запятой, запятым и пробелам): встроенный голос готовит первый кусок за доли секунды и начинает
    /// говорить, пока готовятся следующие.
    /// </summary>
    public static IReadOnlyList<string> Chunks(string line, int maxLength)
    {
        var result = new List<string>();
        var rest = line.Trim();
        while (rest.Length > maxLength)
        {
            var cut = LastBreak(rest, maxLength, ".!?…") ?? LastBreak(rest, maxLength, ";:") ?? LastBreak(rest, maxLength, ",")
                      ?? LastBreak(rest, maxLength, " ") ?? maxLength;
            result.Add(rest[..cut].Trim());
            rest = rest[cut..].Trim();
        }
        if (rest.Length > 0)
            result.Add(rest);
        return result;
    }

    /// <summary>Позиция сразу за последним знаком из marks в первых limit символах, если за ним пробел; иначе null.</summary>
    static int? LastBreak(string text, int limit, string marks)
    {
        for (var i = Math.Min(limit, text.Length - 1) - 1; i > 0; i--)
            if (marks.Contains(text[i]) && (char.IsWhiteSpace(text[i + 1]) || marks == " "))
                return i + 1;
        return null;
    }

    /// <summary>Заранее записанная фраза по id; null — такой фразы нет в voice.json.</summary>
    public static VoiceLineRecord? Line(VoiceFile file, string id) => file.Lines.FirstOrDefault(l => l.Id == id);

    /// <summary>Подсказка, как установить русский голос, для системы (windows, linux, macos); иначе — первая.</summary>
    public static string Hint(VoiceFile file, string system) =>
        (file.Hints.FirstOrDefault(h => h.System == system) ?? file.Hints.FirstOrDefault())?.Text ?? "";
}
