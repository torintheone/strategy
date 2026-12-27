using Politeconomy.Sim;
using Politeconomy.Sim.Data;

namespace Politeconomy.Tools;

/// <summary>Хозяйство мира по годам: договоры о поставках, сделки ИИ с компаниями, стройки, нехватка; в конце — договоры и объекты одной страны.</summary>
static class SupplyReport
{
    public static int Run(GameData data, string country, int years)
    {
        var sim = GameSetup.NewGame(data).Simulation;
        var world = sim.World;
        Console.WriteLine("Год   договоров (недопоставка)  сделок: выкуп/изъятие/продажа  управляют компаниями  строек идёт/готово  страны с потерями >1%  новости мира о хозяйстве за год");
        for (var y = 1; y <= years; y++)
        {
            sim.RunUntil(data.Scenario.StartDate.AddYears(y));
            var deals = world.Industry!.Deals;
            var companies = world.Companies!.Countries.Values.SelectMany(c => c.List).ToList();
            var projects = world.Infrastructure!.Countries.Values.SelectMany(c => c.Projects).Where(p => p.Region != null).ToList();
            Console.WriteLine($"{world.Date.Year}  {deals.Count,5} ({deals.Count(d => d.Delivered < 0.99)})   " +
                              $"{companies.Count(x => x.Ownership == "state" && x.Nationalized != null && !x.Taken)}/{companies.Count(x => x.Taken)}/{companies.Count(x => x.Origin == "state" && x.Ownership != "state")}   " +
                              $"{world.Companies.Countries.Values.Count(c => c.Managed),5}   {projects.Count(p => !p.Done)}/{projects.Count(p => p.Done)}   " +
                              $"{world.Industry.Countries.Values.Count(c => c.Cut.Max() > 0.01),4}   " +
                              string.Join(" ", world.News!.Items.Where(n => n.Source is "supply" or "supply_break" or "nationalization" or "project" or "company").GroupBy(n => n.Source).Select(g => $"{g.Key}:{g.Count()}")) + $" из {world.News.Items.Count}");
        }
        Console.WriteLine($"\nДоговоры {country}:");
        foreach (var d in world.Industry!.Deals.Where(d => d.Buyer == country || d.Seller == country))
            Console.WriteLine($"  {d.Seller} → {d.Buyer} {d.Good,-12} {d.Volume / 1e9:F2} млрд, цена {d.Price:F2}, до {d.Until}, поставлено {d.Delivered:P0}");
        Console.WriteLine("Последние решения о хозяйстве:");
        foreach (var (id, ai) in world.Ai!.Countries.Where(a => country == "all" || a.Key == country))
            foreach (var x in ai.Decisions.Where(x => x.Kind is "supply" or "company" or "project"))
                Console.WriteLine($"  {id} {x.Date} {x.Text} — {x.Why}");
        return 0;
    }
}
