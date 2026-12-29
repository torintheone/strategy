using Politeconomy.Sim;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Entourage;
using Politeconomy.Sim.Text;

/// <summary>Окружение игрока: кто чего хочет, кто с кем дружит, и что происходит за несколько лет. entourage --country X --years N --fire K</summary>
static class EntourageReport
{
    public static int Run(GameData data, string country, int years, int fire)
    {
        var sim = GameSetup.NewGame(data).Simulation;
        var world = sim.World;
        Politeconomy.Sim.Politics.PoliticsActions.PlayAs(world, country);
        var e = world.Entourage!;
        foreach (var c in EntourageModel.Contacts(world, country))
        {
            var a = e.People[c.Person.Id];
            var ties = e.Ties.Where(t => t.Has(c.Person.Id)).Select(t => (EntourageModel.Friends(data, t) ? "+" : "−") + t.Other(c.Person.Id));
            Console.WriteLine($"{c.Person.Id,8} {c.Kind,-9} {c.Place,-14} {c.Person.Name,-28} лоял. {c.Person.Loyalty,3:F0} попул. {c.Person.Popularity,3:F0} амб. {a.Ambition,3:F0} обида {EntourageFallout.Grudge(world, c.Person, a),3:F0} {a.Goal,-7} {a.GoalPost,-14} {string.Join(' ', ties)}");
        }
        var posts = data.Government.Posts;
        for (var month = 1; month <= years * 12; month++)
        {
            // Для проверки: первые месяцы игрок увольняет министров подряд.
            if (month <= fire)
            {
                Politeconomy.Sim.Government.GovernmentActions.RequestCandidates(world, country, posts[month - 1].Id);
                Politeconomy.Sim.Government.GovernmentActions.Appoint(world, country, posts[month - 1].Id, 0);
            }
            var before = world.Date;
            sim.RunUntil(world.Date.AddMonths(1));
            foreach (var x in world.Journal.Where(x => x.Country == country && x.Date > before && (x.Kind is "entourage" or "resignation" or "leader" or "power")))
                Console.WriteLine($"{Fmt.Date(x.Date)}: {x.Text}");
            if (world.Defeat != null)
            {
                Console.WriteLine($"{Fmt.Date(world.Date)}: власть сменилась");
                world.Defeat = null;
            }
            foreach (var i in world.Entourage?.Intrigues.Where(i => i.Kind == Intrigue.Plot && month % 3 == 0) ?? [])
                Console.WriteLine($"  заговор: сила {i.Strength:F0}, улики {i.Proof:F0}, участников {i.Members.Count + 1}, директоров {i.Companies.Count}, удастся с вероятностью {IntrigueModel.Odds(world, country, i):F2}");
            if (month % 12 == 0)
                Console.WriteLine($"— {world.Date.Year}: одобрение {world[country].Stat("approval_pct"):F1}, команда {EntourageModel.Team(world, country):F1}, лояльность {world.Government![country].Ministers.Values.Average(m => m.Loyalty):F0}, " +
                                  $"популярность {world.Government[country].Ministers.Values.Average(m => m.Popularity):F0}, связей {world.Entourage!.Ties.Count}, в оппозиции {world.Entourage.People.Values.Count(a => a.FormerPost != null)}");
        }
        return 0;
    }
}
