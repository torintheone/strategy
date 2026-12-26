using Politeconomy.Sim.Budget;
using Politeconomy.Sim.Economy.Systems;
using Politeconomy.Sim.Government;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Engine;

/// <summary>
/// Бюджет страны игрока в снимке. Доли — от ВВП. SpendingPlan и TaxPolicy — действующий бюджет; Edit* — то, что
/// сейчас редактируется: проект на следующий год (DraftYear > 0), черновик поправок или (если ничего нет) действующий.
/// RevenueShare и SpendingShare — фактические доходы и расходы по статьям в этом месяце. Gdp и Structural — номинальный
/// ВВП за год и он же без цикла (от него считается план расходов), в местных единицах.
/// </summary>
public sealed record BudgetSnapshot(
    string Country,
    int DraftYear,
    string Stage,
    DateOnly? NextVote,
    IReadOnlyList<VoteResult> Votes,
    bool Amending,
    DateOnly? AmendVote,
    double[] SpendingPlan,
    double[] TaxPolicy,
    double[] EditSpending,
    double[] EditTaxes,
    double[] RevenueShare,
    double[] SpendingShare,
    double Interest,
    double Balance,
    BudgetForecast? Forecast,
    string? LastResult,
    bool CanSetRate,
    double PolicyRate,
    double? ManualRate,
    int Version,
    double Gdp,
    double Structural,
    IReadOnlyList<PaymentSnapshot> Payments)
{
    public static BudgetSnapshot? Capture(World world)
    {
        if (world.PlayerCountry is not { } id || world.Economy?.Countries.GetValueOrDefault(id) is not { } e)
            return null;
        var p = world.Budgets?.Countries.GetValueOrDefault(id);
        var gdp = Math.Max(1e-9, e.NominalGdp);
        var policy = Enumerable.Range(0, e.Revenue.Length).Select(k => BudgetSystem.Policy(e, k)).ToArray();
        var editSpending = p is { HasDraft: true } ? p.Spending : p?.AmendSpending ?? e.SpendingPlan;
        var editTaxes = p is { HasDraft: true } ? p.Taxes : p?.AmendTaxes ?? policy;
        var cur = world.Economy.Currencies.GetValueOrDefault(e.Currency);
        return new BudgetSnapshot(
            id,
            p?.Year ?? 0,
            p?.Stage ?? "none",
            p?.NextVote,
            p?.Votes.ToList() ?? [],
            p?.AmendSpending != null,
            p?.AmendVote,
            e.SpendingPlan.ToArray(),
            policy,
            editSpending.ToArray(),
            editTaxes.ToArray(),
            e.Revenue.Select(r => r / gdp).ToArray(),
            e.Spending.Select(s => s / gdp).ToArray(),
            e.Interest / gdp,
            e.BalanceRatio,
            p?.Forecast,
            p?.LastResult,
            BudgetActions.CanSetRate(world, id),
            e.PolicyRate,
            cur?.ManualRate,
            p?.Version ?? 0,
            gdp,
            e.StructuralGdp,
            CapturePayments(world, id, p is { HasDraft: true } ? p.Payments : p?.AmendPayments ?? []));
    }

    static IReadOnlyList<PaymentSnapshot> CapturePayments(World world, string id, double?[] edit)
    {
        var plan = SocialPayments.Compute(world, id, world.Economy![id].PaymentAmount);
        return plan == null ? [] : plan.Monthly
            .Select((amount, i) => new PaymentSnapshot(world.Data.Budget.Payments[i].Id, amount, i < edit.Length ? edit[i] : null, plan.Recipients[i],
                SocialPayments.Limit(world, id, i)))
            .ToList();
    }
}

/// <summary>
/// Выплата людям в снимке: сколько получает один человек в месяц сейчас и по проекту (null — без изменений), сколько
/// получателей и какую самую большую выплату можно назначить. Деньги — в местных единицах.
/// </summary>
public sealed record PaymentSnapshot(string Id, double Current, double? Edit, double Recipients, double Max);
