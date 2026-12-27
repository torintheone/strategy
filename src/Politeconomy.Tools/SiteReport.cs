using Politeconomy.Sim;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Infrastructure;
using Politeconomy.Sim.Text;

namespace Politeconomy.Tools;

/// <summary>Заводы и станции в областях: что можно построить в стране и что меняет одна стройка — одна и та же партия с ней и без неё, по годам.</summary>
static class SiteReport
{
    public static int Run(GameData data, string country, string? site, int size, string financing, int years)
    {
        Simulation Game()
        {
            var sim = GameSetup.NewGame(data).Simulation;
            sim.World.PlayerCountry = country;
            return sim;
        }
        var games = new[] { Game(), Game() };
        var world = games[1].World;
        var home = world[country];
        foreach (var record in data.Infrastructure.Projects.Where(p => p.Placed))
        {
            Console.WriteLine(record.Name);
            for (var s = 0; s < data.InfrastructureBalance.SiteSizes.Count; s++)
            {
                var o = InfrastructureModel.Quote(world, home, record, null, s);
                Console.WriteLine($"   {data.InfrastructureBalance.SiteSizes[s],3}× {o.Cost,7:P2} ВВП  {o.Months,3} мес.  {o.Effect,-45} мест {o.Jobs,8:F0}  ток {o.Power,6:F2} ТВт·ч  {o.Unavailable}");
            }
        }
        if (site == null)
            return 0;
        var region = world.Regions.Where(r => r.Owner == country).MaxBy(r => r.Info.Population)!.Id;
        Console.WriteLine($"\n{site} в {region}: {(InfrastructureModel.Start(world, country, site, financing, financing == "loan" ? "CHN" : null, region, size) ? "начата" : "НЕЛЬЗЯ")}");
        Console.WriteLine("Дата | реальный ВВП | доходы, % ВВП | расходы, % ВВП | долг, % ВВП | безработица | рейтинг | прибыль гос. компаний, % ВВП   (без стройки → со стройкой)");
        for (var year = 1; year <= years; year++)
        {
            Parallel.ForEach(games, g => g.RunUntil(data.Scenario.StartDate.AddYears(year).AddDays(1)));
            string Both(Func<Sim.Model.World, double> f, string format) => $"{f(games[0].World).ToString(format)} → {f(games[1].World).ToString(format)}";
            Console.WriteLine($"{world.Date:yyyy-MM} | {Both(w => w.Economy![country].RealGdp / w.Economy[country].RealGdp0, "F4")} | {Both(w => w.Economy![country].TotalRevenue / w.Economy[country].NominalGdp, "P2")} | " +
                              $"{Both(w => w.Economy![country].TotalSpending / w.Economy[country].NominalGdp, "P2")} | {Both(w => w.Economy![country].Debt / w.Economy[country].NominalGdp, "P1")} | " +
                              $"{Both(w => w.Economy![country].Unemployment, "P2")} | {Both(w => w[country].Stat("approval_pct"), "F1")} | {world.Companies![country].Dividends / world.Economy![country].GdpUsd:P2}");
        }
        foreach (var entry in world.Journal.Where(j => j.Country == country && j.Kind == "project"))
            Console.WriteLine($"{Fmt.Date(entry.Date)}: {entry.Text}");
        return 0;
    }
}
