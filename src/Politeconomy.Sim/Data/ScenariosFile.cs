namespace Politeconomy.Sim.Data;

// Сценарии с целями. Поля описаны в data/README.md, смысл — в MODEL.md, «Сценарии с целями».

/// <summary>data/scenarios.json: сценарии с целью, которые игрок выбирает в главном меню.</summary>
public sealed record ScenariosFile(IReadOnlyList<ScenarioRecord> Scenarios)
{
    public ScenarioRecord? Scenario(string id) => Scenarios.FirstOrDefault(s => s.Id == id);
}

/// <summary>
/// Сценарий: цель (Goal — <see cref="Scenarios.ScenarioGoals"/>), её порог (Target), срок в годах (Years),
/// страны на выбор (Countries, в порядке показа), короткая подсказка к каждой (Hints) и событие, которое встречает
/// игрока в первый день (StartEvent — событие с scenario: true в events.json).
/// growth — реальный ВВП на душу должен вырасти в Target раз; elections — выиграть Target выборов;
/// survive — дожить до срока у власти без дефолта, а госдолг (% ВВП) к сроку — не больше Target × долг на старте.
/// </summary>
public sealed record ScenarioRecord(
    string Id,
    string Name,
    string Description,
    string Goal,
    double Target,
    int Years,
    IReadOnlyList<string> Countries,
    IReadOnlyDictionary<string, string>? Hints = null,
    string? StartEvent = null);
