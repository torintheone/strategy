using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Save;

/// <summary>
/// Автосохранение раз в игровой месяц: в первый день нового месяца снимает сохранение с мира.
/// Первое — в начале месяца после старта или загрузки, а не сразу.
/// </summary>
public sealed class Autosaver(SaveSlots slots, DateOnly start)
{
    (int Year, int Month) _last = (start.Year, start.Month);

    /// <summary>Вызывать в потоке симуляции после каждого дня. Возвращает сохранение, которое осталось записать на диск.</summary>
    public PendingSave? AfterDay(World world)
    {
        var month = (world.Date.Year, world.Date.Month);
        if (month == _last)
            return null;
        _last = month;
        return slots.Prepare(world, SlotKind.Auto);
    }
}
