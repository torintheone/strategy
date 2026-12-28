using Politeconomy.Sim;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Regions;

namespace Politeconomy.Tools;

/// <summary>Регионы страны: доход, безработица, настроение и главные отрасли на старте и через несколько лет; с --program — что даёт помощь.</summary>
static class RegionReport
{
    public static int Run(GameData data, string country, int years, string? program)
    {
        var sim = GameSetup.NewGame(data).Simulation;
        var world = sim.World;
        world.PlayerCountry = country;
        var poorest = RegionModel.Of(world, country).Where(r => r.Share > 0.005).MinBy(r => r.Income)!.Id;
        if (program != null)
            Console.WriteLine($"Помощь «{program}», {poorest}: {(RegionActions.Help(world, country, poorest, program) ? "начата" : "НЕЛЬЗЯ")}");
        for (var year = 0; year <= years; year++)
        {
            if (year > 0)
                sim.RunUntil(data.Scenario.StartDate.AddYears(year).AddDays(1));
            var list = RegionModel.Of(world, country);
            Console.WriteLine($"\n{world.Date:yyyy-MM-dd}: безработица {world.Economy![country].Unemployment:P1}, настроение {world[country].Stat("satisfaction"):F1}, программа в {poorest}: "
                + (list.FirstOrDefault(r => r.Id == poorest) is { } p ? $"доход {p.Income:F2}, безработица {p.Unemployment:F1}%, настроение {p.Mood:F0}" : "—"));
            Print(world, year == 0 ? list : list.OrderBy(r => r.Mood).Take(4).Concat(list.OrderByDescending(r => r.Mood).Take(4)));
        }
        return 0;
    }

    static void Print(World world, IEnumerable<RegionLife> list)
    {
        foreach (var r in list)
            Console.WriteLine($"{world.RegionById(r.Id)!.Name,-32} {r.Share,6:P1} выпуск {r.Output,5:F2} доход {r.Income,5:F2} безр. {r.Unemployment,5:F1} настр. {r.Mood,3:F0} тренд {r.Trend * 100,5:F1}  "
                + string.Join(", ", r.Known.Select(i => $"{world.Data.Industries.Industries[i].Name} {r.Industries[i]:P0}"))
                + "  | " + string.Join("; ", r.Factors.Select(f => $"{f.Label[..Math.Min(12, f.Label.Length)]} {f.Value:F0}")));
    }
}
