using Politeconomy.Sim.Diplomacy;
using Politeconomy.Sim.Intelligence;
using Politeconomy.Sim.Laws;
using Politeconomy.Sim.Military;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Ai;

/// <summary>
/// Оборона в решениях ИИ: военное положение, когда война идёт плохо; учения у границы враждебного соседа; военная база у
/// союзника, которому угрожает сосед. Броски — от своего генератора (IntelligenceModel.Rng), общий генератор мира не
/// трогается. MODEL.md, «Вокруг фронта».
/// </summary>
public static class AiDefense
{
    public static void Consider(AiTurn turn)
    {
        if (turn.World.War is null)
            return;
        if (WarModel.AtWar(turn.World, turn.Id))
        {
            Martial(turn);
            return;
        }
        Exercise(turn);
        Base(turn);
    }

    /// <summary>Главная сторона войны вводит военное положение, когда много своей земли занято или страна устала. Снимается само после войны.</summary>
    static void Martial(AiTurn turn)
    {
        var (world, b) = (turn.World, turn.World.Data.WarSupportBalance);
        if (!world.War!.Wars.Any(w => w.IsMain(turn.Id)) || WarCommand.IsMartial(world, turn.Id)
            || !turn.Ai.Ready("martial", world.Date, 6))
            return;
        var occupied = WarFront.OccupiedShare(world, turn.Id);
        var exhaustion = world.War.Armies[turn.Id].Exhaustion;
        if (occupied <= b.AiMartialOccupied && exhaustion < b.AiMartialExhaustion)
            return;
        if (!LawActions.Propose(world, turn.Id, WarCommand.MartialLaw, WarCommand.Martial))
            return;
        turn.Done("martial");
        turn.Record("law", "Вносит закон «Военное положение».", occupied > b.AiMartialOccupied
            ? $"противник занял земли, где живёт {Fmt.Number(occupied * 100, 0)}% населения"
            : $"страна устала от войны: {Fmt.Number(exhaustion, 0)} из 100");
    }

    /// <summary>Учения у границы самого враждебного соседа — тем чаще, чем важнее для правительства сила.</summary>
    static void Exercise(AiTurn turn)
    {
        var (world, b) = (turn.World, turn.World.Data.WarSupportBalance);
        if (!IntelligenceModel.Rng(world, turn.Id, "", "exercise").Chance(b.AiExerciseChance * turn.Ai.Power))
            return;
        var target = world.Countries.Select(c => (c.Id, Relations: DiplomacyModel.Relations(world, turn.Id, c.Id)))
            .Where(x => x.Id != turn.Id && x.Relations < b.AiExerciseBelow)
            .OrderBy(x => x.Relations).ThenBy(x => x.Id, StringComparer.Ordinal)
            .FirstOrDefault(x => WarSupport.CanExercise(world, turn.Id, x.Id).Allowed);
        if (target.Id == null || !WarSupport.StartExercise(world, turn.Id, target.Id, player: false))
            return;
        turn.Record("war", $"Проводит учения у границы страны «{world[target.Id].Name}».",
            $"враждебный сосед: отношения {Fmt.Signed(target.Relations, 0)} (приоритеты: {AiModel.Describe(turn.Ai)})");
    }

    /// <summary>Держава открывает базу у союзника, рядом с которым — его недруг: гарнизон сдерживает нападение.</summary>
    static void Base(AiTurn turn)
    {
        var (world, b) = (turn.World, turn.World.Data.WarSupportBalance);
        if (!turn.Ai.Ready("base", world.Date, b.AiBaseMonths) || world.War!.Bases.Count(x => x.Country == turn.Id) >= b.AiBases)
            return;
        turn.Ai.Last["base"] = world.Date;
        double Power(string id) => world.Diplomacy!.Power.GetValueOrDefault(id)?.Index ?? 0;
        var mine = Power(turn.Id);
        if (world.Countries.Count(c => Power(c.Id) > mine) >= b.AiBaseRank)
            return;
        var best = (Host: (string?)null, Threat: (string?)null, Relations: 0.0);
        foreach (var host in world.Countries)
        {
            if (!WarSupport.CanBase(world, turn.Id, host.Id).Allowed || DiplomacyModel.Relations(world, host.Id, turn.Id) < b.AiBaseRelations)
                continue;
            foreach (var threat in world.Countries)
            {
                var relations = threat.Id == host.Id ? 0 : DiplomacyModel.Relations(world, threat.Id, host.Id);
                if (relations < b.AiBaseThreat && relations < best.Relations && threat.Id != turn.Id && WarModel.Touch(world, host.Id, threat.Id))
                    best = (host.Id, threat.Id, relations);
            }
        }
        if (best.Host is not { } ally || !WarSupport.OpenBase(world, turn.Id, ally, player: false))
            return;
        turn.Record("war", $"Открывает военную базу на земле страны «{world[ally].Name}».",
            $"союзнику угрожает сосед «{world[best.Threat!].Name}»: отношения {Fmt.Signed(best.Relations, 0)}");
    }
}
