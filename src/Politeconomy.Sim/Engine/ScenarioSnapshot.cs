using Politeconomy.Sim.Model;
using Politeconomy.Sim.Scenarios;

namespace Politeconomy.Sim.Engine;

/// <summary>
/// Цель сценария для интерфейса: сценарий, страна, срок, мерка на старте и сейчас, доля пути, итог и главные
/// показатели страны на старте и в конце. Version меняется, когда меняется цель.
/// </summary>
public sealed record ScenarioSnapshot(
    string Scenario,
    string Country,
    DateOnly Since,
    DateOnly Deadline,
    double StartValue,
    double Value,
    double Progress,
    string Status,
    string? Reason,
    DateOnly? Ended,
    IReadOnlyDictionary<string, double> Start,
    IReadOnlyDictionary<string, double> End,
    int Version)
{
    public bool Active => Status == ScenarioStatus.Active;

    public static ScenarioSnapshot? Capture(World world) => world.Goal is not { } g ? null : new(
        g.Scenario, g.Country, g.Since, g.Deadline, g.StartValue, g.Value, g.Progress, g.Status, g.Reason, g.Ended,
        new Dictionary<string, double>(g.Start, StringComparer.Ordinal), new Dictionary<string, double>(g.End, StringComparer.Ordinal), g.Version);
}
