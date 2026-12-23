namespace Politeconomy.Sim.Data;

// Тайные операции разведки. Поля описаны в data/README.md, смысл — в MODEL.md, «Тайные операции».

/// <summary>data/operations.json: тайные операции против других стран.</summary>
public sealed record OperationsFile(IReadOnlyList<OperationRecord> Operations)
{
    public OperationRecord? Operation(string id) => Operations.FirstOrDefault(o => o.Id == id);
}

/// <summary>
/// Тайная операция. Network — какая нужна сеть; Months — сколько идёт; Cost — цена, % своего ВВП; Success — вероятность
/// удачи при наименьшей сети; Risk — во сколько раз раскрытие вероятнее, чем у сбора сведений. Choice — подпись выбора
/// (технология, партия, министр…), если он есть. Danger — чем грозит раскрытие, Scandal — в чём обвинят (для новости).
/// Если раскроют: отношения с целью − Relations, со всеми остальными, кроме союзников, − WorldRelations; Sanctions —
/// санкции цели (partial, full); BreakTreaties — договоры разорваны; Pretext — у цели повод к войне; Popularity — сдвиг
/// популярности своего главы. Event — событие, которое получает игрок, если раскрыли операцию против него.
/// ИИ берётся за операцию против стран с отношениями ниже AiRelations; AiWeight — как часто; AiDemocracy — берутся ли демократии.
/// </summary>
public sealed record OperationRecord(
    string Id,
    string Name,
    string Text,
    string Danger,
    string Scandal,
    double Network,
    int Months,
    double Cost,
    double Success,
    double Risk,
    double Relations,
    string Event,
    double AiRelations,
    double AiWeight,
    string? Choice = null,
    double WorldRelations = 0,
    string? Sanctions = null,
    bool BreakTreaties = false,
    bool Pretext = false,
    double Popularity = 0,
    bool AiDemocracy = true);
