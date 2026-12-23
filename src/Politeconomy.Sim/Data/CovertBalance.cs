namespace Politeconomy.Sim.Data;

/// <summary>Тайные операции из data/balance.json (раздел covert); сами операции — в data/operations.json. MODEL.md, «Тайные операции».</summary>
public sealed class CovertBalance
{
    /// <summary>С какой силы службы можно вести вторую и третью операцию сразу; одна и та же операция против той же страны — не чаще раза в CooldownMonths.</summary>
    public IReadOnlyList<double> SlotService { get; init; } = [40, 65];
    public int CooldownMonths { get; init; } = 12;

    /// <summary>Удача = удача операции + SuccessNetwork × (сеть − нужная сеть) / 100 + поправки, до SuccessMax. Раскрытие — не выше ExposeMax. Подкупленный министр: удача + MoleHelp.</summary>
    public double SuccessNetwork { get; init; } = 0.6;
    public double SuccessMax { get; init; } = 0.9;
    public double ExposeMax { get; init; } = 0.7;
    public double MoleHelp { get; init; } = 0.1;

    /// <summary>Кража: прогресс технологии + TechShare её цены, но не больше TechMax цены всего.</summary>
    public double TechShare { get; init; } = 0.5;
    public double TechMax { get; init; } = 0.95;

    /// <summary>
    /// Выборы: они должны быть в ближайшие ElectionMonths месяцев; партия получает ElectionMomentum к привлекательности.
    /// Возглавит страну за SponsorMonths — отношения + SponsorRelations.
    /// </summary>
    public int ElectionMonths { get; init; } = 14;
    public double ElectionMomentum { get; init; } = 0.4;
    public int SponsorMonths { get; init; } = 18;
    public double SponsorRelations { get; init; } = 15;

    /// <summary>Протесты: радикализм самого недовольного класса + ProtestRadicalism, он выходит на улицы со стадии ProtestStage.</summary>
    public double ProtestRadicalism { get; init; } = 10;
    public int ProtestStage { get; init; } = 1;

    /// <summary>
    /// Саботаж: электростанции теряют SabotagePower мощности, инфраструктура — SabotageInfra состояния; у больших экономик
    /// меньше: × √(SabotageGdp / ВВП), от SabotageMin до 1. Стройки задерживаются на SabotageMonths.
    /// </summary>
    public double SabotagePower { get; init; } = 0.1;
    public double SabotageInfra { get; init; } = 0.12;
    public double SabotageGdp { get; init; } = 3e11;
    public double SabotageMin { get; init; } = 0.15;
    public int SabotageMonths { get; init; } = 6;

    /// <summary>
    /// Подкуп: удача + BribeCorruption × (коррупционность − 50) / 100 − BribeLoyalty × (лояльность − 50) / 100. Подкупленный:
    /// отношения + MoleRelations сразу, сеть + MoleNetwork в месяц, досье раз в MoleDossierMonths. Раскрывают его за месяц с
    /// вероятностью MoleExpose × контрразведка / 50; тогда он уходит, отношения − MoleExposeRelations.
    /// </summary>
    public double BribeCorruption { get; init; } = 0.6;
    public double BribeLoyalty { get; init; } = 0.4;
    public double MoleRelations { get; init; } = 6;
    public double MoleNetwork { get; init; } = 0.7;
    public int MoleDossierMonths { get; init; } = 3;
    public double MoleExpose { get; init; } = 0.02;
    public double MoleExposeRelations { get; init; } = 15;

    /// <summary>Дезинформация: отношения цели с третьей страной − DisinfoRelations; раскрыли — третья страна тоже зла на нас: − DisinfoThird.</summary>
    public double DisinfoRelations { get; init; } = 14;
    public double DisinfoThird { get; init; } = 8;

    /// <summary>Переворот: удача + CoupFrailty × ((50 − легитимность) + (50 − лояльность армии)) / 100, не ниже CoupMin; новая власть: отношения + CoupRelations.</summary>
    public double CoupFrailty { get; init; } = 0.5;
    public double CoupMin { get; init; } = 0.05;
    public double CoupRelations { get; init; } = 40;

    /// <summary>Повод к войне: PretextMonths месяцев нападение на виновного портит отношения с миром вдвое меньше.</summary>
    public int PretextMonths { get; init; } = 12;

    /// <summary>ИИ: вероятность начать операцию в этом месяце = AiRate × приоритет «сила» × сила службы / 50; ведёт не больше AiMax сразу.</summary>
    public double AiRate { get; init; } = 0.25;
    public int AiMax { get; init; } = 1;
}
