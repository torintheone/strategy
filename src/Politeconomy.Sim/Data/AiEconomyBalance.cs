namespace Politeconomy.Sim.Data;

/// <summary>Хозяйство стран под управлением ИИ из data/balance.json (раздел ai_economy). MODEL.md, «ИИ стран: хозяйство».</summary>
public sealed class AiEconomyBalance
{
    /// <summary>Раз во сколько месяцев правительство думает о поставках, компаниях и стройках.</summary>
    public int SupplyMonths { get; init; } = 12;
    public int CompanyMonths { get; init; } = 12;
    public int SiteMonths { get; init; } = 36;

    /// <summary>Поставки: договор нужен, если ввоз товара без договоров — от SupplyNeed ВВП; покупок по договорам — не больше SupplyMax.</summary>
    public double SupplyNeed { get; init; } = 0.004;
    public int SupplyMax { get; init; } = 3;

    /// <summary>
    /// Сделки с компаниями: взгляды правящей партии дальше Lean от центра (доля) — раз в год с вероятностью DealChance × сила взглядов;
    /// в долговом кризисе — продажа с вероятностью CrisisSale. Отбирают без выплаты только недемократии левее TakeLean. Выкуп — не дороже BuyMax ВВП.
    /// </summary>
    public double Lean { get; init; } = 0.3;
    public double TakeLean { get; init; } = 0.5;
    public double DealChance { get; init; } = 0.12;
    public double CrisisSale { get; init; } = 0.25;
    public double BuyMax { get; init; } = 0.01;
    /// <summary>Сколькими крупнейшими государственными компаниями правительство занимается само.</summary>
    public int Managed { get; init; } = 2;
    /// <summary>С какого приоритета роста (доля) оно вкладывает в них деньги.</summary>
    public double InvestGrowth { get; init; } = 0.3;

    /// <summary>Стройки: не дороже SiteCost ВВП, не больше SiteMax за игру; при долге выше SiteDebt ВВП — только силами инвестора; приоритет роста от SiteGrowth.</summary>
    public double SiteCost { get; init; } = 0.01;
    public int SiteMax { get; init; } = 6;
    public double SiteDebt { get; init; } = 0.9;
    public double SiteGrowth { get; init; } = 0.2;
    /// <summary>Нехватка электричества (доля спроса), при которой вместо завода строят станцию.</summary>
    public double SiteShortage { get; init; } = 0.01;

    /// <summary>
    /// Помощь своим регионам: раз в RegionMonths месяцев, сразу не больше RegionMax программ, каждая не дороже RegionCost % ВВП в год, при долге
    /// до RegionDebt ВВП. Помогают, если в регионе начался протест или он хуже страны: настроение ниже на RegionMood, безработица выше в RegionJobs раз и на RegionJobsGap п. п.
    /// </summary>
    public int RegionMonths { get; init; } = 24;
    public int RegionMax { get; init; } = 2;
    public double RegionCost { get; init; } = 0.08;
    public double RegionDebt { get; init; } = 1;
    public double RegionMood { get; init; } = 6;
    public double RegionJobs { get; init; } = 1.3;
    public double RegionJobsGap { get; init; } = 1.5;
}
