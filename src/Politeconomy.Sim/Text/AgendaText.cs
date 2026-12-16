using Politeconomy.Sim.Agenda;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Text;

/// <summary>Тексты повестки: кто просит, просьба, награда, ход задачи.</summary>
public static class AgendaText
{
    /// <summary>Название показателя со строчной буквы («инфляция»; «ВВП на душу» — как есть).</summary>
    public static string StatName(GameData data, string stat)
    {
        var name = data.Indicator(stat).Name;
        return name.Length > 1 && char.IsUpper(name[1]) ? name : char.ToLowerInvariant(name[0]) + name[1..];
    }

    /// <summary>Кто просит: «Министр финансов Анна Петрова», «Партия «Союз труда»»; сменился министр — только пост.</summary>
    public static string Who(World world, string countryId, AgendaTask task)
    {
        if (task.Party != null)
        {
            var name = world.Politics?.Countries.GetValueOrDefault(countryId)?.Party(task.Party)?.Name;
            return name == null ? "Партия власти" : name.StartsWith("Партия ", StringComparison.Ordinal) ? name : "Партия " + Fmt.Quote(name);
        }
        var post = world.Data.Government.Posts.FirstOrDefault(p => p.Id == task.Post)?.Name ?? task.Post;
        return world.Government?.Countries.GetValueOrDefault(countryId)?.Minister(task.Post) is { } m && m.Id == task.PosterId
            ? $"{post} {m.Name}"
            : post;
    }

    /// <summary>Женский род у того, кто просит (партия или министр-женщина): «разочарована».</summary>
    public static bool Feminine(World world, string countryId, AgendaTask task) =>
        task.Party != null || world.Government?.Countries.GetValueOrDefault(countryId)?.Minister(task.Post) is { Female: true } m && m.Id == task.PosterId;

    /// <summary>Просьба из шаблона: {value} — на старте, {target} — цель, {deadline} — срок.</summary>
    public static string Request(GameData data, AgendaTaskRecord record, AgendaTask task)
    {
        var format = data.Indicator(record.Stat).Format;
        return record.Text
            .Replace("{value}", Fmt.Value(format, task.Start))
            .Replace("{target}", Fmt.Value(format, task.Target))
            .Replace("{deadline}", Fmt.Date(task.Deadline));
    }

    /// <summary>Награда: «Популярность главы +3; одобрение: финансисты +4, мелкий бизнес +2».</summary>
    public static string Reward(GameData data, AgendaRewardRecord reward)
    {
        var parts = new List<string>();
        if (reward.Popularity != 0)
            parts.Add($"популярность главы {Fmt.Signed(reward.Popularity, 0)}");
        if (reward.Groups is { Count: > 0 } groups)
        {
            var names = data.InterestGroups.Groups.Where(g => groups.ContainsKey(g.Id))
                .Select(g => $"{char.ToLowerInvariant(g.Name[0]) + g.Name[1..]} {Fmt.Signed(groups[g.Id], 0)}");
            parts.Add("одобрение: " + string.Join(", ", names));
        }
        var text = parts.Count == 0 ? "без награды" : string.Join("; ", parts);
        return "Награда — " + text;
    }

    /// <summary>Ход задачи: «инфляция 6,1% → цель 4,5%».</summary>
    public static string Progress(GameData data, AgendaTaskRecord record, double value, double target)
    {
        var format = data.Indicator(record.Stat).Format;
        return $"{StatName(data, record.Stat)} {Value(format, value)} → цель {Fmt.Value(format, target)}";
    }

    /// <summary>
    /// Значение показателя задачи: индексы (0–100, целые) — с одним знаком, иначе 57,6 выглядело бы как «58» при цели 58.
    /// </summary>
    public static string Value(string format, double v) => format == "number0" ? Fmt.Number(v, 1) : Fmt.Value(format, v);
}
