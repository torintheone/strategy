namespace Politeconomy.Sim.Data;

public static partial class DataValidator
{
    static readonly string[] AgendaPrices = ["oil_price", "ores_price", "food_price"];
    static readonly string[] AgendaTones = ["good", "bad", "neutral"];

    /// <summary>Повестка и подсказки министров (agenda.json) и их коэффициенты (balance.json → agenda).</summary>
    static void ValidateAgenda(GameData data, Action<string, string> add)
    {
        const string file = "agenda.json";
        var indicators = data.Indicators.Indicators.Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
        var posts = data.Government.Posts.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        var groups = data.InterestGroups.Groups.Select(g => g.Id).ToHashSet(StringComparer.Ordinal);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        if (data.Agenda.Tasks.Count < 10)
            add(file, "задач меньше десяти: повестка будет повторяться");
        foreach (var t in data.Agenda.Tasks)
        {
            var where = $"задача {t.Id}";
            if (!ids.Add(t.Id))
                add(file, $"{where}: id повторяется");
            if (!t.FromParty && !posts.Contains(t.From))
                add(file, $"{where}: нет поста {t.From} (нужен пост из government.json или party)");
            if (!indicators.Contains(t.Stat))
                add(file, $"{where}: нет показателя {t.Stat} в indicators.json");
            if (t.Direction is not ("up" or "down"))
                add(file, $"{where}: direction — up или down");
            if (t.Step <= 0 || t.Relative < 0 || t.Round < 0)
                add(file, $"{where}: step должен быть больше нуля, relative и round — не меньше");
            if (t.Months is < 3 or > 60)
                add(file, $"{where}: срок — от 3 до 60 месяцев");
            if (t.OfferMin is { } min && t.OfferMax is { } max && min > max)
                add(file, $"{where}: offer_min больше offer_max");
            if (string.IsNullOrWhiteSpace(t.Title) || !t.Text.Contains("{target}") || !t.Text.Contains("{deadline}"))
                add(file, $"{where}: нужны название и просьба с {{target}} и {{deadline}}");
            if (t.Weight <= 0)
                add(file, $"{where}: вес должен быть больше нуля");
            if (t.Reward.Popularity is < 0 or > 10)
                add(file, $"{where}: награда популярностью — от 0 до 10");
            foreach (var (g, v) in t.Reward.Groups ?? new Dictionary<string, double>())
                if (!groups.Contains(g) || v is < 0 or > 10)
                    add(file, $"{where}: группа {g} — нужна группа из interest_groups.json и сдвиг от 0 до 10");
        }
        var hints = new HashSet<string>(StringComparer.Ordinal);
        foreach (var h in data.Agenda.Hints)
        {
            var where = $"подсказка {h.Id}";
            if (!hints.Add(h.Id))
                add(file, $"{where}: id повторяется");
            if (!posts.Contains(h.Post))
                add(file, $"{where}: нет поста {h.Post}");
            if ((h.Stat != null ? 1 : 0) + (h.Price != null ? 1 : 0) + (h.Election != null ? 1 : 0) != 1)
                add(file, $"{where}: нужен ровно один из stat, price и election");
            if (h.Election is < 1 or > 24)
                add(file, $"{where}: election — от 1 до 24 месяцев");
            if (h.Stat != null && !indicators.Contains(h.Stat))
                add(file, $"{where}: нет показателя {h.Stat}");
            if (h.Price != null && !AgendaPrices.Contains(h.Price))
                add(file, $"{where}: цена — oil_price, ores_price или food_price");
            if (h.If != null && !indicators.Contains(h.If.Stat))
                add(file, $"{where}: в условии нет показателя {h.If.Stat}");
            if (h.Direction is not ("up" or "down") || h.Step <= 0)
                add(file, $"{where}: direction — up или down, step больше нуля");
            if (!AgendaTones.Contains(h.Tone) || string.IsNullOrWhiteSpace(h.Text))
                add(file, $"{where}: нужны текст и тон good, bad или neutral");
        }
        var b = data.AgendaBalance;
        if (b.MinTasks < 1 || b.MaxTasks < b.MinTasks || b.MaxTasks > 5)
            add("balance.json", "agenda: задач от 1 до 5, min_tasks не больше max_tasks");
        if (b.TaskDay is < 1 or > 28 || b.HintDays.Any(d => d is < 1 or > 28))
            add("balance.json", "agenda: дни задач и подсказок — от 1 до 28");
    }
}
