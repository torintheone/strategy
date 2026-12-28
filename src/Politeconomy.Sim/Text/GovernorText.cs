using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Regions;

namespace Politeconomy.Sim.Text;

/// <summary>Губернатор словами: для списка, меню карты и страницы региона.</summary>
public static class GovernorText
{
    public static string Loyalty(GovernorSnapshot g) => g.Rebel ? "против вас" : g.Person.Loyalty switch
    {
        < 35 => "ненадёжен",
        < 50 => "сам за себя",
        < 65 => "с вами",
        < 80 => "верен",
        _ => "предан",
    };

    /// <summary>Просьба одним-двумя словами: «просит о поездке».</summary>
    static string Asks(GameData data, GovernorWish wish) => GovernorModel.Wish(data, wish) switch
    {
        { Kind: "visit" } => "просит приехать",
        { Kind: "factory" } => "просит построить завод",
        var w => $"просит: {data.RegionEconomy.Programs.First(p => p.Id == w.Program).Name.ToLowerInvariant()}",
    };

    /// <summary>Строка меню: «Верен. Просит приехать».</summary>
    public static string Short(GameData data, GovernorSnapshot g)
    {
        var loyalty = Loyalty(g);
        return $"{char.ToUpperInvariant(loyalty[0])}{loyalty[1..]}" + (g.Wish is { } wish ? $", {Asks(data, wish)}" : "");
    }

    /// <summary>Как губернатор распоряжается помощью.</summary>
    public static string Quality(double quality) => Math.Abs(quality - 1) < 0.03 ? "Помощь региону доходит как обычно"
        : quality > 1 ? $"Помощь региону работает на {Fmt.Number((quality - 1) * 100, 0)}% лучше обычного"
        : $"До людей доходит только {Fmt.Number(quality * 100, 0)}% помощи";

    /// <summary>Что изменит разговор: «верность +10, популярность +5».</summary>
    public static string Gains(GovernorTalkRecord t)
    {
        var parts = new List<string> { $"верность {Fmt.Signed(t.Loyalty, 0)}" };
        if (t.Popularity != 0)
            parts.Add($"популярность {Fmt.Signed(t.Popularity, 0)}");
        if (t.Corruption != 0)
            parts.Add($"честность {Fmt.Signed(-t.Corruption, 0)}");
        if (t.Chance != 0)
            parts.Add($"шанс победить {Fmt.Signed(t.Chance * 100, 0)}{Fmt.Nbsp}п.{Fmt.Nbsp}п.");
        return string.Join(", ", parts) + (t.Corrupt is { } limit ? $". Если честность выше {Fmt.Number(100 - limit, 0)}: верность {Fmt.Signed(t.Offence, 0)}" : "");
    }
}
