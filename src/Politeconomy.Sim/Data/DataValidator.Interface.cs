namespace Politeconomy.Sim.Data;

public static partial class DataValidator
{
    /// <summary>Экраны, которые умеет открывать игра из меню разделов.</summary>
    static readonly string[] MenuScreens =
        ["government", "ministries", "politics", "characters", "budget", "laws", "society", "science", "diplomacy", "war", "intelligence"];

    /// <summary>Главный экран (interface.json): каждый экран ровно в одном разделе, слова о показателях покрывают все значения.</summary>
    static void ValidateInterface(GameData data, IReadOnlySet<string> indicators, Action<string, string> add)
    {
        const string file = "interface.json";
        var screens = data.Interface.Sections.SelectMany(s => s.Screens).ToList();
        foreach (var id in MenuScreens)
            if (screens.Count(s => s.Id == id) != 1)
                add(file, $"экран {id} должен быть ровно в одном разделе");
        foreach (var screen in screens)
        {
            if (!MenuScreens.Contains(screen.Id))
                add(file, $"неизвестный экран {screen.Id}");
            if (string.IsNullOrWhiteSpace(screen.Name) || string.IsNullOrWhiteSpace(screen.Hint) || screen.Key.Length != 1)
                add(file, $"экран {screen.Id}: нужны название, пояснение и клавиша");
        }
        foreach (var section in data.Interface.Sections.Where(s => string.IsNullOrWhiteSpace(s.Name) || s.Screens.Count == 0))
            add(file, $"раздел {section.Id}: нет названия или экранов");

        if (data.Interface.Status.Count(s => s.Short != null) != 3)
            add(file, "главных показателей (short) должно быть три");
        foreach (var status in data.Interface.Status)
        {
            if (!indicators.Contains(status.Indicator))
                add(file, $"показатель «{status.Indicator}» не описан в indicators.json");
            if (status.Levels.Count == 0 || status.Levels[^1].Below != null || status.Levels.SkipLast(1).Any(l => l.Below == null))
                add(file, $"{status.Indicator}: граница below нужна у всех уровней, кроме последнего");
            for (var i = 1; i < status.Levels.Count - 1; i++)
                if (status.Levels[i].Below <= status.Levels[i - 1].Below)
                    add(file, $"{status.Indicator}: границы уровней должны расти");
            foreach (var level in status.Levels.Where(l => !NewsTones.Contains(l.Tone) || string.IsNullOrWhiteSpace(l.Text)))
                add(file, $"{status.Indicator}: уровень «{level.Text}» — нужны слова и тон good, bad или neutral");
        }
    }
}
