using Politeconomy.Sim;
using Politeconomy.Sim.Companies;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Tools;

/// <summary>Что меняют решения игрока о компаниях: одна и та же партия с count сделками над крупнейшими компаниями и без них, по годам.</summary>
static class CompanyDealReport
{
    public static int Run(GameData data, string country, string deal, int count, int years)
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
        var tax = CompanyModel.TaxRate(world, home);
        var state = deal.StartsWith("sell", StringComparison.Ordinal);
        foreach (var x in world.Companies![country].List.Where(x => x.Ownership == Company.State == state)
                     .OrderByDescending(x => CompanyDeals.Value(world, home, x, tax)).Take(count).ToList())
        {
            var plan = CompanyDeals.Plan(world, home, x, deal, tax);
            Console.WriteLine($"{x.Name,-26} цена {Fmt.MoneyBig(CompanyDeals.Value(world, home, x, tax)),14}  бюджет {plan.Money / world.Economy![country].GdpUsd:P2} ВВП  громкость {CompanyDeals.Loudness(world, home, x):F2}  " +
                              $"за {plan.For.Count}, против {plan.Against.Count}  {plan.WhyNot} {(CompanyDeals.Make(world, country, x.Id, deal) ? "" : "НЕ СОСТОЯЛАСЬ")}");
        }
        Console.WriteLine("\nГод   компании, % ВВП | доходы бюджета, % ВВП | долг, % ВВП | реальный ВВП | безработица | рейтинг власти | капитал | рабочие | ставка (премия) | закон   (без сделок → со сделками)");
        for (var month = 3; month <= years * 12; month += month < 12 ? 9 : 12)
        {
            Parallel.ForEach(games, g => g.RunUntil(data.Scenario.StartDate.AddMonths(month).AddDays(1)));
            string Both(Func<Sim.Model.World, double> f, string format) => $"{f(games[0].World).ToString(format)} → {f(games[1].World).ToString(format)}";
            var c = world.Companies[country];
            Console.WriteLine($"{world.Date:yyyy-MM} {c.Dividends / world.Economy![country].GdpUsd:P2} | {Both(w => w.Economy![country].TotalRevenue / w.Economy[country].NominalGdp, "P2")} | " +
                              $"{Both(w => w.Economy![country].Debt / w.Economy[country].NominalGdp, "P1")} | {Both(w => w.Economy![country].RealGdp / w.Economy[country].RealGdp0, "F4")} | {Both(w => w.Economy![country].Unemployment, "P2")} | " +
                              $"{Both(w => w[country].Stat("approval_pct"), "F1")} | {Both(w => w.Society![country].Satisfaction[7], "F1")} | {Both(w => w.Society![country].Satisfaction[1], "F1")} | " +
                              $"{Both(w => w.Economy![country].Spread, "P2")} | {Both(w => w[country].Stat("rule_of_law_index"), "F1")}");
        }
        return 0;
    }
}
