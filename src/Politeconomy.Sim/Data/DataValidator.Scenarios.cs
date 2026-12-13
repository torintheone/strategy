using Politeconomy.Sim.Scenarios;

namespace Politeconomy.Sim.Data;

public static partial class DataValidator
{
    /// <summary>Сценарии с целями (scenarios.json).</summary>
    static void ValidateScenarios(GameData data, Action<string, string> add)
    {
        const string file = "scenarios.json";
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var countries = data.Countries.Countries.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        if (data.Scenarios.Scenarios.Count == 0)
            add(file, "нет сценариев");
        foreach (var s in data.Scenarios.Scenarios)
        {
            var where = $"сценарий {s.Id}";
            if (!ids.Add(s.Id))
                add(file, $"{where}: id повторяется");
            if (string.IsNullOrWhiteSpace(s.Name) || string.IsNullOrWhiteSpace(s.Description))
                add(file, $"{where}: нужны название и описание");
            if (!ScenarioGoals.All.Contains(s.Goal))
                add(file, $"{where}: неизвестная цель «{s.Goal}» (growth, elections, survive)");
            if (s.Years is < 1 or > 50)
                add(file, $"{where}: срок — от 1 до 50 лет");
            var targetOk = s.Goal switch
            {
                ScenarioGoals.Growth => s.Target is > 1 and <= 10,
                ScenarioGoals.Elections => s.Target is >= 1 and <= 10 && s.Target % 1 == 0,
                _ => s.Target is > 0 and <= 2,
            };
            if (!targetOk)
                add(file, $"{where}: target {s.Target} не подходит к цели {s.Goal}");
            if (s.Countries.Count == 0)
                add(file, $"{where}: нет стран на выбор");
            foreach (var c in s.Countries)
                if (!countries.Contains(c))
                    add(file, $"{where}: нет страны {c}");
            if (s.Countries.Distinct(StringComparer.Ordinal).Count() != s.Countries.Count)
                add(file, $"{where}: страна повторяется");
            foreach (var c in s.Hints?.Keys ?? [])
                if (!s.Countries.Contains(c))
                    add(file, $"{where}: подсказка к стране {c}, которой нет в списке");
            if (s.StartEvent != null && data.Events.Event(s.StartEvent) is not { Scenario: true })
                add(file, $"{where}: стартовое событие {s.StartEvent} — нужно событие с scenario: true в events.json");
        }
    }
}
