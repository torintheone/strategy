using Politeconomy.Sim.Budget;
using Politeconomy.Sim.Economy;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Laws;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Save;
using Politeconomy.Sim.Society;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Tests;

/// <summary>Бюджет в точных суммах: валюты, пенсии и пособия.</summary>
public class BudgetMoneyTests
{
    static Simulation Play(string country, ulong seed = 3)
    {
        var sim = GameSetup.NewGame(TestData.Game, seed).Simulation;
        sim.World.PlayerCountry = country;
        return sim;
    }

    static double PerUsd(string code) => TestData.Game.Currencies.Currencies.First(c => c.Id == code).PerUsd;

    static ClassIncome.Flows Flows(World world, string id) =>
        ClassIncome.Compute(world.Data, world.Data.Classes.Classes, world.Economy![id], world.Economy, SocietyModel.Compose(world, world[id]),
            key => LawModel.Effect(world, id, key), SocialPayments.Shift(world, id));

    [Fact]
    public void EveryCountryHasPlausiblePayments()
    {
        var world = Play("RUS").World;
        Assert.InRange(SocialPayments.Compute(world, "RUS", [])!.Monthly[0] * PerUsd("RUB"), 26_000, 28_500);
        Assert.InRange(SocialPayments.Compute(world, "USA", [])!.Monthly[0], 1_950, 2_200);
        foreach (var country in world.Countries)
        {
            var plan = SocialPayments.Compute(world, country.Id, [])!;
            var e = world.Economy![country.Id];
            var social = ClassIncome.Revenues(world.Data, e).SocialSpending;
            Assert.All(plan.Monthly, x => Assert.True(double.IsFinite(x) && x >= 0, country.Id));
            var total = plan.Monthly.Select((x, i) => x * 12 * plan.Recipients[i]).Sum();
            Assert.True(total <= social * 1.0001, $"{country.Id}: выплаты {total / e.NominalGdp:P2} ВВП больше статьи {social / e.NominalGdp:P2}");
        }
    }

    [Fact]
    public void PensionOf21000RublesIsAdoptedExactlyAndHoldsUntilJanuary()
    {
        var sim = Play("RUS");
        var world = sim.World;
        sim.RunUntil(new DateOnly(2026, 2, 2));
        var rub = PerUsd("RUB");
        var sheet = new BudgetSheet(world.Data, BudgetSnapshot.Capture(world)!);
        var before = sheet.Outlay(0);
        var old = sheet.Payment(0);
        sheet.SetPayment(0, 21_000 / rub);
        var recipients = SocialPayments.Compute(world, "RUS", [])!.Recipients[0];
        Assert.Equal(before + (21_000 / rub - old) * 12 * recipients, sheet.Outlay(0), before * 1e-9);
        var pensions = Flows(world, "RUS").Transfers[ClassIds.Pensioners];

        Assert.True(BudgetActions.Edit(world, "RUS", sheet.Spending, sheet.Taxes, sheet.Payments));
        Assert.True(world.Budgets!["RUS"].Forecast!.IncomeChange[ClassIds.Pensioners] < 0, "пенсию срезали — пенсионеры беднее");
        BudgetActions.SubmitAmendment(world, "RUS");
        sim.RunUntil(new DateOnly(2026, 3, 2));
        Assert.Contains(world.Journal, x => x.Country == "RUS" && x.Text.Contains($"Пенсия — 21{Fmt.Nbsp}000{Fmt.Nbsp}₽ в месяц"));
        Assert.True(Flows(world, "RUS").Transfers[ClassIds.Pensioners] < pensions);
        sim.RunUntil(new DateOnly(2026, 12, 2));
        Assert.Equal(21_000, BudgetSnapshot.Capture(world)!.Payments[0].Current * rub, 6);

        sim.RunUntil(new DateOnly(2027, 1, 2));
        var indexed = BudgetSnapshot.Capture(world)!.Payments[0].Current * rub;
        Assert.InRange(indexed, 21_000, 21_000 * 1.3);
        Assert.NotEqual(21_000, indexed);
    }

    [Fact]
    public void HigherPensionRaisesPensionersIncomeAndSpending()
    {
        var world = Play("BRA").World;
        var sheet = new BudgetSheet(world.Data, BudgetSnapshot.Capture(world)!);
        var balance = sheet.Balance;
        sheet.SetPayment(0, sheet.Payment(0) * 1.5);
        Assert.True(sheet.Balance < balance);
        BudgetActions.Edit(world, "BRA", sheet.Spending, sheet.Taxes, sheet.Payments);
        var forecast = world.Budgets!["BRA"].Forecast!;
        Assert.True(forecast.IncomeChange[ClassIds.Pensioners] > 0.02, $"{forecast.IncomeChange[ClassIds.Pensioners]:P1}");
        Assert.Equal(sheet.Balance / sheet.Gdp, forecast.Balance, 6);
    }

    [Fact]
    public void SumsConvertBothWays()
    {
        var world = Play("DEU").World;
        var sheet = new BudgetSheet(world.Data, BudgetSnapshot.Capture(world)!);
        var health = 1;
        sheet.SetOutlay(health, sheet.Outlay(health) * 1.1);
        sheet.SetRevenue(2, sheet.Revenue(2) * 1.05);
        BudgetActions.Edit(world, "DEU", sheet.Spending, sheet.Taxes, sheet.Payments);
        var again = new BudgetSheet(world.Data, BudgetSnapshot.Capture(world)!);
        Assert.Equal(sheet.Outlay(health), again.Outlay(health), sheet.Outlay(health) * 1e-9);
        Assert.Equal(sheet.OutlayNow(health) * 1.1, again.Outlay(health), sheet.Outlay(health) * 1e-9);
        Assert.Equal(sheet.RevenueNow(2) * 1.05, again.Revenue(2), sheet.Revenue(2) * 1e-9);
        // Статью нельзя сделать меньше выплат, которые из неё платят.
        again.SetOutlay(0, 0);
        Assert.Equal(again.OutlayMin(0), again.Outlay(0), again.OutlayMin(0) * 1e-9);
        Assert.True(again.OtherSocial < again.Outlay(0) * 1e-6);
    }

    [Fact]
    public void AmountsShowInOwnOrSharedCurrency()
    {
        var data = TestData.Game;
        var rates = new Dictionary<string, double> { ["RUB"] = 2, ["USD"] = 1, ["EUR"] = 1 };
        var usd = PerUsd("RUB");
        Assert.Equal($"21{Fmt.Nbsp}000{Fmt.Nbsp}₽", Money.Of(data, rates, "RUB", Money.OwnCurrency).Exact(21_000 / usd));
        // Рубль подешевел вдвое — в долларах сумма вдвое меньше.
        Assert.Equal($"500{Fmt.Nbsp}$", Money.Of(data, rates, "RUB", "USD").Exact(1000));
        Assert.Equal(2 * usd, Money.Of(data, rates, "EUR", "RUB").PerUnit, 9);
        Assert.Equal(2 * usd, Money.OfUsd(data, rates, "RUB", Money.OwnCurrency).PerUnit, 9);
        Assert.Equal($"8,42{Fmt.Nbsp}трлн{Fmt.Nbsp}$", Money.Local(data, "USD").Big(8.42e12));
        Assert.Equal((1e9, $"млрд{Fmt.Nbsp}$"), Money.Local(data, "USD").Unit(7e12));
        Assert.Equal(21000.5, Money.Parse($"21{Fmt.Nbsp}000,5"));
        Assert.Null(Money.Parse("много"));
        Assert.Null(Money.Parse("-5"));
    }

    [Fact]
    public void OldSaveGetsPaymentsAndChosenPensionIsSaved()
    {
        var world = Play("RUS").World;
        var expected = world.Economy!["RUS"].PaymentRate.ToArray();
        world.Economy["RUS"].PaymentRate = [];
        world.Economy["RUS"].PaymentAmount = [300, null, null];
        var path = Path.Combine(Path.GetTempPath(), $"payments-{Guid.NewGuid():N}.save");
        try
        {
            SaveGame.Write(world, path);
            var loaded = GameSetup.Load(TestData.Game, path).World.Economy!["RUS"];
            Assert.Equal(expected[0], loaded.PaymentRate[0], 9);
            Assert.Equal([300, null, null], loaded.PaymentAmount);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
