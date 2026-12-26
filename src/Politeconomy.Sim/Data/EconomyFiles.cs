namespace Politeconomy.Sim.Data;

// Справочники экономики: валюты, отрасли, статьи бюджета. Поля описаны в data/README.md.

public sealed record CurrenciesFile(IReadOnlyList<CurrencyRecord> Currencies);

/// <summary>
/// Валюта. Regime: float — плавающий курс и своя ставка; peg — курс и ставка следуют за валютой Anchor.
/// Валюта, которой нет в файле, считается плавающей. PerUsd — единиц за доллар на старте, Symbol — знак,
/// Shared — валюту можно выбрать общей для показа сумм всех стран.
/// </summary>
public sealed record CurrencyRecord(
    string Id,
    string Name,
    string Regime,
    string? Anchor = null,
    bool Reserve = false,
    string? Bank = null,
    double PerUsd = 1,
    string? Symbol = null,
    bool Shared = false);

public sealed record IndustriesFile(IReadOnlyList<IndustryRecord> Industries);

/// <summary>
/// Отрасль. Sector — часть ВВП по Всемирному банку (agriculture, industry, services);
/// Kind — commodity, manufactured, service или public. Alpha — доля капитала в доходе.
/// </summary>
public sealed record IndustryRecord(
    string Id,
    string Name,
    string Sector,
    string Kind,
    double Cycle,
    double Alpha,
    double Depreciation,
    IReadOnlyList<double> Skills,
    IReadOnlyDictionary<string, double>? ManufacturingShare = null,
    double? ServicesShare = null,
    bool MarketService = false);

public sealed record BudgetFile(
    IReadOnlyList<RevenueRecord> Revenues,
    IReadOnlyList<SpendingRecord> Spending,
    IReadOnlyList<BudgetGroupRecord> RevenueGroups,
    IReadOnlyList<BudgetGroupRecord> SpendingGroups,
    IReadOnlyList<PaymentRecord> Payments,
    IReadOnlyDictionary<string, StartPensionRecord> StartPensions);

/// <summary>Группа статей на экране бюджета.</summary>
public sealed record BudgetGroupRecord(string Id, string Name, IReadOnlyList<string> Items);

/// <summary>
/// Выплата людям внутри статьи «Пенсии и пособия». Recipients — кто получает (для подписи), Share — какую часть денег,
/// достающихся этим получателям по модели, составляет сама выплата, Law — эффект закона, который её меняет.
/// </summary>
public sealed record PaymentRecord(string Id, string Name, string Recipients, double Share, string? Law = null);

/// <summary>Средняя пенсия в месяц на старте, в валюте страны.</summary>
public sealed record StartPensionRecord(double Value, int Year, string Source);

/// <summary>Статья доходов: от какой базы считается и насколько чувствительна к циклу.</summary>
public sealed record RevenueRecord(
    string Id,
    string Name,
    string Base,
    double Elasticity,
    IReadOnlyDictionary<string, double> Shares);

/// <summary>
/// Статья расходов, её типичная доля в расходах без процентов по группам дохода и классы, которые выигрывают
/// от неё и следят за ней при голосовании о бюджете (Supporters).
/// </summary>
public sealed record SpendingRecord(
    string Id,
    string Name,
    IReadOnlyDictionary<string, double> Shares,
    IReadOnlyList<string>? Supporters = null);
