using System.Text.Json.Serialization;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Agenda;

/// <summary>
/// Повестка страны игрока: текущие задачи от министров и партии, выполненные и проваленные, подсказки министров и
/// память, с каких значений считать следующую подсказку. Свой генератор случайных чисел — повестка не сбивает
/// остальную модель. MODEL.md, «Повестка и подсказки министров».
/// </summary>
public sealed class WorldAgenda
{
    /// <summary>Чья повестка; сменилась страна игрока — повестка начинается заново.</summary>
    public string? Country { get; set; }
    /// <summary>Глава страны, которому задавались задачи; сменилась власть — повестка начинается заново.</summary>
    public int Leader { get; set; }
    public List<AgendaTask> Tasks { get; set; } = [];
    /// <summary>Решённые задачи (выполненные и проваленные), новые — в конце.</summary>
    public List<AgendaTask> Done { get; set; } = [];
    /// <summary>Подсказки министров, новые — в конце.</summary>
    public List<AgendaHint> Hints { get; set; } = [];
    /// <summary>Когда какая задача предлагалась в последний раз (для перезарядки).</summary>
    public SortedDictionary<string, DateOnly> Offered { get; set; } = new(StringComparer.Ordinal);
    /// <summary>Когда какая подсказка была в последний раз.</summary>
    public SortedDictionary<string, DateOnly> Hinted { get; set; } = new(StringComparer.Ordinal);
    /// <summary>Значение, от которого считается сдвиг для каждой подсказки.</summary>
    public SortedDictionary<string, double> Marks { get; set; } = new(StringComparer.Ordinal);
    public DateOnly? LastOffer { get; set; }
    public int Completed { get; set; }
    public int Failed { get; set; }
    public int NextId { get; set; } = 1;
    public int Version { get; set; }

    DeterministicRandom? _random;
    ulong[] _state = [];

    /// <summary>Состояние генератора повестки (для сохранения).</summary>
    public ulong[] Rng
    {
        get => _random?.State ?? _state;
        set => (_state, _random) = (value, null);
    }

    [JsonIgnore]
    public DeterministicRandom Random => _random ??= _state.Length == 4 ? DeterministicRandom.FromState(_state) : new DeterministicRandom(0);

    public static WorldAgenda Create(ulong seed) => new() { _random = new DeterministicRandom(seed) };
}

/// <summary>Чем кончилась задача.</summary>
public static class AgendaStatus
{
    public const string Active = "active";
    public const string Done = "done";
    public const string Failed = "failed";
}

/// <summary>
/// Задача повестки: шаблон из data/agenda.json (Template), кто просит (Post — пост или «party»; PosterId — министр на
/// момент просьбы; Party — партия), значение показателя на старте (Start), цель (Target), сейчас (Value), доля пути
/// (Progress), срок, итог. Reminded — напоминание о сроке уже было.
/// </summary>
public sealed class AgendaTask
{
    public int Id { get; set; }
    public string Template { get; set; } = "";
    public string Post { get; set; } = "";
    public int PosterId { get; set; }
    public string? Party { get; set; }
    public double Start { get; set; }
    public double Target { get; set; }
    public double Value { get; set; }
    public double Progress { get; set; }
    public DateOnly Since { get; set; }
    public DateOnly Deadline { get; set; }
    public string Status { get; set; } = AgendaStatus.Active;
    public DateOnly? Ended { get; set; }
    public bool Reminded { get; set; }
}

/// <summary>Подсказка министра: когда, от какого поста, текст и тон (good, bad, neutral).</summary>
public sealed record AgendaHint(int Id, DateOnly Date, string Post, string Text, string Tone);
