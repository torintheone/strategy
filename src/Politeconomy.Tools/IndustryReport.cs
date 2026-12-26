using Politeconomy.Sim;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Text;

namespace Politeconomy.Tools;

/// <summary>Отрасли и цепочки поставок: сколько стран теряет выпуск из-за нехватки, баланс товаров в мире, отрасли одной страны.</summary>
static class IndustryReport
{
    public static int Run(GameData data, string country, int years)
    {
        var sim = GameSetup.NewGame(data).Simulation;
        var world = sim.World;
        var goods = data.Chains.Goods;
        Console.WriteLine("Год    страны с потерями >1% / >5%   хуже всех        доступность товаров в мире");
        for (var y = 0; y <= years; y++)
        {
            if (y > 0)
                sim.RunUntil(data.Scenario.StartDate.AddYears(y));
            var w = world.Industry!;
            var worst = w.Countries.MaxBy(c => c.Value.Cut.Max());
            Console.WriteLine($"{world.Date.Year}   {w.Countries.Count(c => c.Value.Cut.Max() > 0.01),4} / {w.Countries.Count(c => c.Value.Cut.Max() > 0.05),-4}   " +
                              $"{worst.Key} {worst.Value.Cut.Max():P1}   {string.Join(" ", goods.Select((g, i) => $"{g.Industry[..4]} {w.Available[i]:F2}"))}");
        }
        var c = world.Industry![country];
        var e = world.Economy![country];
        Console.WriteLine($"\n{country}, {Fmt.Date(world.Date)}: товары (своё, не хватает, цена)");
        for (var g = 0; g < goods.Count; g++)
            Console.WriteLine($"  {goods[g].Name,-42} {c.OwnGoods[g],6:P0} {c.MissingGoods[g],7:P1} {c.PriceGoods[g],6:F2}");
        Console.WriteLine("Отрасли (доля ВВП, рост за год, потери из-за поставок)");
        for (var i = 0; i < c.Cut.Length; i++)
            Console.WriteLine($"  {data.Industries.Industries[i].Name,-42} {e.Output[i] / e.RealGdp,6:P1} {c.Growth[i],7:P1} {c.Cut[i],6:P1}");
        return 0;
    }
}
