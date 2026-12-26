using Politeconomy.Sim;
using Politeconomy.Sim.Companies;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Text;

namespace Politeconomy.Tools;

/// <summary>Компании: рентабельность по отраслям и владельцам в мире, сколько убыточных и разорившихся, список компаний одной страны.</summary>
static class CompanyReport
{
    public static int Run(GameData data, string country, int years)
    {
        var sim = GameSetup.NewGame(data).Simulation;
        var world = sim.World;
        for (var y = 0; y <= years; y++)
        {
            var known = world.Countries.SelectMany(c => world.Companies![c.Id].List.Select(x => (c.Id, x.Id))).ToHashSet();
            if (y > 0)
                sim.RunUntil(data.Scenario.StartDate.AddYears(y));
            var all = world.Countries.SelectMany(c => world.Companies![c.Id].List.Select(x => (Country: c.Id, Company: x, A: CompanyModel.Accounts(world, c, x)))).ToList();
            var margins = all.Select(x => x.A.Margin).Order().ToList();
            Console.WriteLine($"{world.Date.Year}  компаний {all.Count}, новых {all.Count(x => !known.Contains((x.Country, x.Company.Id)))}, в убытке {(double)margins.Count(m => m < 0) / all.Count:P0}, " +
                              $"рентабельность 10/50/90%: {margins[all.Count / 10]:P1} {margins[all.Count / 2]:P1} {margins[all.Count * 9 / 10]:P1}; нефть {world.Economy!.OilPrice:F2} руда {world.Economy.OresPrice:F2} еда {world.Economy.FoodPrice:F2}");
            if (y != 0 && y != years)
                continue;
            foreach (var g in all.GroupBy(x => x.Company.Industry))
            {
                var m = g.Select(x => x.A.Margin).Order().ToList();
                Console.WriteLine($"   {g.Key,-14} {m.Count,5}  мин {m[0],7:P1} мед {m[m.Count / 2],7:P1} макс {m[^1],7:P1}  убыточных {(double)m.Count(v => v < 0) / m.Count,5:P0}");
            }
            foreach (var g in all.GroupBy(x => x.Company.Ownership))
                Console.WriteLine($"   {g.Key,-8} {(double)g.Count() / all.Count,5:P0}  в среднем {g.Average(x => x.A.Margin):P1}");
        }
        Console.WriteLine($"\n{country}, {Fmt.Date(world.Date)}");
        foreach (var x in Sim.Engine.CompanySnapshot.Capture(world, world[country], world.Companies![country]))
            Console.WriteLine($"  {x.Name,-28} {data.Companies.Branch(x.Industry, x.Branch).Name,-34} {x.Ownership,-8} {x.Holder,-24} продажи {Fmt.MoneyBig(x.Accounts.Sales),14} прибыль {Fmt.MoneyBig(x.Accounts.Profit),14} {x.Accounts.Margin,6:P1} людей {Fmt.People(x.Accounts.Workers),10}");
        return 0;
    }
}
