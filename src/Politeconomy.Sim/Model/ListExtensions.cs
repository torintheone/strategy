namespace Politeconomy.Sim.Model;

/// <summary>Поиск по спискам данных без копирования (раньше — ToList().FindIndex в месячном шаге).</summary>
public static class ListExtensions
{
    /// <summary>Индекс первого элемента, подходящего под условие; −1, если такого нет.</summary>
    public static int FindIndex<T>(this IReadOnlyList<T> list, Func<T, bool> match)
    {
        for (var i = 0; i < list.Count; i++)
            if (match(list[i]))
                return i;
        return -1;
    }
}
