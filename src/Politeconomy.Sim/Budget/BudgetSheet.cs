using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;

namespace Politeconomy.Sim.Budget;

/// <summary>
/// Бюджет в деньгах для экрана: переводит доли ВВП и множители налогов из снимка в суммы за год (местные единицы) и
/// обратно. Меняешь пенсию — меняется и вся статья «Пенсии и пособия»; меняешь статью — выплаты остаются, меняется
/// остаток (льготы, помощь с жильём). MODEL.md, «Бюджет в деньгах».
/// </summary>
public sealed class BudgetSheet
{
    readonly BudgetSnapshot _b;
    readonly BudgetCycleBalance _limits;
    readonly int _social;

    public double[] Spending { get; }
    public double[] Taxes { get; }
    public double?[] Payments { get; }

    public BudgetSheet(GameData data, BudgetSnapshot snapshot)
    {
        _b = snapshot;
        _limits = data.BudgetCycleBalance;
        _social = data.Budget.Spending.Select((s, k) => (s.Id, k)).First(t => t.Id == "social").k;
        Spending = snapshot.EditSpending.ToArray();
        Taxes = snapshot.EditTaxes.ToArray();
        Payments = snapshot.Payments.Select(p => p.Edit).ToArray();
    }

    // --- Доходы

    public double RevenueNow(int k) => _b.RevenueShare[k] * _b.Gdp;
    double RevenueUnit(int k) => RevenueNow(k) / Math.Max(1e-9, _b.TaxPolicy[k]);
    public double Revenue(int k) => RevenueUnit(k) * Taxes[k];
    public double RevenueMin(int k) => RevenueUnit(k) * _limits.TaxMin;
    public double RevenueMax(int k) => RevenueUnit(k) * _limits.TaxMax;

    public void SetRevenue(int k, double amount)
    {
        if (RevenueUnit(k) > 0)
            Taxes[k] = Math.Clamp(amount / RevenueUnit(k), _limits.TaxMin, _limits.TaxMax);
    }

    // --- Расходы: к плану прибавляется то, что добавляют законы и пособия по безработице в спад

    public double OutlayNow(int k) => _b.SpendingShare[k] * _b.Gdp;
    double Extra(int k) => OutlayNow(k) - _b.SpendingPlan[k] * _b.Structural;
    public double Outlay(int k) => Math.Max(0, Spending[k] * _b.Structural + Extra(k));
    public double OutlayMin(int k) => Math.Max(Extra(k), k == _social ? PaymentsTotal : 0);
    public double OutlayMax(int k) => Math.Max(OutlayMin(k), Math.Max(_limits.SpendingMax * BasePlan(k), 0.005) * _b.Structural + Extra(k));
    /// <summary>План, от которого считается предел статьи, — тот же, что в BudgetActions.Edit.</summary>
    double BasePlan(int k) => _b.DraftYear > 0 ? _b.EditSpending[k] : _b.SpendingPlan[k];

    public void SetOutlay(int k, double amount) =>
        Spending[k] = Math.Max(0, (Math.Clamp(amount, OutlayMin(k), OutlayMax(k)) - Extra(k)) / _b.Structural);

    // --- Выплаты людям, в месяц на человека

    public double PaymentNow(int i) => _b.Payments[i].Current;
    public double Payment(int i) => Payments[i] ?? _b.Payments[i].Current;
    double PaymentsTotal => _b.Payments.Select((p, i) => Payment(i) * 12 * p.Recipients).Sum();
    /// <summary>Остаток статьи «Пенсии и пособия»: льготы, инвалидность, уход, помощь с жильём — за год.</summary>
    public double OtherSocial => Math.Max(0, Outlay(_social) - PaymentsTotal);

    /// <summary>Самая большая выплата: предел из баланса и предел всей статьи «Пенсии и пособия».</summary>
    public double PaymentMax(int i)
    {
        var p = _b.Payments[i];
        if (p.Recipients <= 0)
            return p.Current;
        var room = Math.Max(0, OutlayMax(_social) - Outlay(_social)) / 12 / p.Recipients;
        return Math.Max(p.Current, Math.Min(p.Max, Payment(i) + room));
    }

    public void SetPayment(int i, double monthly)
    {
        var value = Math.Clamp(monthly, 0, PaymentMax(i));
        var total = Outlay(_social) + (value - Payment(i)) * 12 * _b.Payments[i].Recipients;
        Payments[i] = value;
        SetOutlay(_social, total);
    }

    // --- Итоги

    public double TotalRevenue => Enumerable.Range(0, Taxes.Length).Sum(Revenue);
    public double TotalOutlay => Enumerable.Range(0, Spending.Length).Sum(Outlay);
    public double Interest => _b.Interest * _b.Gdp;
    public double Balance => TotalRevenue - TotalOutlay - Interest;
    public double BalanceNow => _b.Balance * _b.Gdp;
    public double Gdp => _b.Gdp;
}
