using Politeconomy.Sim.Diplomacy;
using Politeconomy.Sim.Military;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Ai;

/// <summary>
/// Война в решениях ИИ: раз в WarMonths страна, которая ни с кем не воюет и не устала, смотрит на тех, с кем у неё спор
/// за регионы (ещё не взятые) или заклятая вражда (отношения ниже Hostile), и с кем её земли соприкасаются. Нападает, если
/// цель не ядерная держава, перемирие длится дольше CeasefireMonths, перевес сил — с учётом союзников цели и её сильных
/// друзей (Deterrence силы соседей и хозяев баз, DeterrenceFar силы далёких) — не меньше WarRatio (демократия — DemocracyRatio и только за спорные регионы), польза
/// (сила × перевес − потери торговли − риск) положительная, — и то с вероятностью WarChance. MODEL.md, «ИИ стран».
/// </summary>
public static class AiWar
{
    public static void Consider(AiTurn turn)
    {
        var world = turn.World;
        var b = world.Data.WarBalance;
        var id = turn.Id;
        if (world.War is null || WarModel.AtWar(world, id) || !turn.Ai.Ready("war", world.Date, b.WarMonths))
            return;
        turn.Ai.Last["war"] = world.Date;
        if (world.War.Armies[id].Exhaustion > 20)
            return;
        var best = (Target: (string?)null, Utility: 0.0, Why: "");
        foreach (var target in Candidates(world, id))
        {
            if (Weigh(world, turn.Country, turn.Ai, target) is not { Attacks: true } plan || plan.Utility <= best.Utility)
                continue;
            var regions = WarModel.Claims(world, id, target).Select(r => WarModel.RegionName(world, r)).ToList();
            best = (target, plan.Utility, $"перевес сил {Fmt.Number(plan.Ratio, 1)} : 1 с учётом союзников и друзей цели" +
                                          (plan.Claim ? $"; спорные регионы: {string.Join(", ", regions)}" : $"; заклятый враг: отношения {Fmt.Signed(DiplomacyModel.Relations(world, id, target), 0)}") +
                                          $"; польза {Fmt.Number(plan.Utility, 2)} (приоритеты: {AiModel.Describe(turn.Ai)})");
        }
        if (best.Target is not { } chosen || !Politics.PoliticsModel.Rng(world).Chance(b.WarChance))
            return;
        if (WarModel.Declare(world, id, chosen) is not { } war)
            return;
        turn.Done("war");
        turn.Record("war", $"Начинает войну против страны «{world[chosen].Name}»" +
                           (war.Defenders.Count > 1 ? $"; за неё вступились: {string.Join(", ", war.Defenders.Skip(1).Select(d => world[d].Name))}." : "."), best.Why);
    }

    /// <summary>На кого страна смотрит как на цель: у кого её спорные регионы и заклятые враги, по порядку кодов.</summary>
    public static IEnumerable<string> Candidates(World world, string id)
    {
        var claimed = world.Data.Military.Claims.Where(c => c.Claimant == id).SelectMany(c => c.Regions)
            .Select(r => world.RegionById(r)?.Controller).Where(c => c != null && c != id).Cast<string>();
        var hostile = world.Countries.Where(c => c.Id != id && DiplomacyModel.Relations(world, id, c.Id) < world.Data.WarBalance.Hostile).Select(c => c.Id);
        return claimed.Concat(hostile).Distinct().OrderBy(x => x, StringComparer.Ordinal);
    }

    /// <summary>Расчёт войны: перевес сил и сколько его нужно, польза, есть ли спорные регионы, нападёт ли (если выпадет случай).</summary>
    public sealed record WarPlan(double Ratio, double Need, double Utility, bool Claim)
    {
        public bool Attacks => Ratio >= Need && Utility > 0.1;
    }

    /// <summary>
    /// Взвесить войну против target — так решает ИИ, и это же узнаёт чужая разведка. null — напасть нельзя (ядерная держава,
    /// нет общей границы, недавнее перемирие, мирный договор) или демократии незачем.
    /// </summary>
    public static WarPlan? Weigh(World world, Country country, CountryAi ai, string target)
    {
        var b = world.Data.WarBalance;
        var id = country.Id;
        if (world.Data.Diplomacy.Nuclear.Contains(target) || world.ById(target) is null || !WarModel.CanDeclare(world, id, target).Allowed)
            return null;
        if (WarModel.CeasefireBetween(world, id, target) is { } truce && truce.Since.AddMonths(b.CeasefireMonths) > world.Date)
            return null;
        if (PeaceModel.TreatyBetween(world, id, target) != null)
            return null;
        var claim = WarModel.Claims(world, id, target).Any();
        if (country.Regime == Regime.Democracy && !claim)
            return null;
        var ours = WarModel.Strength(world, id) * b.CommitMain;
        var defenders = WarModel.Defenders(world, id, target);
        var theirs = defenders.Sum(d => WarModel.Strength(world, d) * (d == target ? b.CommitMain : b.CommitAlly));
        // Друзья цели, которые могут прийти на помощь (соседи цели или наши, гарнизон базы у цели), сдерживают сильно,
        // далёкие — слабо: сочувствие с другого конца света войну не останавливает.
        var near = WarModel.Neighbors(world, target);
        near.UnionWith(WarModel.Neighbors(world, id));
        theirs += world.Countries.Where(f => f.Id != id && !defenders.Contains(f.Id) && !DiplomacyModel.Allies(world, f.Id, id)
                                             && DiplomacyModel.Relations(world, target, f.Id) > 40)
            .Sum(f => WarModel.Strength(world, f.Id) * (near.Contains(f.Id) || WarSupport.HasBase(world, f.Id, target) ? b.Deterrence : b.DeterrenceFar));
        var need = country.Regime == Regime.Democracy ? b.DemocracyRatio : b.WarRatio;
        var ratio = theirs > 0 ? ours / theirs : 99;
        var trade = DiplomacyModel.TradeShare(world, id, target) * 10;
        var utility = ai.Power * (claim ? 1 : 0.5) * Math.Min(2, ratio / need) - ai.Growth * trade - ai.Stability * 0.3;
        return new WarPlan(ratio, need, utility, claim);
    }
}
