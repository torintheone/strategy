namespace Politeconomy.Sim.Data;

// Экран «Статистика». Поля описаны в data/README.md, смысл — в MODEL.md, «Статистика и персонажи».

/// <summary>
/// data/statistics.json: группы показателей в списке экрана, какое значение лучше (HigherBetter, LowerBetter; остальные —
/// без оценки), показатели раздела «Место в мире» и сколько стран можно сравнить на одном графике.
/// </summary>
public sealed record StatisticsFile(
    IReadOnlyList<StatGroupRecord> Groups,
    IReadOnlyList<string> HigherBetter,
    IReadOnlyList<string> LowerBetter,
    IReadOnlyList<string> Rankings,
    int CompareMax);

/// <summary>Группа показателей: id, название и показатели (id из indicators.json) по порядку.</summary>
public sealed record StatGroupRecord(string Id, string Name, IReadOnlyList<string> Stats);
