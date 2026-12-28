using Politeconomy.Sim.Budget;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game;

/// <summary>Валюта сумм: смена на ходу; проверка и кадры бюджета в точных суммах (часть 11.2).</summary>
public partial class Main
{
    /// <summary>Дымовой тест: пенсия 21 000 ₽, набранная на экране бюджета, дошла до модели.</summary>
    bool _smokePension;

    /// <summary>Игрок сменил валюту: пересчитать открытые экраны.</summary>
    void RefreshCurrency()
    {
        _budget.RefreshCurrency();
        if (_ministries.Visible)
            _ministries.RefreshCurrency();
        if (_population.Visible)
            _population.RefreshCurrency();
        if (_regionsScreen.Visible)
            _regionsScreen.RefreshCurrency();
    }

    void WatchSmokePension(WorldSnapshot snapshot)
    {
        if (!_smoke || _smokePension || snapshot.Budget is not { Country: "RUS", Payments.Count: > 0 } b)
            return;
        var rub = Money.Local(_data, "RUB").PerUnit;
        _smokePension = Math.Abs((b.Payments[SocialPayments.Pension].Edit ?? b.Payments[SocialPayments.Pension].Current) * rub - 21_000) < 1;
    }

    /// <summary>Кадры экрана бюджета: Россия, пенсия 21 000 ₽; доходы; те же суммы в долларах.</summary>
    IEnumerable<(string Name, Action Setup)> BudgetViews()
    {
        var suffix = UI.UiTheme.Palette.Id == "dark" ? "_dark" : "";
        void Prepare(string currency)
        {
            if (MenuOpen)
            {
                _settings.Visible = false;
                CloseMenu();
            }
            CloseDialogs();
            CloseScreens();
            CloseMenus();
            HideSideCards();
            _shotDrain = true;
            _host!.Post(w =>
            {
                if (w.PlayerCountry != "RUS")
                    Sim.Politics.PoliticsActions.PlayAs(w, "RUS");
                var sheet = new BudgetSheet(w.Data, BudgetSnapshot.Capture(w)!);
                sheet.SetPayment(SocialPayments.Pension, 35_000 / Money.Local(w.Data, "RUB").PerUnit);
                BudgetActions.Edit(w, "RUS", sheet.Spending, sheet.Taxes, sheet.Payments);
            });
            GameSettings.Currency = currency;
            OpenBudget();
        }
        return
        [
            ("131_budget_pension" + suffix, () => { Prepare(Money.OwnCurrency); _budget.SelectGroup("social"); }),
            ("132_budget_dollars" + suffix, () => { Prepare("USD"); _budget.SelectGroup("social"); }),
            ("133_budget_revenue" + suffix, () => { Prepare(Money.OwnCurrency); _budget.SelectGroup("people", spending: false); }),
        ];
    }
}
