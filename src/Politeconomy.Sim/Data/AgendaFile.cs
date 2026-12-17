namespace Politeconomy.Sim.Data;

// Повестка и подсказки министров. Поля описаны в data/README.md, смысл — в MODEL.md, «Повестка и подсказки министров».

/// <summary>data/agenda.json: задачи повестки (от министров и своей партии) и подсказки министров.</summary>
public sealed record AgendaFile(IReadOnlyList<AgendaTaskRecord> Tasks, IReadOnlyList<AgendaHintRecord> Hints)
{
    public AgendaTaskRecord? Task(string id) => Tasks.FirstOrDefault(t => t.Id == id);
}

/// <summary>
/// Задача повестки: кто просит (From — пост министра или «party» — партия главы), какой показатель (Stat) куда сдвинуть
/// (Direction: up, down). Задача предлагается, когда показатель не ниже OfferMin и не выше OfferMax. Цель — сдвиг на
/// Step (или на долю Relative от значения, если это больше), но не дальше Limit; округляется до Round. Срок — Months
/// месяцев; у задачи с BeforeElections — до ближайших выборов, если они раньше. Title — коротко, Text — просьба
/// ({value} — сейчас, {target} — цель, {deadline} — срок). Reward — награда за выполнение. Weight — насколько часто.
/// </summary>
public sealed record AgendaTaskRecord(
    string Id,
    string From,
    string Stat,
    string Direction,
    double Step,
    int Months,
    string Title,
    string Text,
    AgendaRewardRecord Reward,
    double? OfferMin = null,
    double? OfferMax = null,
    double Relative = 0,
    double? Limit = null,
    double Round = 0.5,
    bool BeforeElections = false,
    double Weight = 1)
{
    public const string Party = "party";
    public bool FromParty => From == Party;
    public bool Up => Direction == "up";
}

/// <summary>Награда за задачу: популярность главы (Popularity) и сдвиг одобрения групп интересов (Groups: id → пункты).</summary>
public sealed record AgendaRewardRecord(double Popularity = 0, IReadOnlyDictionary<string, double>? Groups = null);

/// <summary>
/// Подсказка министра: пост (Post) замечает, что показатель страны (Stat) или мировая цена (Price: oil_price, ores_price,
/// food_price) сдвинулись в сторону Direction на Step (у цены — доля; у показателя — или на долю Relative, если больше)
/// с последней подсказки. Min/Max — в каких пределах должно быть новое значение; If — условие на другой показатель страны.
/// Text — строка министра ({value} — сейчас, {change} — насколько изменилось). Election — вместо показателя: подсказка
/// за столько месяцев до ближайших выборов, одна на выборы ({left} — сколько осталось).
/// </summary>
public sealed record AgendaHintRecord(
    string Id,
    string Post,
    string Direction,
    double Step,
    string Text,
    string? Stat = null,
    string? Price = null,
    double Relative = 0,
    double? Min = null,
    double? Max = null,
    AgendaConditionRecord? If = null,
    string Tone = "neutral",
    int? Election = null)
{
    public bool Up => Direction == "up";
}

/// <summary>Условие на показатель страны: значение не ниже Min и не выше Max.</summary>
public sealed record AgendaConditionRecord(string Stat, double? Min = null, double? Max = null);

/// <summary>
/// Коэффициенты повестки (balance.json → agenda). Задачи проверяются и предлагаются раз в месяц в день TaskDay:
/// держится не меньше MinTasks и не больше MaxTasks задач, новая сверх минимума — не чаще раза в OfferGapMonths;
/// одна и та же задача — не чаще раза в CooldownMonths. Выполнил — награда из данных и + RewardLoyalty к лояльности
/// министра; провалил — популярность − FailPopularity, лояльность министра − FailLoyalty. Подсказки — в дни HintDays,
/// не больше одной за раз; одна и та же — не чаще раза в HintCooldownMonths. Напоминание о задаче — за RemindDays до
/// срока, если пройдено меньше RemindProgress пути. Хранится Keep выполненных задач и KeepHints подсказок.
/// </summary>
public sealed class AgendaBalance
{
    public int TaskDay { get; init; } = 3;
    public int MinTasks { get; init; } = 2;
    public int MaxTasks { get; init; } = 3;
    public int OfferGapMonths { get; init; } = 2;
    public int CooldownMonths { get; init; } = 18;
    public double RewardLoyalty { get; init; } = 8;
    public double FailPopularity { get; init; } = 1;
    public double FailLoyalty { get; init; } = 6;
    public IReadOnlyList<int> HintDays { get; init; } = [12, 26];
    public int HintCooldownMonths { get; init; } = 6;
    public int RemindDays { get; init; } = 60;
    public double RemindProgress { get; init; } = 0.75;
    public int Keep { get; init; } = 12;
    public int KeepHints { get; init; } = 20;
}
