using System.Diagnostics;
using Politeconomy.Sim;
using Politeconomy.Sim.Agenda;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Events;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Text;

namespace Politeconomy.Tools;

/// <summary>
/// Команда agenda: повестка и подсказки министров без действий игрока (на события — ответ по умолчанию). Для каждой
/// страны — какие задачи приходили, с какой целью и чем кончились, сколько подсказок в год и какие; в конце — сколько
/// задач выполнилось само собой (ориентир: заметно меньше половины, иначе награда даётся даром).
/// </summary>
static class AgendaReport
{
    static readonly string[] DefaultCountries = ["DEU", "BRA", "TUR", "NGA", "IND", "JPN"];

    public static int Run(GameData data, int years, string? country)
    {
        var countries = country == null ? DefaultCountries : country.Split(',');
        int done = 0, failed = 0, hints = 0;
        var templates = new SortedDictionary<string, (int Offered, int Done)>(StringComparer.Ordinal);
        var hinted = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var id in countries)
        {
            var timer = Stopwatch.StartNew();
            var sim = GameSetup.NewGame(data).Simulation;
            var world = sim.World;
            PoliticsActions.PlayAs(world, id);
            var end = world.Date.AddYears(years);
            var seenHint = 0;
            var logged = new HashSet<Politeconomy.Sim.Model.JournalEntry>();
            var lines = new List<string>();
            while (world.Date < end)
            {
                sim.RunUntil(world.Date.AddDays(1));
                foreach (var pending in world.Events![id].Pending.ToList())
                    EventModel.Decide(world, id, pending.Id, EventModel.DefaultOption(world, world[id], data.Events.Event(pending.Event)!).Id);
                if (world.Defeat != null)
                    PoliticsActions.ContinueAfterDefeat(world);
                foreach (var e in world.Journal.Where(j => j.Country == id && j.Kind == "agenda" && j.Date >= world.Date.AddDays(-2)))
                    if (logged.Add(e))
                        lines.Add($"  {e.Date:yyyy-MM-dd} {e.Text}");
                foreach (var h in world.Agenda!.Hints.Where(h => h.Id > seenHint))
                {
                    lines.Add($"  {h.Date:yyyy-MM-dd} подсказка [{h.Post}] {h.Text}");
                    seenHint = h.Id;
                    hints++;
                }
            }
            var a = world.Agenda!;
            Console.WriteLine($"{world[id].Name}: за {years} лет выполнено {a.Completed}, провалено {a.Failed}, сейчас {a.Tasks.Count}; " +
                              $"подсказок {lines.Count(l => l.Contains("подсказка"))}; прогон {timer.Elapsed.TotalSeconds:F0} с.");
            foreach (var l in lines.OrderBy(l => l, StringComparer.Ordinal))
                Console.WriteLine(l);
            done += a.Completed;
            failed += a.Failed;
            foreach (var t in a.Done.Concat(a.Tasks))
            {
                var (o, d) = templates.GetValueOrDefault(t.Template);
                templates[t.Template] = (o + 1, d + (t.Status == AgendaStatus.Done ? 1 : 0));
            }
            foreach (var h in a.Hinted.Keys)
                hinted[h] = hinted.GetValueOrDefault(h) + 1;
        }
        var total = Math.Max(1, done + failed);
        Console.WriteLine();
        Console.WriteLine($"Итого: выполнено само собой {done} из {done + failed} ({100.0 * done / total:F0}%), подсказок в год на страну {(double)hints / countries.Length / years:F1}.");
        Console.WriteLine("Задачи (последние 12 у каждой страны, предложено/выполнено): " + string.Join(", ", templates.Select(kv => $"{kv.Key} {kv.Value.Offered}/{kv.Value.Done}")));
        Console.WriteLine("Подсказки хоть раз (стран): " + string.Join(", ", hinted.Select(kv => $"{kv.Key} {kv.Value}")));
        var never = data.Agenda.Hints.Select(h => h.Id).Where(h => !hinted.ContainsKey(h)).ToList();
        Console.WriteLine("Подсказки ни разу: " + (never.Count == 0 ? "нет таких" : string.Join(", ", never)));
        return 0;
    }
}
