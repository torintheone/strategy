using Politeconomy.Sim;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Regions;
using Politeconomy.Sim.Text;

namespace Politeconomy.Tools;

/// <summary>Беды регионов: какие заводы закрываются у страны игрока и что там с протестами, как решение (--choice) меняет дело; сколько раз своим регионам помогли страны под управлением ИИ.</summary>
static class TroubleReport
{
    public static int Run(GameData data, string country, int years, string choice)
    {
        var sim = GameSetup.NewGame(data).Simulation;
        var world = sim.World;
        PoliticsActions.PlayAs(world, country);
        int threats = 0, protests = 0, months = 0;
        var known = new HashSet<int>();
        var reach = new SortedDictionary<int, List<double>>();
        for (var month = 1; month <= years * 12; month++)
        {
            var from = world.Date;
            sim.RunUntil(data.Scenario.StartDate.AddMonths(month));
            foreach (var j in world.Journal.Where(j => j.Date >= from && j.Date < world.Date && j.Country == country && j.Kind is "closure" or "protest"))
                Console.WriteLine($"{j.Date:yyyy-MM} {j.Text}");
            foreach (var x in world.RegionLife!.Countries[country].Closures.Where(x => x.Decision == null).ToList())
            {
                threats++;
                Console.WriteLine($"        безработица там +{x.Points:F1} п. п., зарплаты {x.Wages:F3}% ВВП, выкуп {Fmt.MoneyBig(ClosureModel.Price(world, country, x) ?? 0)}: «{choice}» {(ClosureModel.Answer(world, country, x.Id, choice) ? "принято" : ClosureModel.WhyNot(world, country, x, choice))}");
            }
            foreach (var c in world.Countries)
                foreach (var p in world.Politics![c.Id].Protests.Where(p => p.Regions.Count > 0 && p.Months > 3))
                {
                    if (!reach.TryGetValue(p.Stage, out var list))
                        reach[p.Stage] = list = [];
                    list.Add(RegionModel.Of(world, c.Id).Where(r => p.Regions.Contains(r.Id)).Sum(r => r.Share));
                }
            foreach (var p in world.Politics![country].Protests)
                protests += known.Add(p.Id) ? 1 : 0;
            months += world.Politics![country].Protests.Count > 0 ? 1 : 0;
        }
        Console.WriteLine($"\n{country}, {years} лет: угроз закрытия {threats}, протестов {protests}, месяцев с протестами {months}");
        Console.WriteLine("Доля жителей в регионах с протестом по стадиям: " + string.Join(", ", reach.Select(r => $"{ProtestModel.Stages[r.Key]} {r.Value.Average():P0} ({r.Value.Count})")));
        Console.WriteLine($"Помощь своим регионам у ИИ: {world.Ai!.Counts.GetValueOrDefault("region")} решений; сейчас идёт программ: {world.RegionLife!.Countries.Where(c => c.Key != country).Sum(c => c.Value.Programs.Count)}");
        foreach (var (id, ai) in world.Ai.Countries.Where(a => a.Value.Decisions.Any(d => d.Kind == "region")).Take(8))
            Console.WriteLine($"  {id}: {ai.Decisions.Last(d => d.Kind == "region").Text} — {ai.Decisions.Last(d => d.Kind == "region").Why}");
        return 0;
    }
}
