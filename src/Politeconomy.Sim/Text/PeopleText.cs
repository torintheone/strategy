using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Society;

namespace Politeconomy.Sim.Text;

/// <summary>Тексты и расчёты экрана «Население»: сколько людей из ста, слова о настроении, законы, которых ждёт класс.</summary>
public static class PeopleText
{
    /// <summary>
    /// Доли — в людей из ста: сумма ровно 100, потерянное при округлении достаётся тем, у кого больше остаток.
    /// </summary>
    public static int[] OfHundred(IReadOnlyList<double> shares)
    {
        var total = shares.Sum();
        if (total <= 0)
            return new int[shares.Count];
        var exact = shares.Select(s => s / total * 100).ToArray();
        var people = exact.Select(x => (int)Math.Floor(x)).ToArray();
        foreach (var i in Enumerable.Range(0, exact.Length).OrderByDescending(i => exact[i] - people[i]).Take(100 - people.Sum()).ToList())
            people[i]++;
        return people;
    }

    public static string Mood(double satisfaction) => satisfaction switch
    {
        < 25 => "в ярости",
        < 35 => "злятся",
        < 45 => "недовольны",
        < 58 => "спокойны",
        < 70 => "довольны",
        _ => "счастливы",
    };

    public static string Radicalism(double value) => value switch
    {
        < 15 => "на улицу не выйдут",
        < 30 => "ропщут",
        < 50 => "готовы протестовать",
        _ => "готовы бунтовать",
    };

    /// <summary>Причины настроения — по порядку <see cref="MoodCauses"/>: название и пояснение.</summary>
    public static readonly IReadOnlyList<(string Name, string Hint)> Causes =
    [
        ("Жизнь меняется", "Люди сравнивают жизнь с той, к которой привыкли: стало лучше — радуются, хуже — злятся."),
        ("Достаток", "Насколько хорошо живут сами по себе: богатым легче быть довольными."),
        ("Страх остаться без работы", "Растёт, когда безработица выше обычной для страны."),
        ("Цены", "Инфляция выше 5% съедает зарплаты и пенсии."),
        ("Законы", "Законы, принятые после начала игры, и уступки на протестах."),
        ("Жильё, порядок, воздух, свет", "Нехватка жилья, преступность, грязный воздух, отключения света и плата за дороги."),
        ("Договоры с другими странами", "Дешёвый импорт и мигранты: кому-то выгода, а кому-то — соперники."),
        ("Война", "Усталость от войны."),
        ("Ваши решения по событиям", "Со временем забываются."),
        ("Компании", "Национализация, цены и наём на государственных компаниях."),
    ];

    /// <summary>Закон, который понравился бы классу: сдвиг отношения от −3…+3 шкалы вариантов.</summary>
    public sealed record Wish(LawRecord Law, LawVariantRecord Variant, double Shift);

    /// <summary>
    /// Каких законов ждёт класс k: по одному лучшему варианту на закон, самые желанные первыми. Законы военного времени и
    /// те, что уже готовятся, не предлагаются.
    /// </summary>
    public static IReadOnlyList<Wish> Wishes(GameData data, LawsSnapshot laws, int k, int count)
    {
        var id = data.Classes.Classes[k].Id;
        return data.Laws.Laws
            .Where(law => !law.Wartime && laws.Current.ContainsKey(law.Id) && laws.BillFor(law.Id) == null)
            .Select(law =>
            {
                var now = law.Variant(laws.Current[law.Id]).Attitudes.GetValueOrDefault(id);
                var best = law.Variants.MaxBy(v => v.Attitudes.GetValueOrDefault(id))!;
                return new Wish(law, best, best.Attitudes.GetValueOrDefault(id) - now);
            })
            .Where(w => w.Shift > 0)
            .OrderByDescending(w => w.Shift)
            .ThenBy(w => w.Law.Id, StringComparer.Ordinal)
            .Take(count)
            .ToList();
    }

    /// <summary>
    /// Доход в месяц в местных единицах: income — долл. по ППС в год, rate — сколько их в местной единице. До трёх значащих цифр в
    /// выбранной валюте: точнее модель не знает.
    /// </summary>
    public static double Monthly(double income, double rate, Money money)
    {
        var value = rate > 0 ? income / rate / 12 * money.PerUnit : 0;
        if (value <= 0)
            return 0;
        var step = Math.Pow(10, Math.Floor(Math.Log10(value)) - 2);
        return Math.Round(value / step) * step / money.PerUnit;
    }
}
