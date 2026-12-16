using Politeconomy.Sim.Agenda;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Engine;

/// <summary>
/// Повестка страны игрока для интерфейса: текущие задачи, последние решённые, подсказки министров (новые — в конце)
/// и счёт выполненных и проваленных. Version меняется, когда меняется повестка.
/// </summary>
public sealed record AgendaSnapshot(
    IReadOnlyList<AgendaTaskSnapshot> Tasks,
    IReadOnlyList<AgendaTaskSnapshot> Done,
    IReadOnlyList<AgendaHint> Hints,
    int Completed,
    int Failed,
    int Version)
{
    public static AgendaSnapshot? Capture(World world)
    {
        if (world.Agenda is not { } a || world.PlayerCountry is not { } id || a.Country != id)
            return null;
        return new AgendaSnapshot(
            a.Tasks.Select(t => AgendaTaskSnapshot.Of(world, id, t)).ToList(),
            a.Done.AsEnumerable().Reverse().Take(6).Select(t => AgendaTaskSnapshot.Of(world, id, t)).ToList(),
            a.Hints.ToList(), a.Completed, a.Failed, a.Version);
    }
}

/// <summary>
/// Задача повестки: шаблон, кто просит (пост или «party», имя для показа), название, просьба целиком, ход
/// («инфляция 6,1% → цель 4,5%»), доля пути, срок, награда словами, итог.
/// </summary>
public sealed record AgendaTaskSnapshot(int Id, string Template, string Post, string Who, string Title, string Request, string Progress,
    double Share, DateOnly Since, DateOnly Deadline, string Reward, string Status, DateOnly? Ended)
{
    public static AgendaTaskSnapshot Of(World world, string countryId, AgendaTask t)
    {
        var record = world.Data.Agenda.Task(t.Template);
        return new AgendaTaskSnapshot(t.Id, t.Template, t.Post, AgendaText.Who(world, countryId, t), record?.Title ?? t.Template,
            record == null ? "" : AgendaText.Request(world.Data, record, t),
            record == null ? "" : AgendaText.Progress(world.Data, record, t.Value, t.Target),
            t.Progress, t.Since, t.Deadline, record == null ? "" : AgendaText.Reward(world.Data, record.Reward), t.Status, t.Ended);
    }
}
