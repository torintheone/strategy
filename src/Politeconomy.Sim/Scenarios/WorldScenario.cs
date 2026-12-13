namespace Politeconomy.Sim.Scenarios;

/// <summary>Виды целей сценария (поле goal в data/scenarios.json).</summary>
public static class ScenarioGoals
{
    /// <summary>Реальный ВВП на душу вырос в Target раз.</summary>
    public const string Growth = "growth";
    /// <summary>Выиграно Target выборов подряд, власть не потеряна.</summary>
    public const string Elections = "elections";
    /// <summary>Дожить до срока у власти без дефолта; госдолг к сроку — не выше Target × долг на старте.</summary>
    public const string Survive = "survive";

    public static readonly IReadOnlyList<string> All = [Growth, Elections, Survive];
}

/// <summary>Чем кончился сценарий.</summary>
public static class ScenarioStatus
{
    public const string Active = "active";
    public const string Won = "won";
    public const string Lost = "lost";
}

/// <summary>
/// Цель сценария, который играет игрок: какой сценарий, за какую страну, с какой даты и до какой; мерка на старте
/// (StartValue: реальный ВВП на душу или госдолг, % ВВП) и сейчас (Value: во сколько раз вырос ВВП на душу,
/// сколько выборов выиграно или госдолг, % ВВП), доля пути (Progress, 0–1), итог (Status, Reason, Ended) и главные
/// показатели страны на старте и в конце — для экрана итогов. Сохраняется вместе с партией.
/// </summary>
public sealed class ScenarioGoal
{
    public string Scenario { get; set; } = "";
    public string Country { get; set; } = "";
    public DateOnly Since { get; set; }
    public DateOnly Deadline { get; set; }
    public double StartValue { get; set; }
    public int StartDefaults { get; set; }
    public double Value { get; set; }
    public double Progress { get; set; }
    public string Status { get; set; } = ScenarioStatus.Active;
    public string? Reason { get; set; }
    public DateOnly? Ended { get; set; }
    public SortedDictionary<string, double> Start { get; set; } = new(StringComparer.Ordinal);
    public SortedDictionary<string, double> End { get; set; } = new(StringComparer.Ordinal);
    public int Version { get; set; }

    public bool Active => Status == ScenarioStatus.Active;
}
