using Politeconomy.Sim;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Intelligence;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Text;

namespace Politeconomy.Tools;

/// <summary>
/// Команда intelligence: служба, контрразведка, сети и чужие агенты у нескольких стран на старте и в конце прогона (игрок
/// ничего не решает), потом одно досье и проверка министров за страну --country (по умолчанию Россия) — как их увидит игрок.
/// </summary>
static class IntelligenceReport
{
    static readonly string[] Shown = ["USA", "CHN", "RUS", "DEU", "IND", "BRA", "TUR", "ISR", "POL", "EST", "NGA", "PRK", "TUV"];

    public static int Run(GameData data, int years, string? player)
    {
        var me = player ?? "RUS";
        var sim = GameSetup.NewGame(data).Simulation;
        var world = sim.World;
        PoliticsActions.PlayAs(world, me);
        void Print()
        {
            Console.WriteLine($"\n{Fmt.Date(world.Date)}: сила службы, контрразведка, чужие агенты; сети");
            foreach (var id in Shown.Where(id => world.ById(id) != null))
            {
                var c = world.Intelligence![id];
                Console.WriteLine($"  {world[id].Name,-16} {c.Service,4:F0} {c.Counter,4:F0} {IntelligenceModel.ForeignAgents(world, id),4:F0}   " +
                                  string.Join(", ", c.Networks.OrderByDescending(n => n.Value).Take(5).Select(n => $"{world[n.Key].Name} {n.Value:F0}")));
            }
        }
        Print();
        var mine = world.Intelligence![me];
        var target = mine.Networks.MaxBy(n => n.Value).Key;
        IntelligenceOps.StartCollect(world, me, target);
        var posts = data.Government.Posts.Where(p => p.Id != IntelligenceModel.DirectorPost).Select(p => p.Id).ToList();
        var end = world.Date.AddYears(years);
        var caught = 0;
        while (world.Date < end)
        {
            sim.RunUntil(world.Date.AddMonths(1));
            caught += world.Intelligence!.Countries.Values.Sum(c => c.Caught.Count(x => x.Date == world.Date));
            if (posts.Count > 0 && IntelligenceOps.StartVet(world, me, posts[0]))
                posts.RemoveAt(0);
            if (!mine.Dossiers.ContainsKey(target))
                IntelligenceOps.StartCollect(world, me, target);
        }
        Print();
        Console.WriteLine($"\nРаскрытий сетей в мире — {(double)caught / years:F0} в год.");
        if (mine.Dossiers.GetValueOrDefault(target) is { } dossier)
        {
            Console.WriteLine($"\nДосье: {world[target].Name}, {Fmt.Date(dossier.Date)}, сеть {dossier.Network:F0}");
            foreach (var s in dossier.Sections)
                Console.WriteLine($"  {s.Title}\n    " + string.Join("\n    ", s.Lines));
        }
        Console.WriteLine("\nПроверки министров:");
        foreach (var (post, check) in mine.Checks)
            Console.WriteLine($"  {post}: {check.Name} — {(check.Found ? DossierWriter.Verdict(check.Spin) : "улик нет")} {string.Join(" ", check.Lines)}");
        Console.WriteLine("\nЖурнал:");
        foreach (var j in world.Journal.Where(j => j.Kind == "intelligence"))
            Console.WriteLine($"  {Fmt.Date(j.Date)} {j.Text}");
        return 0;
    }
}
