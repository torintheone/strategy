namespace Politeconomy.Sim.Data;

// Чем живут регионы (data/region_economy.json). Смысл полей — в _comment файла и в MODEL.md, «Регионы: доход, работа, настроение».

public sealed record RegionEconomyFile(
    IReadOnlyList<RegionIndustryRecord> Industries,
    IReadOnlyList<RegionProgramRecord> Programs,
    IReadOnlyList<RegionSupportRecord> Support,
    IReadOnlyList<RegionProfileRecord> Regions,
    ClosuresRecord Closures);

/// <summary>Где обычно размещается отрасль: тяга к густонаселённым местам, неравномерность, во сколько раз её больше в столице.</summary>
public sealed record RegionIndustryRecord(string Id, double Urban, double Spread, double Capital);

/// <summary>Известный регион: доход на жителя к среднему по стране и отрасли, которыми он известен (главная — первой).</summary>
public sealed record RegionProfileRecord(string Id, double Income, IReadOnlyList<string> Main);

/// <summary>
/// Помощь региону: статья бюджета, срок, цена в год (доля дохода региона) и что она даёт к концу срока — безработица (п. п.),
/// доход (доля) и настроение (пункты, сразу); Keep — какая часть перемен останется потом.
/// </summary>
public sealed record RegionProgramRecord(string Id, string Name, string Text, string Item, int Months, double Cost,
    double Unemployment, double Income, double Mood, double Keep);

/// <summary>Как богатые регионы помогают бедным: Equal — степень, с которой неравенство регионов доходит до людей; Cost — % ВВП; Growth — п. п. роста.</summary>
public sealed record RegionSupportRecord(string Id, string Name, string Text, double Equal, double Cost, double Growth);

/// <summary>Коэффициенты регионов из data/balance.json (раздел regions).</summary>
public sealed class RegionsBalance
{
    /// <summary>Во сколько раз больше обычного отрасли, которыми регион известен (по порядку), и добывающей отрасли, которой он не известен.</summary>
    public IReadOnlyList<double> Main { get; init; } = [4, 3, 2.2, 1.8];
    public double MainEverywhere { get; init; } = 0.3;
    public double MiningIncome { get; init; } = 2;
    public double NoDeposit { get; init; } = 0.1;
    /// <summary>Оценка дохода региона, о котором нет данных: густонаселённость, столица, добыча, случайная часть.</summary>
    public double DensityScale { get; init; } = 1.5;
    public double IncomeDensity { get; init; } = 0.12;
    public double IncomeCapital { get; init; } = 0.4;
    public double IncomeResource { get; init; } = 0.8;
    public double IncomeSpread { get; init; } = 0.12;
    /// <summary>Свои хорошие и плохие годы региона: разброс выпуска.</summary>
    public double LocalSwing { get; init; } = 0.025;
    /// <summary>Безработица: бедность региона (степень), случайная часть, спад местных отраслей (за год и с начала игры), пределы к средней по стране.</summary>
    public double JobsPoverty { get; init; } = 0.4;
    public double JobsSpread { get; init; } = 0.15;
    public double JobsTrend { get; init; } = 30;
    public double JobsGrowth { get; init; } = 6;
    public double JobsMin { get; init; } = 0.3;
    public double JobsMax { get; init; } = 3.5;
    /// <summary>Сколько пунктов снимают с безработицы свои заводы — не больше SiteMax.</summary>
    public double SiteMax { get; init; } = 5;
    /// <summary>Местные отрасли сравниваются со своим средним за TrendMonths месяцев.</summary>
    public double TrendMonths { get; init; } = 12;
    /// <summary>Настроение региона: вес причин и предел каждой.</summary>
    public double MoodIncome { get; init; } = 14;
    public double MoodJobs { get; init; } = 1.2;
    public double MoodTrend { get; init; } = 70;
    public double MoodHarm { get; init; } = 4;
    public double MoodVote { get; init; } = 3;
    public double MoodWar { get; init; } = 15;
    public double MoodMax { get; init; } = 14;
    /// <summary>Поездка главы страны: настроение, раз во сколько месяцев; как быстро забывают добро и теряются рабочие места (доля в месяц).</summary>
    public double VisitMood { get; init; } = 6;
    public int VisitMonths { get; init; } = 3;
    public double GoodwillDecay { get; init; } = 0.95;
    public double GoodwillMax { get; init; } = 20;
    public double JobsDecay { get; init; } = 0.99;
    /// <summary>Программ сразу; предел прибавки дохода от программ; какая часть местного роста доходит до страны.</summary>
    public int ProgramLimit { get; init; } = 4;
    public double IncomeMax { get; init; } = 0.25;
    public double GrowthShare { get; init; } = 0.5;
    /// <summary>Помощь бедным регионам можно менять раз в SupportMonths месяцев.</summary>
    public int SupportMonths { get; init; } = 12;
    /// <summary>Предупреждение в журнале: настроение ниже AlertBelow; следующее об этом регионе — когда оно поднимется выше AlertReset и снова упадёт.</summary>
    public double AlertBelow { get; init; } = 30;
    public double AlertReset { get; init; } = 38;
    /// <summary>Сколько январей хранит история региона.</summary>
    public int HistoryYears { get; init; } = 40;
}
