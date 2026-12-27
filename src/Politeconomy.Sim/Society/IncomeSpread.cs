using Politeconomy.Sim.Data;

namespace Politeconomy.Sim.Society;

/// <summary>
/// Как доходы распределены между людьми. Внутри класса доходы расходятся вокруг среднего логнормально, разброс у всех
/// классов страны один и подобран на старте так, чтобы неравенство совпало с индексом Джини из данных. По этому
/// распределению считается, сколько людей живёт на каждой ступени достатка. MODEL.md, «Классы».
/// </summary>
public static class IncomeSpread
{
    const double MinSpread = 0.3;
    const double MaxSpread = 1.5;

    /// <summary>Разброс, при котором неравенство равно gini (0–100).</summary>
    public static double Calibrate(double[] sizes, double[] incomes, double gini)
    {
        double low = MinSpread, high = MaxSpread;
        for (var i = 0; i < 40; i++)
        {
            var middle = (low + high) / 2;
            if (Gini(sizes, incomes, middle) < gini)
                low = middle;
            else
                high = middle;
        }
        return (low + high) / 2;
    }

    /// <summary>Индекс Джини 0–100: средняя разница доходов двух случайных людей к удвоенному среднему доходу.</summary>
    public static double Gini(double[] sizes, double[] incomes, double spread)
    {
        double people = 0, total = 0, difference = 0;
        for (var i = 0; i < sizes.Length; i++)
        {
            people += sizes[i];
            total += sizes[i] * incomes[i];
        }
        if (people <= 0 || total <= 0)
            return 0;
        for (var i = 0; i < sizes.Length; i++)
            for (var j = 0; j < sizes.Length; j++)
            {
                var (a, b) = (incomes[i], incomes[j]);
                if (a <= 0 || b <= 0)
                {
                    difference += sizes[i] * sizes[j] * Math.Abs(a - b);
                    continue;
                }
                var gap = Math.Log(a / b);
                var width = spread * Math.Sqrt(2);
                difference += sizes[i] * sizes[j] * (a * (2 * Normal(gap / width + width / 2) - 1) + b * (2 * Normal(-gap / width + width / 2) - 1));
            }
        return difference / people / total / 2 * 100;
    }

    /// <summary>Доля людей (0–1) с доходом ниже income.</summary>
    public static double Below(double[] sizes, double[] incomes, double spread, double income)
    {
        double people = 0, below = 0;
        for (var k = 0; k < sizes.Length; k++)
        {
            people += sizes[k];
            below += sizes[k] * (incomes[k] <= 0 ? 1 : Normal(Position(income, incomes[k], spread)));
        }
        return people > 0 ? below / people : 0;
    }

    /// <summary>Доли людей (0–1) на ступенях достатка: границы — верхние, по возрастанию; последняя ступень — без границы.</summary>
    public static double[] Levels(double[] sizes, double[] incomes, double spread, IReadOnlyList<double> bounds)
    {
        var levels = new double[bounds.Count + 1];
        var seen = 0.0;
        for (var i = 0; i < bounds.Count; i++)
        {
            var below = Below(sizes, incomes, spread, bounds[i]);
            levels[i] = Math.Max(0, below - seen);
            seen = below;
        }
        levels[^1] = Math.Max(0, 1 - seen);
        return levels;
    }

    /// <summary>Во сколько раз десятая часть самых богатых получает больше десятой части самых бедных.</summary>
    public static double Gap(double[] sizes, double[] incomes, double spread)
    {
        var poor = Earned(sizes, incomes, spread, Quantile(sizes, incomes, spread, 0.1));
        var rich = Enumerable.Range(0, sizes.Length).Sum(k => sizes[k] * incomes[k]) - Earned(sizes, incomes, spread, Quantile(sizes, incomes, spread, 0.9));
        return poor > 0 ? rich / poor : 1;
    }

    /// <summary>Доход, ниже которого живёт доля людей share.</summary>
    public static double Quantile(double[] sizes, double[] incomes, double spread, double share)
    {
        var top = incomes.Max();
        if (top <= 0)
            return 0;
        double low = Math.Log(top) - 15, high = Math.Log(top) + 6 * spread;
        for (var i = 0; i < 40; i++)
        {
            var middle = (low + high) / 2;
            if (Below(sizes, incomes, spread, Math.Exp(middle)) < share)
                low = middle;
            else
                high = middle;
        }
        return Math.Exp((low + high) / 2);
    }

    /// <summary>Сколько всего получают люди с доходом ниже income.</summary>
    static double Earned(double[] sizes, double[] incomes, double spread, double income)
    {
        var sum = 0.0;
        for (var k = 0; k < sizes.Length; k++)
            if (incomes[k] > 0)
                sum += sizes[k] * incomes[k] * Normal(Position(income, incomes[k], spread) - spread);
        return sum;
    }

    /// <summary>Место дохода в классе со средним mean — в стандартных отклонениях логарифма.</summary>
    static double Position(double income, double mean, double spread) =>
        income <= 0 ? double.NegativeInfinity : (Math.Log(income / mean) + spread * spread / 2) / spread;

    /// <summary>Функция нормального распределения (Абрамовиц и Стиган, 26.2.17; ошибка меньше 1e-7).</summary>
    static double Normal(double x)
    {
        if (double.IsNegativeInfinity(x))
            return 0;
        var t = 1 / (1 + 0.2316419 * Math.Abs(x));
        var tail = Math.Exp(-x * x / 2) / Math.Sqrt(2 * Math.PI)
                   * t * (0.319381530 + t * (-0.356563782 + t * (1.781477937 + t * (-1.821255978 + t * 1.330274429))));
        return x >= 0 ? 1 - tail : tail;
    }
}
