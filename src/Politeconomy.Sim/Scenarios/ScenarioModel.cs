using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Scenarios;

/// <summary>
/// Сценарии с целями (MODEL.md, «Сценарии с целями»): старт за выбранную страну, ежедневная проверка цели, итог.
/// Цель проваливается сразу, если игрок теряет власть (выборы, отставка, переворот) или оставляет страну;
/// в долговом сценарии — ещё и при дефолте. Когда цель решена, партия продолжается без цели.
/// </summary>
public static class ScenarioModel
{
    public static IReadOnlyList<ISimSystem> Systems() => [new Systems.ScenarioSystem()];

    /// <summary>
    /// Начать сценарий за страну: игрок возглавляет её, запоминаются мерка цели и показатели на старте, приходит
    /// стартовое событие сценария. false — нет такого сценария или страна не из его списка.
    /// </summary>
    public static bool Start(World world, string scenarioId, string countryId)
    {
        if (world.Data.Scenarios.Scenario(scenarioId) is not { } record || world.ById(countryId) is not { } country
            || (record.Countries.Count > 0 && !record.Countries.Contains(countryId)))
            return false;
        PoliticsActions.PlayAs(world, countryId);
        var goal = new ScenarioGoal
        {
            Scenario = record.Id,
            Country = countryId,
            Since = world.Date,
            Deadline = world.Date.AddYears(record.Years),
            StartValue = Measure(world, record, country),
            StartDefaults = Defaults(country),
            Start = Stats(world, countryId),
        };
        world.Goal = goal;
        Update(world, record, goal, country);
        world.Log(countryId, "scenario", $"Сценарий {Fmt.Quote(record.Name)}: {ScenarioText.Goal(record)} — до {Fmt.Date(goal.Deadline)}.");
        if (record.StartEvent != null && world.Data.Events.Event(record.StartEvent) is { } start)
            Events.EventModel.Fire(world, country, start);
        return true;
    }

    /// <summary>Каждый день: обновить мерку и решить, достигнута ли цель или провалена.</summary>
    public static void Day(World world)
    {
        if (world.Goal is not { Active: true } goal || world.Data.Scenarios.Scenario(goal.Scenario) is not { } record
            || world.ById(goal.Country) is not { } country)
            return;
        Update(world, record, goal, country);
        if (LostPower(world, goal) is { } lost)
            Finish(world, record, goal, ScenarioStatus.Lost, lost);
        else if (record.Goal == ScenarioGoals.Survive && Defaults(country) > goal.StartDefaults)
            Finish(world, record, goal, ScenarioStatus.Lost, "Страна объявила дефолт: не смогла платить по долгу.");
        else if (record.Goal != ScenarioGoals.Survive && goal.Value >= record.Target - 1e-9)
            Finish(world, record, goal, ScenarioStatus.Won, record.Goal == ScenarioGoals.Growth
                ? $"Реальный ВВП на душу вырос в {Fmt.Number(goal.Value, 2)} раза."
                : $"Выиграно выборов: {Fmt.Number(goal.Value, 0)}.");
        else if (world.Date >= goal.Deadline)
        {
            if (record.Goal == ScenarioGoals.Survive && goal.Value <= record.Target * goal.StartValue + 1e-9)
                Finish(world, record, goal, ScenarioStatus.Won,
                    $"Кризис пережит: без дефолта, госдолг — {Fmt.Value("percent_gdp", goal.Value)} (на старте {Fmt.Value("percent_gdp", goal.StartValue)}).");
            else
                Finish(world, record, goal, ScenarioStatus.Lost, record.Goal switch
                {
                    ScenarioGoals.Growth => $"Срок вышел: реальный ВВП на душу вырос только в {Fmt.Number(goal.Value, 2)} раза.",
                    ScenarioGoals.Elections => "Срок вышел, а нужные выборы так и не выиграны.",
                    _ => $"Срок вышел, но госдолг вырос: {Fmt.Value("percent_gdp", goal.Value)} против {Fmt.Value("percent_gdp", goal.StartValue)} на старте.",
                });
        }
    }

    /// <summary>Мерка цели и доля пройденного пути.</summary>
    static void Update(World world, ScenarioRecord record, ScenarioGoal goal, Country country)
    {
        var old = (goal.Value, goal.Progress);
        var elapsed = Math.Clamp((world.Date.DayNumber - goal.Since.DayNumber) / (double)Math.Max(1, goal.Deadline.DayNumber - goal.Since.DayNumber), 0, 1);
        switch (record.Goal)
        {
            case ScenarioGoals.Growth:
                goal.Value = goal.StartValue > 0 ? Measure(world, record, country) / goal.StartValue : 1;
                goal.Progress = record.Target > 1 ? Math.Clamp(Math.Log(Math.Max(goal.Value, 1e-9)) / Math.Log(record.Target), 0, 1) : 1;
                break;
            case ScenarioGoals.Elections:
                goal.Value = ElectionsWon(world, goal);
                goal.Progress = Math.Clamp(goal.Value / Math.Max(1, record.Target), 0, 1);
                break;
            default:
                goal.Value = Measure(world, record, country);
                goal.Progress = elapsed;
                break;
        }
        if (old != (goal.Value, goal.Progress))
            goal.Version++;
    }

    /// <summary>Мерка на старте: реальный ВВП на душу (рост) или госдолг, % ВВП (долг); у выборов — 0.</summary>
    static double Measure(World world, ScenarioRecord record, Country country) => record.Goal switch
    {
        ScenarioGoals.Growth => world.Economy?.Countries.GetValueOrDefault(country.Id) is { Population: > 0 } e ? e.RealGdp / e.Population : 0,
        ScenarioGoals.Survive => country.Stats.GetValueOrDefault("gov_debt_pct_gdp")?.Value ?? 0,
        _ => 0,
    };

    static int Defaults(Country country) => (int)Math.Round(country.Stats.GetValueOrDefault("defaults")?.Value ?? 0);

    /// <summary>Сколько выборов с начала сценария власть игрока выиграла (сохранила власть).</summary>
    static int ElectionsWon(World world, ScenarioGoal goal) =>
        world.Politics?.Countries.GetValueOrDefault(goal.Country)?.Elections.Count(e => e.Date >= goal.Since && !e.PowerChanged) ?? 0;

    /// <summary>Почему игрок больше не у власти — или null, если у власти.</summary>
    static string? LostPower(World world, ScenarioGoal goal)
    {
        var p = world.Politics?.Countries.GetValueOrDefault(goal.Country);
        if (p?.Elections.Any(e => e.Date >= goal.Since && e.PowerChanged) == true
            || world.Defeat is { } defeat && defeat.Country == goal.Country && defeat.Reason == "election")
            return "Власть проиграла выборы.";
        if (world.Defeat is { } other && other.Country == goal.Country || p?.Changes.Any(c => c.Date >= goal.Since) == true)
            return "Власть сменилась без выборов.";
        if (world.PlayerCountry != goal.Country)
            return "Вы оставили пост.";
        return null;
    }

    static void Finish(World world, ScenarioRecord record, ScenarioGoal goal, string status, string reason)
    {
        goal.Status = status;
        goal.Reason = reason;
        goal.Ended = world.Date;
        goal.Progress = status == ScenarioStatus.Won ? 1 : goal.Progress;
        goal.End = Stats(world, goal.Country);
        goal.Version++;
        world.Log(goal.Country, "scenario", status == ScenarioStatus.Won
            ? $"Цель сценария {Fmt.Quote(record.Name)} достигнута. {reason}"
            : $"Цель сценария {Fmt.Quote(record.Name)} не достигнута. {reason}");
    }

    /// <summary>Главные показатели страны (те же, что в итогах правления).</summary>
    static SortedDictionary<string, double> Stats(World world, string countryId)
    {
        var stats = world[countryId].Stats;
        var result = new SortedDictionary<string, double>(StringComparer.Ordinal);
        foreach (var id in PoliticsActions.ReignStats.Where(stats.ContainsKey))
            result[id] = Math.Round(stats[id].Value, 4);
        return result;
    }
}
