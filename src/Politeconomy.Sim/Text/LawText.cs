using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Government;

namespace Politeconomy.Sim.Text;

/// <summary>Тексты для экрана законов: что изменит вариант закона и как к нему отнесутся классы.</summary>
public static class LawText
{
    /// <summary>Строки «что изменится» при переходе от варианта from к варианту to.</summary>
    public static IReadOnlyList<string> EffectLines(GameData data, LawRecord law, string from, string to)
    {
        var a = law.Variant(from).Effects;
        var b = law.Variant(to).Effects;
        var lines = new List<string>();
        foreach (var key in a.Keys.Union(b.Keys).OrderBy(k => k, StringComparer.Ordinal))
        {
            var delta = b.GetValueOrDefault(key) - a.GetValueOrDefault(key);
            if (Math.Abs(delta) < 1e-9 || !data.Laws.Effects.TryGetValue(key, out var effect))
                continue;
            if (key == "monetary_control")
            {
                lines.Add(delta > 0 ? "Ключевую ставку будет ставить правительство" : "Ключевую ставку будет ставить центробанк");
                continue;
            }
            lines.Add($"{effect.Name}: {Value(effect.Unit, delta)}");
        }
        return lines;
    }

    /// <summary>Величина поправки с единицей: «+0,3 п. п.», «−5%», «+0,2% ВВП».</summary>
    public static string Value(string unit, double v) => unit switch
    {
        "п. п." => Fmt.Signed(v, 1) + Fmt.Nbsp + "п." + Fmt.Nbsp + "п.",
        "п. п. в год" => Fmt.Signed(v, 2) + Fmt.Nbsp + "п." + Fmt.Nbsp + "п. в год",
        "доля" => Fmt.Signed(v * 100, 0) + "%",
        "% ВВП" => Fmt.Signed(v, 1) + "%" + Fmt.Nbsp + "ВВП",
        "лет" => Fmt.Signed(v, 1) + Fmt.Nbsp + "года",
        "пункты" => Fmt.Signed(v, v == Math.Round(v) ? 0 : 1),
        _ => Fmt.Signed(v, 2),
    };

    /// <summary>Сдвиг отношения каждого класса (порядок classes.json): новый вариант минус нынешний.</summary>
    public static double[] AttitudeShifts(GameData data, LawRecord law, string from, string to)
    {
        var classes = data.Classes.Classes;
        var a = law.Variant(from).Attitudes;
        var b = law.Variant(to).Attitudes;
        return classes.Select(c => b.GetValueOrDefault(c.Id) - a.GetValueOrDefault(c.Id)).ToArray();
    }

    public static string Stage(string stage) => stage switch
    {
        "drafting" => "готовится",
        "passed" => "принят",
        "rejected" => "отклонён",
        "withdrawn" => "отозван",
        _ => stage,
    };

    /// <summary>Подпись закона в списке: что действует, а если идёт работа — что готовится или вводится.</summary>
    public static string RowNote(LawRecord law, LawsSnapshot laws)
    {
        var current = law.Variant(laws.Current[law.Id]).Name.ToLowerInvariant();
        if (laws.BillFor(law.Id) is { } bill)
            return "готовится: " + law.Variant(bill.Variant).Name.ToLowerInvariant();
        return laws.Transitions.TryGetValue(law.Id, out var progress) ? $"{current}, введён на {Math.Round(progress * 100)}%" : current;
    }

    /// <summary>Идёт ли по закону работа: проект готовится или принятый закон ещё вводится.</summary>
    public static bool InWork(LawRecord law, LawsSnapshot laws) => laws.BillFor(law.Id) != null || laws.Transitions.ContainsKey(law.Id);

    /// <summary>Прогноз одной строкой: пройдёт ли закон и сколько его готовить; без парламента — указ.</summary>
    public static string Verdict(VoteResult? vote, int months)
    {
        var prepare = $"Подготовка займёт {Fmt.Plural(months, "месяц", "месяца", "месяцев")}.";
        return vote switch
        {
            null => prepare,
            { Decree: true } => "Парламента нет: закон введут указом. " + prepare,
            _ => $"Скорее всего {(vote.Passed ? "пройдёт" : "не пройдёт")}: за {vote.Yes}, нужно {vote.Required}. {prepare}",
        };
    }

    /// <summary>Законопроект одной строкой для списка решений: «принят 3 марта 2026, за 282, против 231».</summary>
    public static string BillNote(LawRecord law, BillSnapshot bill)
    {
        var text = $"{law.Variant(bill.Variant).Name.ToLowerInvariant()}: {Stage(bill.Stage)}";
        if (bill.Stage == "drafting")
            return text + $" к {Fmt.Date(bill.Ready)}";
        if (bill.Vote is { Decree: true })
            text += " указом";
        if (bill.Decided is { } date)
            text += " " + Fmt.Date(date);
        return bill.Vote is { Decree: false } v ? text + $", за {v.Yes}, против {v.No}" : text;
    }
}
