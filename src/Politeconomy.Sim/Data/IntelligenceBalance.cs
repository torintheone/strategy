namespace Politeconomy.Sim.Data;

/// <summary>
/// Разведка из data/balance.json (раздел intelligence): сила службы, агентурные сети, контрразведка, сбор сведений и
/// проверка министров. MODEL.md, «Разведка».
/// </summary>
public sealed class IntelligenceBalance
{
    /// <summary>
    /// Обычный бюджет службы, % ВВП (он уже внутри статьи «Полиция и безопасность»), и во сколько раз он другой при каждом
    /// решении игрока. Деньги службы переводятся в силу логарифмом: BudgetLow долл. в год — 0, BudgetHigh — 1.
    /// </summary>
    public double BudgetShare { get; init; } = 0.1;
    public IReadOnlyList<double> Funding { get; init; } = [0.5, 1, 2, 4];
    public double BudgetLow { get; init; } = 1e6;
    public double BudgetHigh { get; init; } = 5e10;

    /// <summary>Сила службы = 100 × деньги × (TechBase + (1 − TechBase) × технологии) × (1 + Director × (компетентность − 50) / 50).</summary>
    public double TechBase { get; init; } = 0.6;
    public double Director { get; init; } = 0.3;

    /// <summary>Упор службы: множители роста сетей и контрразведки — agents, balanced, counter.</summary>
    public IReadOnlyList<double> FocusNetworks { get; init; } = [1.4, 1, 0.6];
    public IReadOnlyList<double> FocusCounter { get; init; } = [0.7, 1, 1.35];

    /// <summary>Контрразведка: к силе службы прибавка гибридного режима и диктатуры; за месяц — доля CounterSpeed разрыва.</summary>
    public double CounterHybrid { get; init; } = 7;
    public double CounterAuthoritarian { get; init; } = 15;
    public double CounterSpeed { get; init; } = 0.15;

    /// <summary>С какой силы службы доступны вторая, третья и четвёртая приоритетные страны.</summary>
    public IReadOnlyList<double> SlotService { get; init; } = [20, 40, 65];

    /// <summary>
    /// Рост сети в приоритетной стране за месяц = Grow × сила / 50 × √(финансирование) × упор × 2 / (1 + приоритетов) ×
    /// открытость (OpenBase + OpenScale × демократия / 100) × соседство (Border или Subregion) ×
    /// (1 − CounterSlow × контрразведка / 100) × (1 − сеть / 100). Без приоритета сеть теряет Decay в месяц.
    /// </summary>
    public double Grow { get; init; } = 4;
    public double OpenBase { get; init; } = 0.6;
    public double OpenScale { get; init; } = 0.7;
    public double Border { get; init; } = 1.4;
    public double Subregion { get; init; } = 1.2;
    public double CounterSlow { get; init; } = 0.6;
    public double Decay { get; init; } = 0.02;

    /// <summary>Сети на старте: Start × сила / 50 × (0,6–1,4) × (1 − CounterSlow × контрразведка / 100).</summary>
    public double Start { get; init; } = 22;

    /// <summary>Контрразведка раскрывает сеть от CatchMin за месяц с вероятностью Catch × контрразведка / 100 × (0,3 + сеть / 100); сеть теряет CatchLoss.</summary>
    public double Catch { get; init; } = 0.06;
    public double CatchMin { get; init; } = 8;
    public double CatchLoss { get; init; } = 0.35;

    /// <summary>
    /// ИИ раз в год выбирает приоритеты: важность = −отношения + AiPower × мощь + AiBorder соседу, не ниже AiMin. Служба слабее
    /// AiGlobal следит только за соседями и недругами (отношения ниже −AiHostile).
    /// </summary>
    public double AiPower { get; init; } = 0.6;
    public double AiBorder { get; init; } = 15;
    public double AiMin { get; init; } = 5;
    public double AiGlobal { get; init; } = 60;
    public double AiHostile { get; init; } = 15;

    /// <summary>
    /// Сбор сведений: нужна сеть CollectNetwork, идёт CollectMonths месяцев (сеть от FastNetwork — на месяц меньше),
    /// не больше CollectMax сразу. Раскрытие — Expose × контрразведка / 50 × (1 − сеть / 100), от ExposeMin до ExposeMax;
    /// иначе удача — SuccessBase + SuccessNetwork × сеть / 100. Раскрыли: отношения − ExposeRelations, сеть теряет ExposeLoss.
    /// Разделы досье открываются при сети DossierLevels.
    /// </summary>
    public double CollectNetwork { get; init; } = 10;
    public int CollectMonths { get; init; } = 3;
    public double FastNetwork { get; init; } = 50;
    public int CollectMax { get; init; } = 2;
    public double Expose { get; init; } = 0.2;
    public double ExposeMin { get; init; } = 0.02;
    public double ExposeMax { get; init; } = 0.5;
    public double SuccessBase { get; init; } = 0.65;
    public double SuccessNetwork { get; init; } = 0.6;
    public double ExposeRelations { get; init; } = 6;
    public double ExposeLoss { get; init; } = 0.4;
    public IReadOnlyList<double> DossierLevels { get; init; } = [10, 25, 40];
    /// <summary>Через сколько месяцев досье считается устаревшим.</summary>
    public int DossierMonths { get; init; } = 12;

    /// <summary>
    /// Насколько власти приукрашивают официальные цифры: гибридный режим и диктатура, плюс OfficialCorruption × (коррупция − 50) / 50,
    /// если коррупция выше 50 (у демократии — честно).
    /// </summary>
    public double OfficialHybrid { get; init; } = 0.12;
    public double OfficialAuthoritarian { get; init; } = 0.22;
    public double OfficialCorruption { get; init; } = 0.1;

    /// <summary>
    /// Проверка министра: VetMonths месяцев, одна за раз, того же министра — не чаще раза в VetCooldown. Правду находит с
    /// вероятностью VetBase + VetCounter × контрразведка / 100 (не больше 0,97); министр узнаёт о ней с вероятностью VetLeak
    /// (директор с лояльностью ниже 35 — вдвое чаще), его лояльность − VetLoyalty.
    /// </summary>
    public int VetMonths { get; init; } = 2;
    public int VetCooldown { get; init; } = 12;
    public double VetBase { get; init; } = 0.55;
    public double VetCounter { get; init; } = 0.6;
    public double VetLeak { get; init; } = 0.3;
    public double VetLoyalty { get; init; } = 10;
}
