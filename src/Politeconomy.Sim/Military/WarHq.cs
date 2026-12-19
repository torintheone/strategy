using Politeconomy.Sim.Model;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Military;

/// <summary>
/// Сводка ставки: по понедельникам, пока страна игрока воюет, — строка в ленте новостей (без паузы). Темы идут по
/// кругу: наше наступление, оборона, силы и потери. MODEL.md, «Решения на войне».
/// </summary>
public static class WarHq
{
    public static void Day(World world)
    {
        if (world.Date.DayOfWeek != DayOfWeek.Monday || world.PlayerCountry is not { } me || world.War is not { } w)
            return;
        var war = w.Wars.Where(x => x.Involves(me)).OrderBy(x => x.IsMain(me) ? 0 : 1).ThenBy(x => x.Id).FirstOrDefault();
        if (war == null)
            return;
        var week = (world.Date.DayNumber - war.Start.DayNumber) / 7;
        var text = Summary(world, war, me, week % 3);
        var enemy = war.Side(me) == 1 ? war.Defender : war.Attacker;
        Sim.News.NewsModel.Report(world, me, "war_hq", text, enemy, home: true);
    }

    /// <summary>Сводка: topic 0 — наше наступление, 1 — оборона, 2 — силы, потери и усталость.</summary>
    public static string Summary(World world, War war, string me, int topic)
    {
        var side = war.Side(me);
        var ours = war.Front.Where(kv => war.Side(world.RegionById(kv.Key)?.Controller) == 3 - side).OrderByDescending(kv => kv.Value).FirstOrDefault();
        var theirs = war.Front.Where(kv => war.Side(world.RegionById(kv.Key)?.Controller) == side).OrderByDescending(kv => kv.Value).FirstOrDefault();
        switch (topic)
        {
            case 0:
                if (ours.Key != null)
                    return $"Сводка ставки: наступаем на регион «{WarModel.RegionName(world, ours.Key)}» — продвинулись на {WarFront.Progress(ours.Value)}" +
                           (WarCommand.StrikeOf(war, side) is { } strike ? $"; главный удар — «{WarModel.RegionName(world, strike)}»." : ".");
                return "Сводка ставки: наше наступление нигде не продвигается — сил для перевеса не хватает.";
            case 1:
                if (theirs.Key != null)
                    return $"Сводка ставки: противник давит на регион «{WarModel.RegionName(world, theirs.Key)}» — он продвинулся на {WarFront.Progress(theirs.Value)}.";
                return "Сводка ставки: оборона держится, противник нигде не продвигается.";
            default:
                var a = world.War!.Armies[me];
                var ratio = WarModel.SideStrength(world, war, side) / Math.Max(1e-9, WarModel.SideStrength(world, war, 3 - side));
                var lost = side == 1 ? war.AttackerLosses : war.DefenderLosses;
                return $"Сводка ставки: соотношение сил {Fmt.Number(ratio, 1)} : 1, в армии {Fmt.People(a.Soldiers)}, погибли {Fmt.People(lost)}, " +
                       $"усталость от войны {Fmt.Number(a.Exhaustion, 0)} из 100.";
        }
    }
}
