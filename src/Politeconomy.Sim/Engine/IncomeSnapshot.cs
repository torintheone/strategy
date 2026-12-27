using Politeconomy.Sim.Data;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Society;
using Politeconomy.Sim.Society.Systems;

namespace Politeconomy.Sim.Engine;

/// <summary>
/// Доходы людей в снимке. Доходы — на человека в год, в долларах по ППС; Rate — сколько таких долларов в одной местной
/// единице, поэтому доход / Rate — деньги страны. Levels — доли людей (0–1) на ступенях достатка из classes.json, Gap —
/// во сколько раз богатейшие 10% получают больше беднейших 10%, Years — классы на каждый январь.
/// </summary>
public sealed record IncomeSnapshot(double Rate, double Average, double AverageAgo, IReadOnlyList<double> Levels, double Gap,
    IReadOnlyList<ClassYear> Years)
{
    public static IncomeSnapshot Capture(World world, Country country, CountrySociety s) =>
        new(SocietyModel.PppFactor(world.Economy![country.Id]), s.Average(s.Income), s.Average(s.IncomeAgo), s.Levels, s.Gap, s.Years);
}

/// <summary>
/// Подробности о классе: работающие, безработные и пенсионеры без семей; из чего доход на человека в год (Family — помощь
/// родных, минус — помогают сами); доход год назад; насколько заполнены корзины потребностей (0–1: самое нужное, обычная
/// жизнь, радости); почему такое настроение (<see cref="MoodCauses"/>).
/// </summary>
public sealed record ClassDetails(double Heads, double Wages, double Profits, double Benefits, double Taxes, double Family,
    double IncomeAgo, double Basic, double Everyday, double Prestige, IReadOnlyList<double> Mood)
{
    public static ClassDetails Capture(World world, CountrySociety s, int k)
    {
        var (basic, everyday, prestige) = ClassesSystem.Baskets(s.Consumption[k], world.Economy?.FoodPrice ?? 1, world.Data.Society);
        return new ClassDetails(s.Heads[k], s.Wages[k], s.Profits[k], s.Benefits[k], s.Taxes[k], s.Family[k], s.IncomeAgo[k],
            basic, everyday, prestige, s.Mood.AsSpan(k * MoodCauses.Count, MoodCauses.Count).ToArray());
    }
}
