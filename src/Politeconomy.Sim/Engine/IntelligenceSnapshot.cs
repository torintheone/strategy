using Politeconomy.Sim.Intelligence;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Engine;

/// <summary>
/// Экран «Разведка» страны игрока: сила службы и контрразведки, директор, финансирование (уровень, % ВВП, долл. в год),
/// упор, приоритетные страны и сколько их можно, все страны (сеть, сбор сведений, досье), проверки министров,
/// раскрытые чужие агенты, тайные операции (сколько идёт и можно, какие) и поводы к войне. MODEL.md, «Разведка».
/// </summary>
public sealed record IntelligenceSnapshot(
    string Country,
    double Service,
    double Counter,
    DirectorSnapshot? Director,
    int Funding,
    double BudgetPct,
    double BudgetUsd,
    string Focus,
    int Slots,
    int Priorities,
    double ForeignAgents,
    IReadOnlyDictionary<string, IntelTargetSnapshot> Targets,
    IReadOnlyList<MinisterCheckSnapshot> Ministers,
    IReadOnlyList<CaughtSpies> Caught,
    int CovertRunning,
    int CovertSlots,
    IReadOnlyList<RunningOperationSnapshot> Operations,
    IReadOnlyList<WarPretext> Pretexts)
{
    public static IntelligenceSnapshot? Capture(World world)
    {
        if (world.PlayerCountry is not { } me || world.Intelligence?.Countries.GetValueOrDefault(me) is not { } c || world.ById(me) is not { } country)
            return null;
        var b = world.Data.IntelligenceBalance;
        var targets = new Dictionary<string, IntelTargetSnapshot>(StringComparer.Ordinal);
        foreach (var other in world.Countries)
        {
            if (other.Id == me)
                continue;
            var (can, why) = IntelligenceOps.CanCollect(world, me, other.Id);
            var size = c.Network(other.Id);
            var dossier = c.Dossiers.GetValueOrDefault(other.Id);
            targets[other.Id] = new IntelTargetSnapshot(other.Id, size, c.Targets.Contains(other.Id), can, why,
                IntelligenceOps.ExposeRisk(world, me, other.Id), IntelligenceOps.CollectMonths(world, size),
                c.Operations.FirstOrDefault(o => o.Kind == IntelligenceOps.Collect && o.Target == other.Id)?.Until,
                dossier, dossier != null && dossier.Date.AddMonths(b.DossierMonths) <= world.Date, Covert(world, me, other.Id, size), CovertOps.MoleIn(c, other.Id));
        }
        var g = world.Government?.Countries.GetValueOrDefault(me);
        var ministers = new List<MinisterCheckSnapshot>();
        foreach (var post in world.Data.Government.Posts)
        {
            if (post.Id == IntelligenceModel.DirectorPost || g?.Minister(post.Id) is not { } m)
                continue;
            var (can, why) = IntelligenceOps.CanVet(world, me, post.Id);
            var check = c.Checks.GetValueOrDefault(post.Id);
            ministers.Add(new MinisterCheckSnapshot(post.Id, m.Name, can, why,
                c.Operations.FirstOrDefault(o => o.Kind == IntelligenceOps.Vet && o.Target == post.Id)?.Until,
                check?.Person == m.Id ? check : null));
        }
        var director = g?.Minister(IntelligenceModel.DirectorPost);
        return new IntelligenceSnapshot(me, c.Service, c.Counter,
            director == null ? null : new DirectorSnapshot(director.Id, director.Name, director.Female, director.Age(world.Date), director.Competence, director.Loyalty,
                Portraits.PortraitModel.Role(country.System, IntelligenceModel.DirectorPost)),
            c.Funding, b.BudgetShare * b.Funding[c.Funding], IntelligenceModel.Budget(world, country, c), c.Focus, IntelligenceModel.Slots(world, c), c.Targets.Count,
            IntelligenceModel.ForeignAgents(world, me), targets, ministers, c.Caught.AsEnumerable().Reverse().Take(12).ToList(),
            CovertOps.Running(c), CovertOps.Slots(world, c),
            c.Operations.Where(CovertOps.IsCovert).Select(o => new RunningOperationSnapshot(o.Kind, o.Target, o.ChoiceName, o.Until)).ToList(),
            world.Intelligence.Pretexts.Where(p => p.Victim == me || p.Culprit == me).ToList());
    }

    /// <summary>Тайные операции в стране; пустой список — сеть мала даже для самой простой (экран показывает, какая нужна).</summary>
    static IReadOnlyList<OperationSnapshot> Covert(World world, string me, string target, double network)
    {
        var operations = world.Data.Operations.Operations;
        if (network < operations.Min(o => o.Network))
            return [];
        return operations.Select(op =>
        {
            var (can, why) = CovertOps.CanStart(world, me, target, op);
            return new OperationSnapshot(op.Id, can, why, CovertOps.ExposeRisk(world, me, target, op), CovertOps.CostUsd(world, me, op),
                can ? CovertOps.Choices(world, me, target, op) : []);
        }).ToList();
    }
}

public sealed record DirectorSnapshot(int Id, string Name, bool Female, int Age, double Competence, double Loyalty, string Role);

/// <summary>
/// Страна для нашей разведки: сеть (0–100), в приоритете ли, можно ли собрать сведения и почему нет, вероятность раскрытия,
/// сколько месяцев займёт сбор, когда кончится идущий, последнее досье (не меняется после записи) и устарело ли оно.
/// </summary>
public sealed record IntelTargetSnapshot(string Id, double Network, bool Priority, bool CanCollect, string Reason, double Risk, int Months,
    DateOnly? CollectUntil, Dossier? Dossier, bool Stale, IReadOnlyList<OperationSnapshot> Covert, Mole? Mole);

/// <summary>Тайная операция в этой стране: можно ли начать и почему нет, вероятность раскрытия, цена, из чего выбирать (с вероятностью удачи).</summary>
public sealed record OperationSnapshot(string Id, bool Can, string Reason, double Risk, double CostUsd, IReadOnlyList<OperationChoice> Choices);

/// <summary>Идущая тайная операция: вид, страна, что выбрано, когда кончится.</summary>
public sealed record RunningOperationSnapshot(string Kind, string Target, string Choice, DateOnly Until);

/// <summary>Министр для проверки: пост, имя, можно ли проверить и почему нет, когда кончится идущая проверка, итог последней (этого же человека).</summary>
public sealed record MinisterCheckSnapshot(string Post, string Name, bool CanCheck, string Reason, DateOnly? Until, MinisterCheck? Check);
