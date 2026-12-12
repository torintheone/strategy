using Politeconomy.Sim.Tutorial;

namespace Politeconomy.Sim.Data;

public static partial class DataValidator
{
    /// <summary>Обучение и титры (menu.json).</summary>
    static void ValidateMenu(GameData data, Action<string, string> add)
    {
        const string file = "menu.json";
        var ids = new HashSet<string>(StringComparer.Ordinal);
        if (data.Menu.Tutorial.Count == 0)
            add(file, "нет шагов обучения");
        foreach (var step in data.Menu.Tutorial)
        {
            if (!ids.Add(step.Id))
                add(file, $"шаг обучения {step.Id} повторяется");
            if (string.IsNullOrWhiteSpace(step.Title) || string.IsNullOrWhiteSpace(step.Text))
                add(file, $"шаг обучения {step.Id}: нет заголовка или текста");
            if (!TutorialTriggers.IsKnown(step.Until))
                add(file, $"шаг обучения {step.Id}: неизвестное условие «{step.Until}»");
        }
        if (data.Menu.Tutorial.Count > 0 && data.Menu.Tutorial[^1].Until != TutorialTriggers.Next)
            add(file, "последний шаг обучения должен ждать кнопки (until: next)");
        if (data.Menu.Credits.Count == 0)
            add(file, "нет титров");
        foreach (var section in data.Menu.Credits)
        {
            if (string.IsNullOrWhiteSpace(section.Title))
                add(file, "раздел титров без заголовка");
            if (section.Lines.Count == 0 || section.Lines.Any(l => string.IsNullOrWhiteSpace(l.Name)))
                add(file, $"титры «{section.Title}»: пустой раздел или строка без названия");
        }
    }
}
