namespace Politeconomy.Sim.Data;

/// <summary>Предприятия, которые могут закрыться (отрасль и как их назвать), и решения игрока.</summary>
public sealed record ClosuresRecord(IReadOnlyList<ClosurePlantRecord> Plants, IReadOnlyList<ClosureChoiceRecord> Choices);

public sealed record ClosurePlantRecord(string Industry, string Name, string Object);

/// <summary>
/// Решение о закрытии: Cost — цена в год (доля зарплат предприятия), Months — сколько платить, Jobs — какая часть людей всё же потеряет работу,
/// Mood — настроение региона (для большого завода), Protest — вероятность протеста там, Done — что записать в журнал.
/// </summary>
public sealed record ClosureChoiceRecord(string Id, string Name, string Text, string Done, double Cost, int Months, double Jobs, double Mood, double Protest);

/// <summary>Коэффициенты протестов по регионам и закрытия заводов из data/balance.json (раздел region_trouble).</summary>
public sealed class RegionTroubleBalance
{
    /// <summary>Какую часть жителей страны охватывают регионы, до которых дошёл протест, — по стадиям.</summary>
    public IReadOnlyList<double> Reach { get; init; } = [0, 0.1, 0.35, 0.6, 0.85];
    /// <summary>За месяц протест доходит не больше чем до 1/SpreadSteps регионов страны; к соседям — охотнее во столько раз.</summary>
    public int SpreadSteps { get; init; } = 6;
    public double Neighbor { get; init; } = 6;
    /// <summary>Во сколько пунктов настроения вероятность начала меняется в e раз.</summary>
    public double MoodScale { get; init; } = 8;
    /// <summary>Настроение региона с протестом, за каждую стадию.</summary>
    public double StreetMood { get; init; } = 1.5;
    /// <summary>Насколько остывает протест, если помочь региону, где он начался, приехать туда или снять нелюбимого губернатора.</summary>
    public double HelpCalm { get; init; } = 0.6;
    public double VisitCalm { get; init; } = 0.3;
    public double GovernorCalm { get; init; } = 0.5;
    /// <summary>Рентабельность, ниже которой компания думает о закрытии заводов; вероятность в месяц: сама по себе, за риск, предел.</summary>
    public double SafeMargin { get; init; } = 0.06;
    public double ChanceBase { get; init; } = 0.04;
    public double ChanceRisk { get; init; } = 0.02;
    public double ChanceMax { get; init; } = 0.12;
    public double StrongRisk { get; init; } = 0.05;
    /// <summary>Пауза между закрытиями, спокойное начало правления и время на ответ, мес.</summary>
    public int PauseMonths { get; init; } = 8;
    public int FirstMonths { get; init; } = 3;
    public int AnswerMonths { get; init; } = 2;
    /// <summary>Одна и та же компания закрывает заводы не чаще раза в столько лет.</summary>
    public int RepeatYears { get; init; } = 8;
    /// <summary>Какую часть работников компании составляет завод; больше PointsMax п. п. безработицы регион и больше JobsMax рабочих мест страна не потеряет.</summary>
    public double PlantMin { get; init; } = 0.1;
    public double PlantMax { get; init; } = 0.3;
    public double PointsMax { get; init; } = 3;
    public double JobsMax { get; init; } = 30000;
    /// <summary>Завод стоит там, где доля его отрасли не меньше такой части средней по стране.</summary>
    public double HomeShare { get; init; } = 0.8;
    /// <summary>Вероятность, что после помощи завод заработает сам.</summary>
    public double Recover { get; init; } = 0.6;
    public int ProtestStage { get; init; } = 1;
}
