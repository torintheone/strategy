using Politeconomy.Sim.Data;

namespace Politeconomy.Sim.Text;

/// <summary>
/// Показ денег в выбранной валюте. PerUnit — сколько единиц валюты в одной единице модели (местной или долларе — смотря
/// чем создан). Большие суммы — «8,4 трлн ₽», выплаты — точно: «21 000 ₽».
/// </summary>
public sealed record Money(string Code, string Symbol, double PerUnit)
{
    /// <summary>Выбор «валюта своей страны» — остальные значения это коды валют.</summary>
    public const string OwnCurrency = "local";

    /// <summary>Местные единицы страны с валютой currency — в её же валюте.</summary>
    public static Money Local(GameData data, string currency)
    {
        var record = Record(data, currency);
        return new Money(currency, record?.Symbol ?? currency, record?.PerUsd ?? 1);
    }

    /// <summary>
    /// Местные единицы страны с валютой currency — в валюте choice (<see cref="OwnCurrency"/> — в своей).
    /// Rates — нынешние курсы к доллару относительно старта (WorldSnapshot.ExchangeRates).
    /// </summary>
    public static Money Of(GameData data, IReadOnlyDictionary<string, double> rates, string currency, string choice)
    {
        var own = choice == OwnCurrency || choice == currency || Record(data, choice) == null;
        if (own)
            return Local(data, currency);
        var shown = Local(data, choice);
        return shown with { PerUnit = shown.PerUnit * rates.GetValueOrDefault(choice, 1) / rates.GetValueOrDefault(currency, 1) };
    }

    /// <summary>Доллары — в валюте choice, а если выбрана валюта страны — в валюте currency.</summary>
    public static Money OfUsd(GameData data, IReadOnlyDictionary<string, double> rates, string currency, string choice)
    {
        var shown = Local(data, choice == OwnCurrency || Record(data, choice) == null ? currency : choice);
        return shown with { PerUnit = shown.PerUnit * rates.GetValueOrDefault(shown.Code, 1) };
    }

    static CurrencyRecord? Record(GameData data, string id) => data.Currencies.Currencies.FirstOrDefault(c => c.Id == id);

    /// <summary>Крупная сумма: «8,42 трлн ₽».</summary>
    public string Big(double value)
    {
        var v = value * PerUnit;
        var a = Math.Abs(v);
        var (scale, word) = a >= 1e15 ? (1e15, "квадрлн") : a >= 1e12 ? (1e12, "трлн") : a >= 1e9 ? (1e9, "млрд") : a >= 1e6 ? (1e6, "млн") : a >= 1e4 ? (1e3, "тыс.") : (1, "");
        var x = v / scale;
        var decimals = scale == 1 ? 0 : Math.Abs(x) >= 100 ? 0 : Math.Abs(x) >= 10 ? 1 : 2;
        return Fmt.Number(x, decimals) + (word == "" ? "" : Fmt.Nbsp + word) + Fmt.Nbsp + Symbol;
    }

    /// <summary>Выплата одному человеку: «21 000 ₽», а у дорогих валют с копейками.</summary>
    public string Exact(double value) => Fmt.Number(value * PerUnit, Math.Abs(value * PerUnit) >= 100 ? 0 : 2) + Fmt.Nbsp + Symbol;

    /// <summary>
    /// Единица, в которой удобно вводить статьи бюджета: такая, чтобы весь бюджет (total, местные единицы) был от тысячи
    /// единиц — «млрд», «млн». Scale — сколько денег в одной единице.
    /// </summary>
    public (double Scale, string Name) Unit(double total)
    {
        var v = Math.Abs(total * PerUnit);
        var (scale, word) = v >= 1e15 ? (1e12, "трлн") : v >= 1e12 ? (1e9, "млрд") : v >= 1e9 ? (1e6, "млн") : v >= 1e6 ? (1e3, "тыс.") : (1, "");
        return (scale, word == "" ? Symbol : word + Fmt.Nbsp + Symbol);
    }

    /// <summary>Число, которое ввёл игрок: «21 000», «21000,5», «21.5». Null — не число или меньше нуля.</summary>
    public static double? Parse(string text)
    {
        var s = new string(text.Where(c => !char.IsWhiteSpace(c)).Select(c => c == ',' ? '.' : c).ToArray());
        return double.TryParse(s, System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var v) && double.IsFinite(v)
            ? v : null;
    }
}
