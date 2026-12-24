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
    /// <summary>Командующий армией и кандидаты на его пост (если игрок решил его сменить); можно ли сменить и наградить сейчас.</summary>
    public CommanderSnapshot? Commander { get; init; }
    public IReadOnlyList<CommanderSnapshot> Candidates { get; init; } = [];
    public bool CanReplace { get; init; }
    public bool CanReward { get; init; }
    /// <summary>Чужие войны (мы в них не участвуем) с нашей помощью и тем, что можно начать.</summary>
    public IReadOnlyList<ForeignWarSnapshot> ForeignWars { get; init; } = [];
    /// <summary>Соседи (наши земли соприкасаются): можно ли провести учения у их границы.</summary>
    public IReadOnlyList<ExerciseOptionSnapshot> Neighbors { get; init; } = [];
    /// <summary>Учения, которые идут сейчас.</summary>
    public string? ExerciseTarget { get; init; }
    public DateOnly? ExerciseUntil { get; init; }
    /// <summary>Союзники, где можно открыть базу, и наши открытые базы.</summary>
    public IReadOnlyList<BaseOptionSnapshot> Bases { get; init; } = [];
    /// <summary>Чужие учения у нашей границы: кто и до какой даты.</summary>
    public IReadOnlyList<ForeignExerciseSnapshot> Threats { get; init; } = [];
    /// <summary>Чужие базы на нашей земле и у соседей.</summary>
    public IReadOnlyList<ForeignBaseSnapshot> ForeignBases { get; init; } = [];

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
        var exercise = WarSupport.ActiveExercise(world, me);
        var neighbors = NeighborsOf(world, me);
        return new WarRoomSnapshot(me, wars.Count > 0, a.Soldiers, a.Base, level, a.Mobilization != null, a.Base * WarCommand.Target(data, level),
            share, Math.Min(0.5, c.Output * share) * 100, c.Mood * share * 100, a.Fled, a.Exhaustion, a.Morale,
            world.ById(me)?.Stats.GetValueOrDefault("military_strength")?.Value ?? 0,
            WarCommand.IsMartial(world, me), laws?.BillFor(WarCommand.MartialLaw) != null, reason, wars)
        {
            Commander = a.Commander is { } commander ? CommanderSnapshot.Capture(world, commander) : null,
            Candidates = a.Candidates.Select(x => CommanderSnapshot.Capture(world, x)).ToList(),
            CanReplace = CommanderModel.CanReplace(world, me),
            CanReward = CommanderModel.CanReward(world, me),
            ForeignWars = w.Wars.Where(x => !x.Involves(me)).OrderBy(x => x.Id).Select(x => ForeignWarSnapshot.Capture(world, x, me)).ToList(),
            Neighbors = neighbors,
            ExerciseTarget = exercise?.Target,
            ExerciseUntil = exercise?.Until,
            Bases = BasesOf(world, me),
            Threats = w.Exercises.Where(x => x.Target == me && x.Until > world.Date).Select(x => new ForeignExerciseSnapshot(x.Country, x.Until)).ToList(),
            ForeignBases = w.Bases.Where(x => x.Country != me && (x.Host == me || neighbors.Any(n => n.Id == x.Host)))
                .Select(x => new ForeignBaseSnapshot(x.Country, x.Host, x.Since)).ToList(),
        };
    }

    /// <summary>Страны, с чьими землями соприкасаются наши (по суше или через пролив), по названию.</summary>
    static List<ExerciseOptionSnapshot> NeighborsOf(World world, string me)
    {
        var map = world.War!.Map;
        var touching = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var r in world.Regions)
            if (r.Controller == me)
                foreach (var (n, _) in map.Neighbors(r.Id))
                    if (world.RegionById(n)?.Controller is { } other && other != me)
                        touching.Add(other);
        return touching.Select(id =>
        {
            var (allowed, why) = WarSupport.CanExercise(world, me, id);
            return new ExerciseOptionSnapshot(id, allowed, why, Diplomacy.DiplomacyModel.Relations(world, me, id));
        }).OrderBy(x => world[x.Id].Name, StringComparer.Ordinal).ToList();
    }

    /// <summary>Наши базы и союзники, у которых базы ещё нет.</summary>
    static List<BaseOptionSnapshot> BasesOf(World world, string me)
    {
        var list = new List<BaseOptionSnapshot>();
        foreach (var country in world.Countries)
        {
            if (country.Id == me)
                continue;
            var open = WarSupport.HasBase(world, me, country.Id);
            if (!open && !Diplomacy.DiplomacyModel.Allies(world, me, country.Id))
                continue;
            var (allowed, why) = open ? (false, "") : WarSupport.CanBase(world, me, country.Id);
            list.Add(new BaseOptionSnapshot(country.Id, open, allowed, why, Diplomacy.DiplomacyModel.Relations(world, country.Id, me)));
        }
        return list.OrderByDescending(x => x.Open).ThenBy(x => world[x.Host].Name, StringComparer.Ordinal).ToList();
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

/// <summary>Командующий: номер (для портрета), имя, пол, возраст, качества, опасность (0–1), взятые и потерянные регионы, с какого дня.</summary>
public sealed record CommanderSnapshot(int Id, string Name, bool Female, int Age, double Talent, double Loyalty, double Fame, double Ambition,
    double Danger, int Captured, int Lost, DateOnly Since)
{
    public static CommanderSnapshot Capture(World world, Commander c) =>
        new(c.Person.Id, c.Person.Name, c.Person.Female, c.Person.Age(world.Date), c.Talent, c.Loyalty, c.Fame, c.Ambition,
            CommanderModel.Danger(world.Data, c), c.Captured, c.Lost, c.Person.Since);
}

/// <summary>
/// Чужая война: главные стороны, соотношение сил (нападающие / обороняющиеся), кому мы помогаем и чем, что можно начать
/// (по каждой стороне и виду помощи — можно ли и почему нет).
/// </summary>
public sealed record ForeignWarSnapshot(int Id, string Attacker, string Defender, DateOnly Start, double Ratio, string? Recipient,
    IReadOnlyList<string> Aid, IReadOnlyList<AidOptionSnapshot> Options)
{
    public static ForeignWarSnapshot Capture(World world, War war, string me)
    {
        var ours = world.War!.Aid.Where(a => a.Donor == me && a.War == war.Id).ToList();
        var options = new List<AidOptionSnapshot>();
        foreach (var recipient in new[] { war.Attacker, war.Defender })
            foreach (var kind in WarSupport.Kinds)
            {
                var (allowed, why) = WarSupport.CanAid(world, me, war, recipient, kind);
                options.Add(new AidOptionSnapshot(recipient, kind, allowed, why));
            }
        return new ForeignWarSnapshot(war.Id, war.Attacker, war.Defender, war.Start,
            WarModel.SideStrength(world, war, 1) / Math.Max(1e-9, WarModel.SideStrength(world, war, 2)),
            ours.FirstOrDefault()?.Recipient, ours.Select(a => a.Kind).ToList(), options);
    }
}

/// <summary>Вид помощи стороне recipient: можно ли начать и почему нет.</summary>
public sealed record AidOptionSnapshot(string Recipient, string Kind, bool Allowed, string Reason);

/// <summary>Чужие учения у нашей границы: страна и до какой даты.</summary>
public sealed record ForeignExerciseSnapshot(string Country, DateOnly Until);

/// <summary>Чужая база: чья, на чьей земле и с какой даты.</summary>
public sealed record ForeignBaseSnapshot(string Country, string Host, DateOnly Since);

/// <summary>Сосед: можно ли провести учения у его границы, почему нет, отношения с ним.</summary>
public sealed record ExerciseOptionSnapshot(string Id, bool Allowed, string Reason, double Relations);

/// <summary>База у союзника: открыта ли, можно ли открыть, почему нет, его отношение к нам.</summary>
public sealed record BaseOptionSnapshot(string Host, bool Open, bool Allowed, string Reason, double Relations);
