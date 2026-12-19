using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Military;

/// <summary>
/// Решения ИИ на войне — их принимает командующий (MODEL.md, «Вокруг фронта»). Каждый месяц главная страна каждой стороны
/// (если на этой стороне нет игрока — тогда приказы отдаёт игрок): слабее противника (сила стороны ниже AiDefendRatio его
/// силы) и устала (от AiDefendExhaustion) — держать оборону на всех направлениях, иначе наступать; главного удара не
/// выбирает. Всеобщая мобилизация — если занято больше AiGeneralOccupied своей земли; в мире — как без решения. Опасного или бездарного командующего ИИ меняет.
/// </summary>
public static class WarAi
{
    public static void Month(World world)
    {
        var w = world.War!;
        var b = world.Data.WarSupportBalance;
        var player = world.PlayerCountry;
        var mobilize = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var war in w.Wars)
            for (var side = 1; side <= 2; side++)
            {
                var members = side == 1 ? war.Attackers : war.Defenders;
                var main = side == 1 ? war.Attacker : war.Defender;
                if (player != null && members.Contains(player))
                    continue;
                var ratio = WarModel.SideStrength(world, war, side) / Math.Max(1e-9, WarModel.SideStrength(world, war, 3 - side));
                var tired = w.Armies[main].Exhaustion >= b.AiDefendExhaustion;
                var stance = ratio < b.AiDefendRatio && tired ? WarCommand.Defend : WarCommand.Attack;
                foreach (var enemy in side == 1 ? war.Defenders : war.Attackers)
                    if (stance == WarCommand.Attack)
                        war.Orders.Remove(main + ":" + enemy);
                    else
                        war.Orders[main + ":" + enemy] = stance;
                // Главного удара ИИ не выбирает: нападающие и так сосредоточены на спорных регионах (war.focus).
                war.Strike.Remove(main);
                var general = WarFront.OccupiedShare(world, main) > b.AiGeneralOccupied;
                mobilize[main] = Math.Max(mobilize.GetValueOrDefault(main), general ? 2 : 1);
            }
        foreach (var country in world.Countries)
        {
            if (country.Id == player || !w.Armies.TryGetValue(country.Id, out var a))
                continue;
            // Без решения — частичная на войне, нет в мире (как до 10.5); всеобщую ИИ объявляет сам.
            a.Mobilization = mobilize.GetValueOrDefault(country.Id) == 2 ? 2 : null;
            if (a.Commander is not { } c)
                continue;
            var danger = CommanderModel.Danger(world.Data, c);
            var inept = WarModel.AtWar(world, country.Id) && c.Talent < b.AiReplaceTalent && c.Fame < b.AiReplaceFame && c.Lost > c.Captured;
            if (danger >= b.AiReplaceDanger || inept)
            {
                CommanderModel.Replace(world, country.Id);
                if (world.Ai?.Countries.GetValueOrDefault(country.Id) is { } ai)
                    new Ai.AiTurn(world, country, ai).Record("war", $"Сменил командующего армией: {c.Person.Name} → {a.Commander!.Person.Name}.",
                        danger >= b.AiReplaceDanger ? "генерал слишком знаменит и нелоялен — опасен для власти" : "командующий проигрывает: регионов потеряно больше, чем взято");
            }
        }
    }
}
