namespace Politeconomy.Sim.Data;

// Инфраструктура и стройки. Поля описаны в data/README.md, смысл — в MODEL.md, «Инфраструктура и стройки».

public sealed record InfrastructureFile(
    IReadOnlyList<InfrastructureRecord> Types,
    IReadOnlyList<ProjectRecord> Projects,
    IReadOnlyList<string> Lenders);

/// <summary>
/// Вид инфраструктуры. Post — какое ведомство за него отвечает; Budget — из какой статьи расходов его содержат и
/// строят (null — частные деньги); Stock — сколько он стоит (% ВВП); Wear — износ в год без обслуживания;
/// BuildYears — срок стройки; Households — доля населения в нагрузке; Default и Weights — кто его нагружает
/// (вес отрасли, по умолчанию Default); Driver — особая нагрузка: trade (внешняя торговля), power (спрос на
/// электричество); Coast — только у стран с выходом к морю.
/// </summary>
public sealed record InfrastructureRecord(
    string Id,
    string Name,
    string Post,
    string? Budget,
    double Stock,
    double Wear,
    double BuildYears,
    double Households,
    double Default,
    IReadOnlyDictionary<string, double> Weights,
    string? Driver = null,
    bool Coast = false);

/// <summary>
/// Стройка, которую может начать игрок. Type — вид инфраструктуры или Plant — тип электростанции; Kind — capacity
/// (новая мощность) или repair (ремонт: состояние); Gain — прибавка: доля мощности, состояния или — у станций — доля
/// нужной выработки; Months — срок (у станций — срок стройки типа); MinIncome — с какой группы дохода доступна.
/// Industry и Branch — завод или шахта: какая отрасль и направление (companies.json) растут; CostBn — цена обычного размера,
/// млрд долл. Станции, заводы и шахты строят в выбранной области: Icon — значок на карте, Harm — насколько объект мешает
/// жить соседям (0–1), Deposit — нужны запасы сырья.
/// </summary>
public sealed record ProjectRecord(
    string Id,
    string Name,
    string Description,
    double Gain,
    string? Type = null,
    string? Plant = null,
    string Kind = "capacity",
    double Months = 0,
    int MinIncome = 0,
    string? Industry = null,
    string? Branch = null,
    double CostBn = 0,
    string? Icon = null,
    double Harm = 0,
    bool Deposit = false)
{
    /// <summary>Объект стоит в определённой области (станция, завод, шахта), а не строится по всей стране.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Placed => Plant != null || Industry != null;
}

// Коэффициенты инфраструктуры из data/balance.json (раздел infrastructure). Списки из четырёх чисел — по группам дохода.

public sealed class InfrastructureBalance
{
    /// <summary>Запас мощности на старте и цель стройки.</summary>
    public IReadOnlyList<double> Reserve { get; init; } = [0.05, 0.08, 0.12, 0.15];
    /// <summary>Состояние на старте (доля от нового).</summary>
    public IReadOnlyList<double> Condition { get; init; } = [0.6, 0.7, 0.8, 0.85];
    public double ConditionMin { get; init; } = 0.3;
    /// <summary>Нагрузка населения растёт с доходом на душу в степени HouseholdIncome.</summary>
    public double HouseholdIncome { get; init; } = 0.5;
    /// <summary>Стройка: как в энергетике (недостаток мощности — за ReserveMonths, стройки — за PipelineMonths, в год — не больше BuildMax × деньги).</summary>
    public double ReserveMonths { get; init; } = 24;
    public double PipelineMonths { get; init; } = 24;
    public double BuildMax { get; init; } = 0.1;
    public double GrowthMonths { get; init; } = 24;
    public double GrowthMax { get; init; } = 0.1;
    /// <summary>
    /// Деньги на обслуживание: (доля статьи в бюджете / стартовая, в пределах 1/SpendingRange…SpendingRange)^FundingSpending ×
    /// (весь бюджет к ВВП / стартовый)^FundingTotal; на стройку — ещё × (инвестиции / стартовые)^FundingInvestment × (1 − FundingCorruption × рост коррупции).
    /// </summary>
    public double FundingSpending { get; init; } = 1;
    public double FundingTotal { get; init; } = 0.3;
    public double FundingInvestment { get; init; } = 0.5;
    public double FundingCorruption { get; init; } = 0.01;
    public double SpendingRange { get; init; } = 2;
    public double FundingMin { get; init; } = 0.1;
    public double FundingMax { get; init; } = 3;
    /// <summary>Перегрузка режет выпуск отрасли: InfraCut × (1 − обеспеченность) × вес отрасли / средний, всего не больше CutMax.</summary>
    public double InfraCut { get; init; } = 0.5;
    public double CutMax { get; init; } = 0.3;
    /// <summary>Нехватка водопровода повышает потери от болезней: + WaterHealth × (1 − обеспеченность).</summary>
    public double WaterHealth { get; init; } = 0.5;
    /// <summary>Коррупция в стройках: цена × (1 + ProjectCorruption × (коррупция − CorruptionFree) / 100), срок × (1 + ProjectDelay × …).</summary>
    public double ProjectCorruption { get; init; } = 1;
    public double ProjectDelay { get; init; } = 0.5;
    public double CorruptionFree { get; init; } = 20;
    /// <summary>Ремонт стоит RepairCost от цены новой мощности того же объёма.</summary>
    public double RepairCost { get; init; } = 0.4;
    /// <summary>Концессия: только при коррупции ниже PppMaxCorruption; инвестор берёт PppMargin сверх цены; люди платят за пользование ConcessionYears лет — удовлетворённость −PppMood за процент ВВП цены.</summary>
    public double PppMaxCorruption { get; init; } = 60;
    public double PppMargin { get; init; } = 0.3;
    public double ConcessionYears { get; init; } = 15;
    public double PppMood { get; init; } = 0.5;
    /// <summary>Заводы и станции в областях: размеры (во сколько раз больше обычного), сколько можно строить сразу, не дороже какой доли ВВП.</summary>
    public IReadOnlyList<double> SiteSizes { get; init; } = [0.5, 1, 3];
    public int SiteLimit { get; init; } = 6;
    public double SiteMaxCost { get; init; } = 0.05;
    /// <summary>Сколько мощностей даёт каждый вложенный доллар; какая часть рабочих мест уменьшает безработицу; с какой доли отрасли в ВВП считается, что есть запасы сырья.</summary>
    public double SiteReturn { get; init; } = 1.4;
    public double SiteJobs { get; init; } = 0.5;
    public double SiteDeposit { get; init; } = 0.002;
    /// <summary>Какая часть цены стройки — металл и какая — машины: дорожают они, дорожает и стройка.</summary>
    public double SiteMetal { get; init; } = 0.15;
    public double SiteMachines { get; init; } = 0.25;
    /// <summary>Частному инвестору государство оплачивает эту часть цены завода.</summary>
    public double SiteSubsidy { get; init; } = 0.2;
    /// <summary>Надбавки к цене по месту: безлюдная область (меньше SiteRemoteDensity человек на км²), горы, ГЭС на равнине, нехватка рабочих рук (больше SiteCrowd рабочих мест на жителя).</summary>
    public double SiteRemote { get; init; } = 0.25;
    public double SiteRemoteDensity { get; init; } = 5;
    public double SiteMountains { get; init; } = 0.2;
    public double SiteHydroFlat { get; init; } = 0.5;
    public double SiteHydroMountains { get; init; } = 0.2;
    public double SiteLabor { get; init; } = 0.25;
    public double SiteCrowd { get; init; } = 0.02;
    /// <summary>Недовольство страны, если бы у грязного или опасного объекта обычного размера жили все её люди.</summary>
    public double SiteHarm { get; init; } = 4;
}
