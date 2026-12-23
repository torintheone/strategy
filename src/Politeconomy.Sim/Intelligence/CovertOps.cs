using Politeconomy.Sim.Data;
using Politeconomy.Sim.Diplomacy;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Science;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Intelligence;

/// <summary>Вариант операции: технология, партия, страна, министр или объект; Success — вероятность удачи с ним (0–1).</summary>
public sealed record OperationChoice(string Id, string Name, double Success);

/// <summary>
/// Тайные операции против других стран: что можно начать, из чего выбрать, вероятности удачи и раскрытия, начало. Чем они
/// кончаются — <see cref="CovertEffects"/>, как их ведёт ИИ — <see cref="CovertAi"/>. MODEL.md, «Тайные операции».
/// </summary>
public static class CovertOps
{
    public const string StealTech = "steal_tech", Disinformation = "disinformation", Election = "election", Protests = "protests",
        Bribe = "bribe", Sabotage = "sabotage", Coup = "coup";
    public static readonly IReadOnlyList<string> Kinds = [StealTech, Disinformation, Election, Protests, Bribe, Sabotage, Coup];
    /// <summary>Объекты саботажа, кроме видов инфраструктуры: электростанции и стройки.</summary>
    public const string PowerPlants = "power", Projects = "projects";
    const int MaxChoices = 12;

    public static bool IsCovert(IntelOperation o) => Kinds.Contains(o.Kind);

    /// <summary>Сколько тайных операций служба тянет сразу.</summary>
    public static int Slots(World world, CountryIntelligence c) => 1 + world.Data.CovertBalance.SlotService.Count(s => c.Service >= s);

    public static int Running(CountryIntelligence c) => c.Operations.Count(IsCovert);

    /// <summary>Подкупленный нами министр этой страны, если он ещё на посту.</summary>
    public static Mole? MoleIn(CountryIntelligence c, string target) => c.Moles.GetValueOrDefault(target);

    /// <summary>Вероятность, что операцию раскроют (тогда она сорвана).</summary>
    public static double ExposeRisk(World world, string country, string target, OperationRecord op) =>
        Math.Min(world.Data.CovertBalance.ExposeMax, IntelligenceOps.ExposeRisk(world, country, target) * op.Risk);

    /// <summary>Цена операции, долларов.</summary>
    public static double CostUsd(World world, string country, OperationRecord op) => world.Economy is { } e ? op.Cost / 100 * e[country].GdpUsd : 0;

    /// <summary>Повод к войне: страна attacker недавно поймала диверсантов страны defender.</summary>
    public static bool HasPretext(World world, string attacker, string defender) =>
        world.Intelligence?.Pretexts.Any(p => p.Victim == attacker && p.Culprit == defender && p.Until > world.Date) == true;

    static double Success(World world, string country, string target, OperationRecord op, double shift = 0)
    {
        var b = world.Data.CovertBalance;
        var c = world.Intelligence![country];
        return Math.Clamp(op.Success + b.SuccessNetwork * (c.Network(target) - op.Network) / 100 + (MoleIn(c, target) != null ? b.MoleHelp : 0) + shift, 0.02, b.SuccessMax);
    }

    /// <summary>
    /// Из чего выбирать, лучшее — первым: технологии (приоритет учёных, потом самые дорогие), партии (ближе к нашей по
    /// взглядам), третьи страны (кто ближе к цели), министры (кого легче подкупить), объекты. У протестов и переворота —
    /// один вариант без выбора. Пустой список — операция сейчас невозможна.
    /// </summary>
    public static IReadOnlyList<OperationChoice> Choices(World world, string country, string target, OperationRecord op) => op.Id switch
    {
        StealTech => Technologies(world, country, target, op),
        Disinformation => Rivals(world, country, target, op),
        Election => Parties(world, country, target, op),
        Bribe => Ministers(world, country, target, op),
        Sabotage => Objects(world, country, target, op),
        Coup => world[target].Regime == Regime.Democracy ? [] : [new OperationChoice("", "", CoupSuccess(world, country, target, op))],
        _ => [new OperationChoice("", "", Success(world, country, target, op))],
    };

    static List<OperationChoice> Technologies(World world, string country, string target, OperationRecord op)
    {
        if (world.Science is not { } s || !s.Countries.TryGetValue(country, out var mine) || !s.Countries.TryGetValue(target, out var theirs))
            return [];
        var success = Success(world, country, target, op);
        return world.Data.Science.Technologies
            .Where(t => theirs.Researched.Contains(t.Id) && ScienceModel.Available(world.Data, mine, t))
            .Select(t => (Tech: t, Cost: ScienceModel.Cost(world, world[country], t)))
            .Where(x => mine.Progress.GetValueOrDefault(x.Tech.Id) < world.Data.CovertBalance.TechMax * x.Cost)
            .OrderByDescending(x => x.Tech.Id == mine.Priority).ThenByDescending(x => x.Cost).ThenBy(x => x.Tech.Id, StringComparer.Ordinal)
            .Take(MaxChoices).Select(x => new OperationChoice(x.Tech.Id, x.Tech.Name, success)).ToList();
    }

    static List<OperationChoice> Rivals(World world, string country, string target, OperationRecord op)
    {
        var success = Success(world, country, target, op);
        return world.Countries.Where(c => c.Id != country && c.Id != target)
            .Select(c => (c.Id, c.Name, Relations: DiplomacyModel.Relations(world, target, c.Id), Power: c.Stats.GetValueOrDefault("power_index")?.Value ?? 0))
            .Where(x => x.Relations > 0)
            .OrderByDescending(x => x.Relations + x.Power).ThenBy(x => x.Id, StringComparer.Ordinal)
            .Take(MaxChoices).Select(x => new OperationChoice(x.Id, x.Name, success)).ToList();
    }

    /// <summary>Ближайшие выборы цели, до которых операция успеет (не раньше чем через два месяца), или null.</summary>
    static DateOnly? NextElection(World world, string target) =>
        world.Politics?.Countries.GetValueOrDefault(target) is { Parties.Count: >= 2 } p && CampaignModel.Next(p) is { } date
        && date >= world.Date.AddMonths(2) && date <= world.Date.AddMonths(world.Data.CovertBalance.ElectionMonths) ? date : null;

    static List<OperationChoice> Parties(World world, string country, string target, OperationRecord op)
    {
        if (NextElection(world, target) == null)
            return [];
        var success = Success(world, country, target, op);
        var views = PoliticsModel.HeadParty(world, country)?.Position ?? world.Government?.Countries.GetValueOrDefault(country)?.Leader.Views ?? new double[3];
        return world.Politics![target].Parties
            .OrderBy(x => PoliticalViews.Distance(views, x.Position, world.Data.PoliticsBalance.Salience)).ThenBy(x => x.Id, StringComparer.Ordinal)
            .Take(MaxChoices).Select(x => new OperationChoice(x.Id, $"{x.Name} ({Fmt.Number(x.Poll * 100, 0)}%{(x.Ruling ? ", у власти" : "")})", success)).ToList();
    }

    static List<OperationChoice> Ministers(World world, string country, string target, OperationRecord op)
    {
        if (world.Government?.Countries.GetValueOrDefault(target) is not { } g || MoleIn(world.Intelligence![country], target) != null)
            return [];
        var b = world.Data.CovertBalance;
        return world.Data.Government.Posts.Where(p => p.Id != IntelligenceModel.DirectorPost && g.Minister(p.Id) != null)
            .Select(p => (Post: p, Minister: g.Minister(p.Id)!))
            .Select(x => new OperationChoice(x.Post.Id, $"{x.Post.Short}: {x.Minister.Name}",
                Success(world, country, target, op, b.BribeCorruption * (x.Minister.Corruption - 50) / 100 - b.BribeLoyalty * (x.Minister.Loyalty - 50) / 100)))
            .OrderByDescending(x => x.Success).ThenBy(x => x.Id, StringComparer.Ordinal).Take(MaxChoices).ToList();
    }

    static List<OperationChoice> Objects(World world, string country, string target, OperationRecord op)
    {
        var success = Success(world, country, target, op);
        var list = new List<OperationChoice>();
        if (world.Energy?.Countries.ContainsKey(target) == true)
            list.Add(new OperationChoice(PowerPlants, "Электростанции", success));
        if (world.Infrastructure?.Countries.GetValueOrDefault(target) is not { } infra)
            return list;
        if (infra.Projects.Any(p => !p.Done))
            list.Add(new OperationChoice(Projects, "Стройки", success));
        var types = world.Data.Infrastructure.Types;
        for (var t = 0; t < types.Count && t < infra.Capacity.Length; t++)
            if (infra.Capacity[t] > 0)
                list.Add(new OperationChoice(types[t].Id, types[t].Name, success));
        return list;
    }

    /// <summary>Переворот тем вероятнее, чем слабее легитимность власти и лояльность армии.</summary>
    static double CoupSuccess(World world, string country, string target, OperationRecord op)
    {
        var b = world.Data.CovertBalance;
        var legitimacy = world[target].Stats.GetValueOrDefault("legitimacy")?.Value ?? 50;
        var army = world.Politics?.Countries.GetValueOrDefault(target)?.Security.ArmyLoyalty ?? 50;
        return Math.Max(b.CoupMin, Success(world, country, target, op, b.CoupFrailty * (100 - legitimacy - army) / 100));
    }

    /// <summary>Почему выбирать не из чего.</summary>
    static string Nothing(World world, string target, OperationRecord op) => op.Id switch
    {
        StealTech => "У этой страны нет технологий, которые мы могли бы изучать сейчас.",
        Disinformation => "Ссорить не с кем: у этой страны ни с кем нет хороших отношений.",
        Election => $"Нужны выборы не раньше чем через два месяца и не позже чем через {Fmt.Plural(world.Data.CovertBalance.ElectionMonths, "месяц", "месяца", "месяцев")}.",
        Bribe => "Там уже есть министр, который работает на нас.",
        Coup => $"{world[target].Name} — демократия: переворот там не устроить.",
        _ => "Сейчас это невозможно.",
    };

    /// <summary>Можно ли начать операцию и почему нет. Правила одни для игрока и ИИ; переворотов в стране игрока ИИ не готовит.</summary>
    public static (bool Allowed, string Reason) CanStart(World world, string country, string target, OperationRecord op)
    {
        if (world.Intelligence?.Countries.GetValueOrDefault(country) is not { } c || target == country || world.ById(target) is null)
            return (false, "Операции ведут в других странах.");
        if (c.Operations.Any(o => o.Kind == op.Id && o.Target == target))
            return (false, "Операция уже идёт.");
        if (c.Network(target) < op.Network)
            return (false, $"Нужна сеть не меньше {Fmt.Number(op.Network, 0)}.");
        if (op.Id == Coup && target == world.PlayerCountry)
            return (false, "Это страна игрока.");
        if (Running(c) >= Slots(world, c))
            return (false, $"Служба ведёт {Fmt.Plural(Running(c), "операцию", "операции", "операций")} — больше ей пока не потянуть.");
        if (c.Cooldowns.TryGetValue($"{op.Id}:{target}", out var until) && until > world.Date)
            return (false, $"Такую операцию здесь недавно проводили. Снова — после {Fmt.Date(until)}.");
        return Choices(world, country, target, op).Count == 0 ? (false, Nothing(world, target, op)) : (true, "");
    }

    /// <summary>Начать операцию: choice — что выбрано (пусто — лучший вариант). Цена сразу уходит в долг.</summary>
    public static bool Start(World world, string country, string target, string kind, string? choice = null)
    {
        if (world.Data.Operations.Operation(kind) is not { } op || !CanStart(world, country, target, op).Allowed)
            return false;
        var choices = Choices(world, country, target, op);
        var chosen = string.IsNullOrEmpty(choice) ? choices[0] : choices.FirstOrDefault(x => x.Id == choice);
        if (chosen == null)
            return false;
        var until = world.Date.AddMonths(op.Months);
        // Помощь партии должна успеть до выборов.
        if (kind == Election && NextElection(world, target) is { } election && until > election.AddMonths(-1))
            until = election.AddMonths(-1);
        world.Intelligence![country].Operations.Add(new IntelOperation
        {
            Kind = kind, Target = target, Choice = chosen.Id, ChoiceName = chosen.Name, Since = world.Date, Until = until,
            Person = kind == Bribe ? world.Government![target].Ministers[chosen.Id].Id : 0,
        });
        if (world.Economy is { } e)
            e[country].Debt += op.Cost / 100 * e[country].NominalGdp;
        return true;
    }

    /// <summary>Начать операцию (игрок).</summary>
    public static bool StartByPlayer(World world, string country, string target, string kind, string? choice = null) =>
        world.PlayerCountry == country && Start(world, country, target, kind, choice);

    /// <summary>Свернуть операцию (игрок): агенты уходят без следа, деньги не возвращаются.</summary>
    public static bool Cancel(World world, string country, string target, string kind) =>
        world.PlayerCountry == country && Kinds.Contains(kind)
        && world.Intelligence?.Countries.GetValueOrDefault(country)?.Operations.RemoveAll(o => o.Kind == kind && o.Target == target) > 0;
}
