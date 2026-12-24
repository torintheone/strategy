using Politeconomy.Sim.Data;
using Politeconomy.Sim.Diplomacy;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Intelligence;

/// <summary>
/// Тайные операции ИИ, в том числе против игрока. Раз в месяц правительство решает, начать ли операцию: тем вероятнее, чем
/// важнее для него сила и чем сильнее служба. Выбирает из стран, где есть нужная сеть и отношения ниже порога операции; чем
/// хуже отношения, тем вероятнее. Против союзников операций нет. Броски — от генератора разведки. MODEL.md, «Тайные операции».
/// </summary>
public static class CovertAi
{
    public static void Consider(World world, string country)
    {
        var b = world.Data.CovertBalance;
        var c = world.Intelligence![country];
        if (CovertOps.Running(c) >= Math.Min(b.AiMax, CovertOps.Slots(world, c)))
            return;
        var power = world.Ai?.Countries.GetValueOrDefault(country)?.Priorities.ElementAtOrDefault(Ai.AiModel.Power) ?? 0;
        var r = IntelligenceModel.Rng(world, country, "", "covert");
        if (!r.Chance(Math.Min(1, b.AiRate * power * c.Service / 50)))
            return;
        var democracy = world[country].Regime == Regime.Democracy;
        var options = new List<(string Target, OperationRecord Op, double Weight)>();
        foreach (var (target, size) in c.Networks)
        {
            var relations = DiplomacyModel.Relations(world, country, target);
            foreach (var op in world.Data.Operations.Operations)
                if (size >= op.Network && relations < op.AiRelations && (op.AiDemocracy || !democracy) && op.AiWeight > 0
                    && !DiplomacyModel.Allies(world, country, target) && CovertOps.CanStart(world, country, target, op).Allowed)
                    options.Add((target, op, op.AiWeight * (1 + (op.AiRelations - relations) / 25)));
        }
        if (options.Count == 0)
            return;
        var pick = r.NextDouble() * options.Sum(o => o.Weight);
        var chosen = options[^1];
        foreach (var o in options)
        {
            pick -= o.Weight;
            if (pick >= 0)
                continue;
            chosen = o;
            break;
        }
        // Первый вариант — лучший; саботаж и ссоры бьют не всегда по одному и тому же.
        var choices = CovertOps.Choices(world, country, chosen.Target, chosen.Op);
        var choice = chosen.Op.Id is CovertOps.Sabotage or CovertOps.Disinformation ? choices[r.Next(0, Math.Min(5, choices.Count))] : choices[0];
        CovertOps.Start(world, country, chosen.Target, chosen.Op.Id, choice.Id);
    }
}
