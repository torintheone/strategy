namespace Politeconomy.Sim.Tutorial;

/// <summary>Условия перехода между шагами обучения (поле until в data/menu.json).</summary>
public static class TutorialTriggers
{
    /// <summary>Игрок нажал «Дальше».</summary>
    public const string Next = "next";
    /// <summary>Открыто досье какой-нибудь страны (или игрок уже играет за страну).</summary>
    public const string CountrySelected = "country_selected";
    /// <summary>Игрок выбрал страну («Играть за эту страну»).</summary>
    public const string Playing = "playing";
    /// <summary>Время идёт — игра не на паузе.</summary>
    public const string Running = "running";
    /// <summary>Игрок переключил режим карты.</summary>
    public const string MapMode = "map_mode";
    /// <summary>Открыт список новостей.</summary>
    public const string News = "news";
    /// <summary>Приставка условия «открыт экран»: screen:budget, screen:laws…</summary>
    public const string ScreenPrefix = "screen:";

    /// <summary>Экраны, которые открываются кнопками слева и клавишами.</summary>
    public static readonly IReadOnlyList<string> Screens = ["government", "ministries", "politics", "society", "laws", "budget", "science", "diplomacy"];

    static readonly HashSet<string> Simple = [Next, CountrySelected, Playing, Running, MapMode, News];

    public static bool IsKnown(string until) =>
        Simple.Contains(until) || (until.StartsWith(ScreenPrefix, StringComparison.Ordinal) && Screens.Contains(until[ScreenPrefix.Length..]));
}
