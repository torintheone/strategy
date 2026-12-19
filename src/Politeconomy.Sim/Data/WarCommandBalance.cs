namespace Politeconomy.Sim.Data;

/// <summary>
/// Решения на войне из data/balance.json (раздел war_command). MODEL.md, «Решения на войне».
/// </summary>
public sealed class WarCommandBalance
{
    /// <summary>
    /// «Держать оборону» на направлении: не наступаем, оборона там × DefendDefense, потери × DefendLosses, прирост
    /// усталости × DefendExhaustion. «Отходить»: оборона × WithdrawDefense (противник продвигается быстрее), потери ×
    /// WithdrawLosses, усталость × WithdrawExhaustion. «Наступать» — как без приказа (все множители 1).
    /// </summary>
    public double DefendDefense { get; init; } = 1.3;
    public double DefendLosses { get; init; } = 0.6;
    public double DefendExhaustion { get; init; } = 0.7;
    public double WithdrawDefense { get; init; } = 0.5;
    public double WithdrawLosses { get; init; } = 0.3;
    public double WithdrawExhaustion { get; init; } = 0.5;

    /// <summary>Главный удар: на выбранный регион идёт в Strike раз больше сил, потери наступающих × StrikeLosses.</summary>
    public double Strike { get; init; } = 3;
    public double StrikeLosses { get; init; } = 1.15;

    /// <summary>
    /// Всеобщая мобилизация: армия растёт до (1 + General) × мирной (частичная — до (1 + war.mobilization), как на войне
    /// без приказа). Цена мобилизованных сверх мирной армии: выпуск × (1 − Output × их доля в населении), настроение
    /// всех классов − Mood × их доля в процентах; из призванных за месяц за границу уезжает доля Flight (при
    /// всеобщей — × GeneralFlight).
    /// </summary>
    public double General { get; init; } = 2;
    public double Output { get; init; } = 1.2;
    public double Mood { get; init; } = 1.5;
    public double Flight { get; init; } = 0.06;
    public double GeneralFlight { get; init; } = 2;

    /// <summary>
    /// Военное положение (закон martial_law): усталость растёт × MartialExhaustion, боевой дух + MartialMorale, удар
    /// войны по росту × MartialGrowth, бегство от мобилизации × MartialFlight (границы закрыты); выборы на войне
    /// переносятся на PostponeMonths.
    /// </summary>
    public double MartialExhaustion { get; init; } = 0.75;
    public double MartialMorale { get; init; } = 8;
    public double MartialGrowth { get; init; } = 0.5;
    public double MartialFlight { get; init; } = 0.3;
    public int PostponeMonths { get; init; } = 6;
}
