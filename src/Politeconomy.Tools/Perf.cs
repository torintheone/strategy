using System.Diagnostics;
using Politeconomy.Sim;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Text;

namespace Politeconomy.Tools;

/// <summary>
/// Команда perf: замер шага модели по ТЗ («Архитектура и техника»): месячный шаг на 190 стран — не дольше 200 мс,
/// дневной — не дольше 10 мс. Шаг 1 января (с годовыми системами) считается отдельно — он реже и тяжелее.
/// Печатает медиану, 95-й перцентиль и максимум шагов, самые долгие месяцы и самые тяжёлые системы; ошибка, если
/// медианный месяц дольше 200 мс или средний день дольше 10 мс.
/// </summary>
static class Perf
{
    public const double MonthLimitMs = 200, DayLimitMs = 10;

    public static int Report(GameData data, int years)
    {
        var start = GameSetup.NewGame(data);
        var world = start.Simulation.World;
        var systems = start.Simulation.Systems;
        Console.WriteLine($"Замер шага: {world.Countries.Count} стран, {years} лет с {Fmt.Date(world.Date)}, игрок — {world.PlayerCountry ?? "нет"}.");

        // Первые дни после разогрева — прогрев JIT, их не считаем.
        start.Simulation.StepDays(40);
        var days = new List<double>();
        var months = new List<double>();
        var januaries = new List<double>();
        var bySystem = systems.ToDictionary(s => s, _ => 0.0);
        var monthsBySystem = systems.ToDictionary(s => s, _ => 0.0);
        var end = world.Date.AddYears(years);
        var clock = new Stopwatch();
        var monthSteps = new List<(double Ms, DateOnly Date, List<(string Name, double Ms)> Systems)>();
        var gcBefore = GC.CollectionCount(2);
        while (world.Date < end)
        {
            world.Date = world.Date.AddDays(1);
            var newMonth = world.Date.Day == 1;
            var newYear = newMonth && world.Date.Month == 1;
            var total = 0.0;
            var step = new List<(string Name, double Ms)>();
            foreach (var system in systems)
            {
                var due = system.Frequency switch
                {
                    SimFrequency.Daily => true,
                    SimFrequency.Monthly => newMonth,
                    _ => newYear,
                };
                if (!due)
                    continue;
                clock.Restart();
                system.Run(world);
                var ms = clock.Elapsed.TotalMilliseconds;
                total += ms;
                step.Add((system.Name, ms));
                bySystem[system] += ms;
                if (newMonth && !newYear)
                    monthsBySystem[system] += ms;
            }
            (newYear ? januaries : newMonth ? months : days).Add(total);
            if (newMonth && !newYear)
                monthSteps.Add((total, world.Date, step));
        }

        Console.WriteLine($"Дневной шаг:  в среднем {days.Average():F2} мс, медиана {Pct(days, 0.5):F2} мс, 95% {Pct(days, 0.95):F2} мс, максимум {days.Max():F2} мс (предел {DayLimitMs} мс).");
        Console.WriteLine($"Месячный шаг: медиана {Pct(months, 0.5):F0} мс, 95% {Pct(months, 0.95):F0} мс, максимум {months.Max():F0} мс (предел {MonthLimitMs} мс).");
        Console.WriteLine($"Всего на шаги: {(days.Sum() + months.Sum() + januaries.Sum()) / 1000:F1} с (дни {days.Sum() / 1000:F1} с, месяцы {months.Sum() / 1000:F1} с).");
        Console.WriteLine($"Шаг 1 января: медиана {Pct(januaries, 0.5):F0} мс, максимум {januaries.Max():F0} мс.");
        Console.WriteLine($"Полных сборок мусора за прогон: {GC.CollectionCount(2) - gcBefore}.");
        Console.WriteLine("Самые долгие месяцы:");
        foreach (var (ms, date, steps) in monthSteps.OrderByDescending(x => x.Ms).Take(5))
            Console.WriteLine($"  {Fmt.Date(date)}, {ms:F0} мс: " + string.Join(", ", steps.OrderByDescending(x => x.Ms).Take(5).Select(x => $"{x.Name} {x.Ms:F0}")));
        Console.WriteLine("Самые тяжёлые системы в месячном шаге (в среднем за месяц):");
        foreach (var (system, ms) in monthsBySystem.OrderByDescending(kv => kv.Value).Take(12))
            Console.WriteLine($"  {system.Name,-28} {ms / months.Count,8:F1} мс");
        Console.WriteLine("Всего за прогон по системам (включая дни и январи):");
        foreach (var (system, ms) in bySystem.OrderByDescending(kv => kv.Value).Take(8))
            Console.WriteLine($"  {system.Name,-28} {ms / 1000,8:F1} с");

        // Хэш состояния мира: ускорение не должно менять ни одного числа (сравнить до и после правки).
        Console.WriteLine($"Хэш мира на {Fmt.Date(world.Date)}: {Politeconomy.Sim.Save.SaveGame.Hash(world)}");
        // Критерий: типичный (медианный) месяц и средний день. Редкие тяжёлые месяцы (сессия Совета, решения ИИ о войне,
        // сборка мусора) и дни событий (4 в месяц) печатаются выше для сведения (DECISIONS D-283).
        var failures = 0;
        if (Pct(months, 0.5) > MonthLimitMs)
        {
            Console.Error.WriteLine($"ОШИБКА типичный месячный шаг дольше {MonthLimitMs} мс");
            failures++;
        }
        if (days.Average() > DayLimitMs)
        {
            Console.Error.WriteLine($"ОШИБКА средний дневной шаг дольше {DayLimitMs} мс");
            failures++;
        }
        return failures;
    }

    static double Pct(List<double> values, double p)
    {
        var sorted = values.OrderBy(v => v).ToList();
        return sorted[Math.Clamp((int)Math.Ceiling(p * sorted.Count) - 1, 0, sorted.Count - 1)];
    }
}
