namespace Politeconomy.Sim.Data;

/// <summary>
/// Вокруг фронта из data/balance.json (раздел war_support): командующий, помощь чужой войне и блокада, учения и базы,
/// приказы ИИ на войне. MODEL.md, «Вокруг фронта».
/// </summary>
public sealed class WarSupportBalance
{
    /// <summary>
    /// Командующий: сила его стороны в боях × (1 + Talent × (талант − 50) / 50). Новый командующий: талант, лояльность,
    /// амбиции — среднее ± разброс; известность — от FameStart[0] до FameStart[1].
    /// </summary>
    public double Talent { get; init; } = 0.2;
    public double TalentMean { get; init; } = 50;
    public double TalentSpread { get; init; } = 15;
    public double LoyaltyMean { get; init; } = 65;
    public double LoyaltySpread { get; init; } = 12;
    public double AmbitionMean { get; init; } = 40;
    public double AmbitionSpread { get; init; } = 20;
    public IReadOnlyList<double> FameStart { get; init; } = [15, 40];
    public IReadOnlyList<int> Age { get; init; } = [48, 63];

    /// <summary>
    /// Известность: взятый регион + FameCapture командующему главной стороны, потерянный — − FameLoss; в мире каждый месяц
    /// FameDecay обратно к FameBase. Лояльность каждый месяц сдвигается на LoyaltyDrift разрыва к лояльности армии, а
    /// известный (выше FameAmbition) и честолюбивый — ещё теряет AmbitionDrift × (известность − FameAmbition) / 50 × амбиции / 100.
    /// </summary>
    public double FameCapture { get; init; } = 4;
    public double FameLoss { get; init; } = 3;
    public double FameDecay { get; init; } = 0.5;
    public double FameBase { get; init; } = 30;
    public double LoyaltyDrift { get; init; } = 0.03;
    public double FameAmbition { get; init; } = 50;
    public double AmbitionDrift { get; init; } = 1.2;

    /// <summary>
    /// Опасность командующего (0–1): (известность − DangerFame) / (100 − DangerFame) × (DangerLoyalty − лояльность) /
    /// DangerLoyalty × (0,5 + амбиции / 100), не больше 1. Вероятность военного переворота + military_coup × склонность ×
    /// CoupDanger × опасность; при перевороте опасный (от JuntaDanger) командующий сам возглавляет хунту.
    /// </summary>
    public double DangerFame { get; init; } = 55;
    public double DangerLoyalty { get; init; } = 50;
    public double CoupDanger { get; init; } = 3;
    public double JuntaDanger { get; init; } = 0.3;

    /// <summary>
    /// Сменить командующего (не чаще раза в ReplaceMonths): известный уходит обиженным — одобрение силовиков −
    /// ReplaceSecurity × (известность − ReplaceFame), популярность главы − ReplacePopularity × то же / 10.
    /// Наградить (не чаще раза в RewardMonths): лояльность + RewardLoyalty, известность + RewardFame, цена RewardCost % ВВП.
    /// </summary>
    public int ReplaceMonths { get; init; } = 3;
    public double ReplaceFame { get; init; } = 40;
    public double ReplaceSecurity { get; init; } = 0.25;
    public double ReplacePopularity { get; init; } = 0.5;
    public int RewardMonths { get; init; } = 6;
    public double RewardLoyalty { get; init; } = 12;
    public double RewardFame { get; init; } = 5;
    public double RewardCost { get; init; } = 0.02;

    /// <summary>
    /// Поставки оружия: получатель каждый месяц получает оснащения на ArmsShare годовых военных расходов дарителя / 12,
    /// даритель тратит на оборону + ArmsSpending % ВВП. Добровольцы: VolunteersCommit силы дарителя воюет за получателя,
    /// даритель теряет VolunteersLoss × war.soldier_loss × VolunteersCommit своих солдат в месяц, его усталость +
    /// VolunteersExhaustion в месяц. Блокада — нужна сила не меньше BlockadeRatio × силы противника: у него рост +
    /// BlockadeGrowth п. п., премия за риск + BlockadeSpread, оснащение − BlockadeEquipment в год; у дарителя оборона +
    /// BlockadeSpending % ВВП. Отношения с противником − *Relations, с получателем + половина.
    /// </summary>
    public double ArmsShare { get; init; } = 0.3;
    public double ArmsSpending { get; init; } = 0.2;
    public double ArmsRelations { get; init; } = 8;
    public double VolunteersCommit { get; init; } = 0.05;
    public double VolunteersLoss { get; init; } = 0.5;
    public double VolunteersExhaustion { get; init; } = 0.3;
    public double VolunteersRelations { get; init; } = 12;
    public double BlockadeRatio { get; init; } = 1;
    public double BlockadeGrowth { get; init; } = -0.8;
    public double BlockadeSpread { get; init; } = 0.6;
    public double BlockadeEquipment { get; init; } = 0.2;
    public double BlockadeSpending { get; init; } = 0.15;
    public double BlockadeRelations { get; init; } = 15;

    /// <summary>
    /// Учения у границы соседа: ExerciseMonths месяцев, разово ExerciseCost % ВВП; у нас боевой дух + ExerciseMorale,
    /// популярность главы + ExercisePopularity; у соседа премия за риск + ExerciseSpread, отношения − ExerciseRelations;
    /// у того же соседа — не чаще раза в ExerciseCooldown месяцев.
    /// </summary>
    public int ExerciseMonths { get; init; } = 2;
    public double ExerciseCost { get; init; } = 0.05;
    public double ExerciseMorale { get; init; } = 5;
    public double ExercisePopularity { get; init; } = 1;
    public double ExerciseSpread { get; init; } = 0.3;
    public double ExerciseRelations { get; init; } = 8;
    public int ExerciseCooldown { get; init; } = 12;

    /// <summary>
    /// База у союзника (военный блок или союз, отношения от BaseMinRelations): оборона + BaseCost % ВВП в год, отношения с
    /// хозяином + BaseRelations в год; страны, у которых с хозяином отношения ниже нуля, — разово − BaseRivals. На войне
    /// хозяина гарнизон воюет за него долей главной стороны (war.commit_main вместо commit_ally).
    /// </summary>
    public double BaseCost { get; init; } = 0.1;
    public double BaseMinRelations { get; init; } = 30;
    public double BaseRelations { get; init; } = 3;
    public double BaseRivals { get; init; } = 5;

    /// <summary>
    /// ИИ на войне: сторона слабее противника (сила ниже AiDefendRatio его силы) и уставшая (усталость главной страны от
    /// AiDefendExhaustion) держит оборону, иначе наступает; главного удара не выбирает. Занято больше AiGeneralOccupied
    /// своей земли — всеобщая мобилизация. Командующего меняет, если тот опасен (от AiReplaceDanger) или бездарен
    /// (талант ниже AiReplaceTalent, известность ниже AiReplaceFame и регионов потеряно больше, чем взято).
    /// </summary>
    public double AiDefendRatio { get; init; } = 0.6;
    public double AiDefendExhaustion { get; init; } = 30;
    public double AiGeneralOccupied { get; init; } = 0.05;
    public double AiReplaceDanger { get; init; } = 0.6;
    public double AiReplaceTalent { get; init; } = 35;
    public double AiReplaceFame { get; init; } = 20;

    /// <summary>
    /// Военное положение ИИ вводит, если занято больше AiMartialOccupied своей земли или усталость от AiMartialExhaustion.
    /// Учения: раз в месяц с вероятностью AiExerciseChance × приоритет «сила» — у границы самого враждебного соседа с
    /// отношениями ниже AiExerciseBelow. База: у союзника с отношениями от AiBaseRelations, у которого есть сосед с
    /// отношениями ниже AiBaseThreat, — держава из первых AiBaseRank по мощи, не больше AiBases баз, решение раз в AiBaseMonths.
    /// </summary>
    public double AiMartialOccupied { get; init; } = 0.1;
    public double AiMartialExhaustion { get; init; } = 45;
    public double AiExerciseChance { get; init; } = 0.1;
    public double AiExerciseBelow { get; init; } = -40;
    public double AiBaseRelations { get; init; } = 45;
    public double AiBaseThreat { get; init; } = -40;
    public int AiBaseRank { get; init; } = 10;
    public int AiBases { get; init; } = 2;
    public int AiBaseMonths { get; init; } = 60;
}
