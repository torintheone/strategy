using Politeconomy.Sim.Data;
using Politeconomy.Sim.Economy;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Society;

/// <summary>
/// Подробности о доходах для экрана «Население»: из чего доход класса, каким он был год назад, сколько людей на каждой
/// ступени достатка. На ход модели не влияют: их только показывают. MODEL.md, «Классы».
/// </summary>
public static class IncomeDetails
{
    /// <summary>Индекс Джини, если для страны нет данных.</summary>
    const double UsualGini = 37;
    /// <summary>Сколько лет истории классов хранится.</summary>
    const int YearsKept = 30;

    /// <summary>Откуда доход: на человека, в тех же долларах по ППС, что и <see cref="CountrySociety.Income"/>.</summary>
    public static void Record(CountryEconomy e, CountrySociety s, ClassIncome.Flows flows)
    {
        var factor = SocietyModel.PppFactor(e) * s.Scale;
        double[] PerPerson(Func<int, double> value) =>
            Enumerable.Range(0, ClassIds.Count).Select(k => s.Size[k] > 0 ? Math.Round(value(k) * factor / s.Size[k], 1) : 0).ToArray();
        s.Wages = PerPerson(k => flows.Wages[k]);
        s.Profits = PerPerson(k => flows.Profits[k]);
        s.Benefits = PerPerson(k => flows.Transfers[k]);
        s.Taxes = PerPerson(k => flows.Taxes[k]);
        // Что осталось после налогов, отличается от дохода на помощь семьи: одним помогают, другие помогают сами.
        s.Family = PerPerson(k => flows.Disposable[k] - (flows.Wages[k] + flows.Profits[k] + flows.Transfers[k] - flows.Taxes[k]));
    }

    /// <summary>Старт: разброс доходов — по данным о неравенстве, год назад — как сейчас, первая запись истории.</summary>
    public static void Start(World world, Country country, CountrySociety s)
    {
        var gini = country.Info.Stats.TryGetValue("gini", out var v) ? v.Value : UsualGini;
        s.Spread = IncomeSpread.Calibrate(s.Size, s.Income, gini);
        s.IncomeHistory = Enumerable.Range(0, 12).SelectMany(_ => s.Income.Select(x => Math.Round(x))).ToArray();
        s.IncomeHistoryIndex = 0;
        s.Years = [Year(world, s)];
        Summarize(world, s);
    }

    /// <summary>Месяц: доход уходит в историю за год, в январе — запись за год, заново считаются ступени достатка.</summary>
    public static void Advance(World world, CountrySociety s)
    {
        Summarize(world, s);
        for (var k = 0; k < ClassIds.Count; k++)
            s.IncomeHistory[s.IncomeHistoryIndex * ClassIds.Count + k] = Math.Round(s.Income[k]);
        s.IncomeHistoryIndex = (s.IncomeHistoryIndex + 1) % 12;
        if (world.Date.Month == 1 && s.Years[^1].Year < world.Date.Year)
            s.Years = [.. s.Years.TakeLast(YearsKept - 1), Year(world, s)];
    }

    static ClassYear Year(World world, CountrySociety s) =>
        new(world.Date.Year, s.Income.Select(x => Math.Round(x)).ToArray(), s.Size.Select(x => Math.Round(x)).ToArray());

    static void Summarize(World world, CountrySociety s)
    {
        s.IncomeAgo = Enumerable.Range(0, ClassIds.Count).Select(k => s.IncomeHistory[s.IncomeHistoryIndex * ClassIds.Count + k]).ToArray();
        s.Levels = IncomeSpread.Levels(s.Size, s.Income, s.Spread, Bounds(world));
        s.Gap = IncomeSpread.Gap(s.Size, s.Income, s.Spread);
    }

    /// <summary>Границы ступеней достатка сегодня: дорожает еда — чтобы не быть бедным, нужно больше.</summary>
    static double[] Bounds(World world)
    {
        var basic = Systems.ClassesSystem.BasicBasket(world.Economy?.FoodPrice ?? 1, world.Data.Society);
        return world.Data.Classes.Levels.Where(l => l.Upto != null).Select(l => l.Upto!.Value * basic).ToArray();
    }

    /// <summary>Сохранение старой версии: подробностей в нём нет, начинаем их с нынешнего месяца.</summary>
    public static void Ensure(World world)
    {
        if (world.Society == null)
            return;
        foreach (var country in world.Countries)
            if (world.Society.Countries.GetValueOrDefault(country.Id) is { Years.Count: 0 } s)
            {
                Record(world.Economy![country.Id], s, SocietyModel.Flows(world, country, SocietyModel.Compose(world, country)));
                Start(world, country, s);
            }
    }
}

/// <summary>Классы на январь года: доход на человека (долл. по ППС) и численность.</summary>
public sealed record ClassYear(int Year, double[] Income, double[] Size);
