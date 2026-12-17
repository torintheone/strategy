using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Agenda;

/// <summary>
/// Повестка (MODEL.md, «Повестка и подсказки министров»): у страны игрока всегда 2–3 задачи от министров и своей
/// партии — сдвинуть показатель к цели за срок. Раз в месяц задачи проверяются: выполнена — награда (популярность
/// главы, одобрение групп, лояльность министра), срок вышел — небольшой штраф; освободилось место — приходит новая.
/// Подсказки министров (<see cref="MinisterHints"/>) — короткие строки о том, что заметно сдвинулось.
/// Только для игрока: ИИ повестки нет.
/// </summary>
public static class AgendaModel
{
    public static IReadOnlyList<ISimSystem> Systems() => [new Systems.AgendaSystem()];

    public static void Setup(World world) => world.Agenda = WorldAgenda.Create(world.Seed ^ 0xA6E7DA5EEDUL);

    /// <summary>Старые сохранения: повестки ещё не было.</summary>
    public static void Ensure(World world) => world.Agenda ??= WorldAgenda.Create(world.Seed ^ 0xA6E7DA5EEDUL);

    /// <summary>Каждый день: в день задач — проверка и новые задачи, в дни подсказок — подсказки министров.</summary>
    public static void Day(World world)
    {
        Ensure(world);
        var agenda = world.Agenda!;
        var b = world.Data.AgendaBalance;
        if (world.PlayerCountry is not { } id || world.ById(id) is not { } country
            || world.Government?.Countries.GetValueOrDefault(id) is not { } g)
        {
            if (agenda.Country != null)
                Reset(agenda, null);
            return;
        }
        if (agenda.Country != id || agenda.Leader != g.Leader.Id)
        {
            // Новая страна или новая власть: старые просьбы теряют смысл, подсказки считаются с нынешних значений.
            Reset(agenda, id);
            agenda.Leader = g.Leader.Id;
        }
        if (world.Defeat != null)
            return;
        if (world.Date.Day == b.TaskDay)
        {
            foreach (var task in agenda.Tasks.ToList())
                Check(world, agenda, country, task);
            Offer(world, agenda, country, b);
        }
        if (b.HintDays.Contains(world.Date.Day))
            MinisterHints.Check(world, agenda, country);
    }

    /// <summary>
    /// Раздать задачи сразу, не дожидаясь 3-го числа (кадры скриншотов: мир там стоит на паузе). Ничего не делает,
    /// если игрок не выбрал страну.
    /// </summary>
    public static void Begin(World world)
    {
        Ensure(world);
        var agenda = world.Agenda!;
        if (world.PlayerCountry is not { } id || world.ById(id) is not { } country
            || world.Government?.Countries.GetValueOrDefault(id) is not { } g)
            return;
        if (agenda.Country != id || agenda.Leader != g.Leader.Id)
        {
            Reset(agenda, id);
            agenda.Leader = g.Leader.Id;
        }
        Offer(world, agenda, country, world.Data.AgendaBalance);
    }

    static void Reset(WorldAgenda agenda, string? country)
    {
        agenda.Country = country;
        agenda.Tasks.Clear();
        agenda.Marks.Clear();
        agenda.LastOffer = null;
        agenda.Version++;
    }

    /// <summary>Значение показателя страны (NaN — нет такого).</summary>
    public static double Stat(Country country, string stat) => country.Stats.GetValueOrDefault(stat)?.Value ?? double.NaN;

    /// <summary>Обновить мерку задачи; выполнена — награда, срок вышел — штраф.</summary>
    static void Check(World world, WorldAgenda agenda, Country country, AgendaTask task)
    {
        if (world.Data.Agenda.Task(task.Template) is not { } record)
        {
            agenda.Tasks.Remove(task);
            agenda.Version++;
            return;
        }
        var value = Stat(country, record.Stat);
        if (double.IsFinite(value))
            Measure(task, record, value);
        agenda.Version++;
        var reached = record.Up ? task.Value >= task.Target - 1e-9 : task.Value <= task.Target + 1e-9;
        if (reached)
            Finish(world, agenda, country, task, record, AgendaStatus.Done);
        else if (world.Date >= task.Deadline)
            Finish(world, agenda, country, task, record, AgendaStatus.Failed);
    }

    static void Measure(AgendaTask task, AgendaTaskRecord record, double value)
    {
        task.Value = value;
        var span = task.Target - task.Start;
        task.Progress = Math.Abs(span) < 1e-9 ? 1 : Math.Clamp((value - task.Start) / span, 0, 1);
    }

    static void Finish(World world, WorldAgenda agenda, Country country, AgendaTask task, AgendaTaskRecord record, string status)
    {
        var b = world.Data.AgendaBalance;
        task.Status = status;
        task.Ended = world.Date;
        if (status == AgendaStatus.Done)
            task.Progress = 1;
        agenda.Tasks.Remove(task);
        agenda.Done.Add(task);
        if (agenda.Done.Count > b.Keep)
            agenda.Done.RemoveRange(0, agenda.Done.Count - b.Keep);
        var g = world.Government?.Countries.GetValueOrDefault(country.Id);
        var minister = record.FromParty ? null : g?.Minister(task.Post);
        if (minister?.Id != task.PosterId)
            minister = null;
        var format = world.Data.Indicator(record.Stat).Format;
        if (status == AgendaStatus.Done)
        {
            agenda.Completed++;
            if (g != null && record.Reward.Popularity != 0)
                g.Leader.Popularity = Math.Clamp(g.Leader.Popularity + record.Reward.Popularity, 1, 99);
            if (record.Reward.Groups is { } groups && world.Politics?.Countries.GetValueOrDefault(country.Id) is { } p)
            {
                var records = world.Data.InterestGroups.Groups;
                for (var i = 0; i < records.Count && i < p.Groups.Count; i++)
                    if (groups.TryGetValue(records[i].Id, out var shift))
                        p.Groups[i].Memory += shift;
            }
            if (minister != null)
                minister.Loyalty = Math.Clamp(minister.Loyalty + b.RewardLoyalty, 0, 100);
            world.Log(country.Id, "agenda", $"Задача повестки выполнена: {Fmt.Quote(record.Title)} — {AgendaText.StatName(world.Data, record.Stat)} " +
                                           $"{AgendaText.Value(format, task.Value)}. {AgendaText.Reward(world.Data, record.Reward)}.");
        }
        else
        {
            agenda.Failed++;
            if (g != null && b.FailPopularity != 0)
                g.Leader.Popularity = Math.Clamp(g.Leader.Popularity - b.FailPopularity, 1, 99);
            if (minister != null)
                minister.Loyalty = Math.Clamp(minister.Loyalty - b.FailLoyalty, 0, 100);
            world.Log(country.Id, "agenda", $"Задача повестки не выполнена в срок: {Fmt.Quote(record.Title)} — {AgendaText.StatName(world.Data, record.Stat)} " +
                                           $"{AgendaText.Value(format, task.Value)}, цель была {Fmt.Value(format, task.Target)}. {AgendaText.Who(world, country.Id, task)} разочарован{(AgendaText.Feminine(world, country.Id, task) ? "а" : "")}.");
        }
        agenda.Version++;
    }

    /// <summary>Новая задача, если есть место: до минимума — сразу, сверх него — не чаще раза в OfferGapMonths.</summary>
    static void Offer(World world, WorldAgenda agenda, Country country, AgendaBalance b)
    {
        while (agenda.Tasks.Count < b.MaxTasks)
        {
            var due = agenda.Tasks.Count < b.MinTasks
                      || agenda.LastOffer is not { } last || last.AddMonths(b.OfferGapMonths) <= world.Date;
            if (!due || New(world, agenda, country, b) is not { } task)
                return;
            agenda.Tasks.Add(task);
            agenda.LastOffer = world.Date;
            agenda.Offered[task.Template] = world.Date;
            agenda.Version++;
            var record = world.Data.Agenda.Task(task.Template)!;
            world.Log(country.Id, "agenda", $"{AgendaText.Who(world, country.Id, task)} просит: {Fmt.Quote(record.Title)}. {AgendaText.Request(world.Data, record, task)}");
        }
    }

    /// <summary>Выбрать задачу из подходящих (по весам) и посчитать цель; null — подходящих нет.</summary>
    static AgendaTask? New(World world, WorldAgenda agenda, Country country, AgendaBalance b)
    {
        var g = world.Government![country.Id];
        var party = PoliticsModel.HeadParty(world, country.Id);
        var candidates = new List<(AgendaTaskRecord Record, double Target, double Value)>();
        foreach (var record in world.Data.Agenda.Tasks)
        {
            if (agenda.Offered.TryGetValue(record.Id, out var offered) && offered.AddMonths(b.CooldownMonths) > world.Date)
                continue;
            if (agenda.Tasks.Any(t => t.Template == record.Id || t.Post == record.From))
                continue;
            if (record.FromParty ? party == null : g.Minister(record.From) == null)
                continue;
            var value = Stat(country, record.Stat);
            if (!double.IsFinite(value) || value < record.OfferMin || value > record.OfferMax)
                continue;
            if (Target(record, value) is { } target)
                candidates.Add((record, target, value));
        }
        if (candidates.Count == 0)
            return null;
        var total = candidates.Sum(c => c.Record.Weight);
        var roll = agenda.Random.NextDouble() * total;
        var pick = candidates[^1];
        foreach (var c in candidates)
        {
            roll -= c.Record.Weight;
            if (roll < 0)
            {
                pick = c;
                break;
            }
        }
        var deadline = world.Date.AddMonths(pick.Record.Months);
        if (pick.Record.BeforeElections && NextElection(world, country.Id) is { } election
            && election < deadline && election >= world.Date.AddMonths(6))
            deadline = election.AddDays(-1);
        var task = new AgendaTask
        {
            Id = agenda.NextId++,
            Template = pick.Record.Id,
            Post = pick.Record.From,
            PosterId = pick.Record.FromParty ? 0 : g.Minister(pick.Record.From)!.Id,
            Party = pick.Record.FromParty ? party!.Id : null,
            Start = pick.Value,
            Target = pick.Target,
            Since = world.Date,
            Deadline = deadline,
        };
        Measure(task, pick.Record, pick.Value);
        return task;
    }

    /// <summary>
    /// Цель задачи: сдвиг на Step (или долю Relative от значения), не дальше Limit, округлённый до Round в сторону
    /// цели; null — цель почти не отличается от нынешнего значения (показатель уже у предела).
    /// </summary>
    public static double? Target(AgendaTaskRecord record, double value)
    {
        var shift = Math.Max(record.Step, record.Relative * Math.Abs(value));
        var target = record.Up ? value + shift : value - shift;
        if (record.Limit is { } limit)
            target = record.Up ? Math.Min(target, limit) : Math.Max(target, limit);
        if (record.Round > 0)
            target = record.Up ? Math.Ceiling(target / record.Round - 1e-9) * record.Round : Math.Floor(target / record.Round + 1e-9) * record.Round;
        if (record.Limit is { } edge)
            target = record.Up ? Math.Min(target, edge) : Math.Max(target, edge);
        var moved = record.Up ? target - value : value - target;
        return moved >= record.Step * 0.5 ? Math.Round(target, 4) : null;
    }

    /// <summary>Ближайшие выборы (парламента или президента) в стране, если они назначены.</summary>
    public static DateOnly? NextElection(World world, string countryId)
    {
        var p = world.Politics?.Countries.GetValueOrDefault(countryId);
        DateOnly? best = null;
        foreach (var d in new[] { p?.NextElection, p?.NextPresident })
            if (d is { } date && date >= world.Date && (best == null || date < best))
                best = date;
        return best;
    }
}
