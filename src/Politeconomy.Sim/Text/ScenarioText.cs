using Politeconomy.Sim.Data;
using Politeconomy.Sim.Scenarios;

namespace Politeconomy.Sim.Text;

/// <summary>Тексты сценариев с целями: цель одной строкой, ход к цели, сколько осталось.</summary>
public static class ScenarioText
{
    /// <summary>Цель: «реальный ВВП на душу ×2 за 15 лет».</summary>
    public static string Goal(ScenarioRecord r) => r.Goal switch
    {
        ScenarioGoals.Growth => $"реальный ВВП на душу ×{Fmt.Number(r.Target, r.Target % 1 == 0 ? 0 : 1)} за {Fmt.Age(r.Years)}",
        ScenarioGoals.Elections => $"{(r.Target <= 1 ? "выиграть выборы" : $"выиграть выборы {Fmt.Plural((long)r.Target, "раз", "раза", "раз")} подряд")} за {Fmt.Age(r.Years)}",
        _ => $"продержаться {Fmt.Age(r.Years)} без дефолта и не нарастить госдолг",
    };

    /// <summary>Ход к цели: «×1,32 из ×2», «выиграно 0 из 1», «госдолг 142 % ВВП, на старте 146 %».</summary>
    public static string Progress(ScenarioRecord r, double value, double start) => r.Goal switch
    {
        ScenarioGoals.Growth => $"×{Fmt.Number(value, 2)} из ×{Fmt.Number(r.Target, r.Target % 1 == 0 ? 0 : 1)}",
        ScenarioGoals.Elections => $"выборов выиграно: {Fmt.Number(value, 0)} из {Fmt.Number(r.Target, 0)}",
        _ => $"госдолг {Fmt.Value("percent_gdp", value)}, на старте {Fmt.Value("percent_gdp", start)}",
    };

    /// <summary>Сколько осталось до срока: «осталось 12 лет 3 месяца».</summary>
    public static string Remaining(DateOnly today, DateOnly deadline)
    {
        var months = Math.Max(0, (deadline.Year - today.Year) * 12 + deadline.Month - today.Month - (deadline.Day < today.Day ? 1 : 0));
        return months == 0 ? "срок истекает в этом месяце" : "осталось " + Duration(months);
    }

    /// <summary>«3 года 2 месяца», «7 месяцев».</summary>
    public static string Duration(int months)
    {
        var years = months / 12;
        var rest = months % 12;
        var parts = new List<string>();
        if (years > 0)
            parts.Add(Fmt.Plural(years, "год", "года", "лет"));
        if (rest > 0 || years == 0)
            parts.Add(Fmt.Plural(rest, "месяц", "месяца", "месяцев"));
        return string.Join(" ", parts);
    }
}
