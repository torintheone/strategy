using Politeconomy.Sim.Military;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Engine;

/// <summary>
/// Экран «Война» страны игрока: армия (солдаты, мирная численность, мобилизация и её цена), усталость, боевой дух,
/// военное положение; войны игрока с направлениями, приказами, главным ударом и регионами фронта. MODEL.md, «Решения на войне».
/// </summary>
public sealed record WarRoomSnapshot(
    string Country,
    bool AtWar,
    double Soldiers,
    double Base,
    int Mobilization,
    bool MobilizationChosen,
    double MobilizationTarget,
    double MobilizedShare,
    double OutputLoss,
    double MoodLoss,
    double Fled,
    double Exhaustion,
    double Morale,
    double Strength,
    bool Martial,
    bool MartialBill,
    string MartialReason,
    IReadOnlyList<WarFrontSnapshot> Wars)
{
    public static WarRoomSnapshot? Capture(World world)
    {
        if (world.War is not { } w || world.PlayerCountry is not { } me || !w.Armies.TryGetValue(me, out var a))
            return null;
        var data = world.Data;
        var c = data.WarCommandBalance;
        var level = WarCommand.Mobilization(world, me);
        var share = WarCommand.MobilizedShare(world, me);
        var laws = world.Laws?.Countries.GetValueOrDefault(me);
        var law = data.Laws.Laws.FirstOrDefault(l => l.Id == WarCommand.MartialLaw);
        var reason = law == null ? "" : Laws.LawActions.CanPropose(world, me, law, WarCommand.Martial).Reason;
        var wars = w.Wars.Where(x => x.Involves(me)).OrderBy(x => x.IsMain(me) ? 0 : 1).ThenBy(x => x.Id)
            .Select(x => WarFrontSnapshot.Capture(world, x, me)).ToList();
        return new WarRoomSnapshot(me, wars.Count > 0, a.Soldiers, a.Base, level, a.Mobilization != null, a.Base * WarCommand.Target(data, level),
            share, Math.Min(0.5, c.Output * share) * 100, c.Mood * share * 100, a.Fled, a.Exhaustion, a.Morale,
            world.ById(me)?.Stats.GetValueOrDefault("military_strength")?.Value ?? 0,
            WarCommand.IsMartial(world, me), laws?.BillFor(WarCommand.MartialLaw) != null, reason, wars);
    }
}

/// <summary>
/// Война игрока: главный противник, наша сторона (1 — нападаем, 2 — обороняемся), союзники и противники, силы сторон,
/// потери, усталость главных сторон, направления, главный удар, регионы фронта (наши цели и наши регионы под угрозой).
/// </summary>
public sealed record WarFrontSnapshot(
    int Id,
    string Enemy,
    int Side,
    IReadOnlyList<string> Allies,
    IReadOnlyList<string> Enemies,
    DateOnly Start,
    double Ours,
    double Theirs,
    double OurLosses,
    double TheirLosses,
    double OurExhaustion,
    double TheirExhaustion,
    IReadOnlyList<DirectionSnapshot> Directions,
    string? Strike,
    IReadOnlyList<FrontRegionSnapshot> Targets,
    IReadOnlyList<FrontRegionSnapshot> Threatened,
    IReadOnlyList<string> Goal)
{
    public static WarFrontSnapshot Capture(World world, War war, string me)
    {
        var side = war.Side(me);
        var enemy = side == 1 ? war.Defender : war.Attacker;
        var w = world.War!;
        FrontRegionSnapshot Region(Region r) => new(r.Id, WarModel.RegionName(world, r.Id), r.Controller, r.Owner, war.Front.GetValueOrDefault(r.Id));
        var targets = WarCommand.FrontOf(world, war, side).Select(Region).OrderByDescending(r => r.Progress).ThenBy(r => r.Id, StringComparer.Ordinal).ToList();
        var threatened = WarCommand.FrontOf(world, war, 3 - side).Select(Region).OrderByDescending(r => r.Progress).ThenBy(r => r.Id, StringComparer.Ordinal).ToList();
        var directions = targets.GroupBy(r => r.Controller).OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new DirectionSnapshot(g.Key, war.Orders.GetValueOrDefault(me + ":" + g.Key) ?? WarCommand.Stance(war, side, g.Key), g.Count(),
                g.Max(r => r.Progress),
                threatened.Where(t => world.War!.Map.Neighbors(t.Id).Any(n => world.RegionById(n.Id)?.Controller == g.Key)).Select(t => t.Progress).DefaultIfEmpty(0).Max()))
            .ToList();
        var (us, them) = side == 1 ? (war.Attackers, war.Defenders) : (war.Defenders, war.Attackers);
        return new WarFrontSnapshot(war.Id, enemy, side, us.Where(x => x != me).ToList(), them.ToList(), war.Start,
            WarModel.SideStrength(world, war, side), WarModel.SideStrength(world, war, 3 - side),
            side == 1 ? war.AttackerLosses : war.DefenderLosses, side == 1 ? war.DefenderLosses : war.AttackerLosses,
            w.Armies[me].Exhaustion, w.Armies[enemy].Exhaustion, directions, war.Strike.GetValueOrDefault(me) ?? WarCommand.StrikeOf(war, side),
            targets, threatened, war.Goal.ToList());
    }
}

/// <summary>Направление: страна противника, наш приказ, сколько её регионов на фронте, наше лучшее продвижение там и её — на нас.</summary>
public sealed record DirectionSnapshot(string Enemy, string Stance, int Regions, double Advance, double Pressure);

/// <summary>Регион фронта: кто держит, кому принадлежит, продвижение наступающих к его взятию (0–100).</summary>
public sealed record FrontRegionSnapshot(string Id, string Name, string Controller, string Owner, double Progress);
