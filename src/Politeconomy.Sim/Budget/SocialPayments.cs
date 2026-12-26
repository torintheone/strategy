using Politeconomy.Sim.Economy;
using Politeconomy.Sim.Laws;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Society;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Budget;

/// <summary>
/// Выплаты людям внутри статьи «Пенсии и пособия»: пенсия, пособие по безработице и детское пособие — сколько денег
/// в месяц получает один человек. Обычный размер растёт вместе с экономикой, как и вся статья. Игрок может назначить
/// точную сумму: она не меняется до января, а 1 января растёт на инфляцию. Пока сумм не назначено, доходы классов
/// считаются как раньше. MODEL.md, «Выплаты людям».
/// </summary>
public static class SocialPayments
{
    /// <summary>Порядок выплат — как payments в data/budget.json (проверяет validate).</summary>
    public const int Pension = 0, Unemployment = 1, Child = 2, Count = 3;
    public static readonly string[] Ids = ["pension", "unemployment", "child"];

    /// <summary>Пенсиям на старте достаётся не больше этой доли денег, которые модель отдаёт пенсионерам.</summary>
    const double StartCap = 0.95;

    /// <summary>
    /// Выплаты за месяц: Monthly — на человека, Recipients — получатели, Shift — сколько игрок добавил к обычным
    /// выплатам за год. Деньги — в местных единицах.
    /// </summary>
    public sealed record Plan(double[] Monthly, double[] Recipients, double[] Shift);

    /// <summary>Посчитать обычный размер выплат там, где его ещё нет (новая партия или старое сохранение).</summary>
    public static void Ensure(World world)
    {
        if (world.Economy is not { } economy || world.Society is not { } society || world.Demography is null)
            return;
        var data = world.Data;
        var perUsd = data.Currencies.Currencies.ToDictionary(c => c.Id, c => c.PerUsd, StringComparer.Ordinal);
        foreach (var country in world.Countries)
        {
            var e = economy[country.Id];
            if (e.PaymentRate.Length == Count || !society.Countries.ContainsKey(country.Id))
                continue;
            var flows = ClassIncome.Compute(data, data.Classes.Classes, e, economy, SocietyModel.Compose(world, country),
                key => LawModel.Effect(world, country.Id, key));
            var recipients = Recipients(world, country.Id);
            var families = 0.0;
            for (var k = 0; k < ClassIds.Count; k++)
                if (k is not (ClassIds.Pensioners or ClassIds.Unemployed))
                    families += flows.Transfers[k];
            var sizes = society[country.Id].Size;
            var others = sizes.Sum() - sizes[ClassIds.Pensioners] - sizes[ClassIds.Unemployed];
            var toUnemployed = others > 0 ? families / others * sizes[ClassIds.Unemployed] : 0;
            // Сколько за год получают пенсионеры, безработные (без семейных пособий) и семьи.
            double[] money = [flows.Transfers[ClassIds.Pensioners], Math.Max(0, flows.Transfers[ClassIds.Unemployed] - toUnemployed), families + toUnemployed];
            var perHead = PerHead(e);
            e.PaymentRate = new double[Count];
            for (var i = 0; i < Count; i++)
            {
                var record = data.Budget.Payments[i];
                if (recipients[i] <= 0 || perHead <= 0)
                    continue;
                var each = money[i] / recipients[i];
                var rate = record.Share * each / perHead;
                if (i == Pension && data.Budget.StartPensions.GetValueOrDefault(country.Id) is { } known && e.RealGdp0 > 0)
                    rate = Math.Min(known.Value * 12 / perUsd.GetValueOrDefault(e.Currency, 1) / (e.RealGdp0 / e.Population0), StartCap * each / perHead);
                e.PaymentRate[i] = rate / LawFactor(world, country.Id, i);
            }
        }
    }

    /// <summary>Структурный ВВП на душу за год.</summary>
    static double PerHead(CountryEconomy e) => e.Population > 0 ? e.StructuralGdp / e.Population : 0;

    static double LawFactor(World world, string id, int i) =>
        world.Data.Budget.Payments[i].Law is { } key ? Math.Max(0.1, 1 + LawModel.Effect(world, id, key)) : 1;

    /// <summary>Пенсионеры, безработные и дети до 15 лет.</summary>
    static double[] Recipients(World world, string id)
    {
        var heads = world.Society![id].Heads;
        var children = world[id].Stats.TryGetValue("age_0_14_pct", out var share) ? share.Value / 100 * world.Economy![id].Population : 0;
        return [heads[ClassIds.Pensioners], heads[ClassIds.Unemployed], children];
    }

    /// <summary>Обычная выплата в месяц на человека, без решений игрока.</summary>
    static double Usual(World world, string id, CountryEconomy e, int i) =>
        e.PaymentRate[i] * PerHead(e) * LawFactor(world, id, i) / 12;

    /// <summary>Самая большая выплата, которую можно назначить.</summary>
    public static double Limit(World world, string id, int i)
    {
        var e = world.Economy![id];
        if (i >= e.PaymentRate.Length)
            return 0;
        var now = i < e.PaymentAmount.Length ? e.PaymentAmount[i] ?? 0 : 0;
        return Math.Max(world.Data.BudgetCycleBalance.PaymentMax * Usual(world, id, e, i), now);
    }

    /// <summary>
    /// Выплаты при назначенных размерах amounts (null — обычный). Если денег статьи не хватает на все выплаты,
    /// они уменьшаются поровну.
    /// </summary>
    public static Plan? Compute(World world, string id, double?[] amounts)
    {
        if (world.Economy?.Countries.GetValueOrDefault(id) is not { } e || e.PaymentRate.Length != Count
            || world.Society?.Countries.ContainsKey(id) != true)
            return null;
        var recipients = Recipients(world, id);
        var usual = Enumerable.Range(0, Count).Select(i => Usual(world, id, e, i)).ToArray();
        var monthly = usual.Select((x, i) => (i < amounts.Length ? amounts[i] : null) ?? x).ToArray();
        var social = ClassIncome.Revenues(world.Data, e).SocialSpending;
        var total = monthly.Select((x, i) => x * 12 * recipients[i]).Sum();
        var cover = total > social ? social / total : 1;
        var shift = new double[Count];
        for (var i = 0; i < Count; i++)
        {
            monthly[i] *= cover;
            if (i < amounts.Length && amounts[i] != null)
                shift[i] = (monthly[i] - usual[i]) * 12 * recipients[i];
        }
        return new Plan(monthly, recipients, shift);
    }

    /// <summary>Сколько игрок добавил к обычным выплатам за год; null — ничего не назначал.</summary>
    public static double[]? Shift(World world, string id, double?[]? amounts = null)
    {
        amounts ??= world.Economy![id].PaymentAmount;
        return amounts.Any(x => x != null) ? Compute(world, id, amounts)?.Shift : null;
    }

    /// <summary>Действующие выплаты с изменениями из проекта.</summary>
    public static double?[] Merge(CountryEconomy e, double?[]? edit) =>
        Enumerable.Range(0, Count).Select(i => (edit != null && i < edit.Length ? edit[i] : null) ?? (i < e.PaymentAmount.Length ? e.PaymentAmount[i] : null)).ToArray();

    /// <summary>Новые выплаты вступили в силу. Возвращает фразу для журнала: « Пенсия — 21 000 ₽ в месяц.»</summary>
    public static string Adopt(World world, string id, double?[] edit)
    {
        if (!edit.Any(x => x != null))
            return "";
        var e = world.Economy![id];
        e.PaymentAmount = Merge(e, edit);
        var money = Money.Local(world.Data, e.Currency);
        var parts = edit.Select((x, i) => x is { } v ? $"{world.Data.Budget.Payments[i].Name} — {money.Exact(v)} в месяц." : null).OfType<string>();
        return " " + string.Join(" ", parts);
    }

    /// <summary>1 января назначенные выплаты растут на инфляцию прошлого года (при падении цен не уменьшаются).</summary>
    public static void Index(CountryEconomy e)
    {
        for (var i = 0; i < e.PaymentAmount.Length; i++)
            e.PaymentAmount[i] *= 1 + Math.Max(0, e.Inflation);
    }
}
