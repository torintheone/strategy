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

    /// <summary>Заранее записанная фраза по id; null — такой фразы нет в voice.json.</summary>
    public static VoiceLineRecord? Line(VoiceFile file, string id) => file.Lines.FirstOrDefault(l => l.Id == id);

    /// <summary>Подсказка, как установить русский голос, для системы (windows, linux, macos); иначе — первая.</summary>
    public static string Hint(VoiceFile file, string system) =>
        (file.Hints.FirstOrDefault(h => h.System == system) ?? file.Hints.FirstOrDefault())?.Text ?? "";
}
