using System.Text.Json.Serialization;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Regions;

/// <summary>
/// Как живёт регион сейчас. Share — доля жителей страны; Output — выпуск на жителя, Income — доход людей (оба — к среднему по стране, 1 — средний),
/// IncomePpp — доход на человека в год, долл. по ППС; Unemployment — %; Mood — 0–100; Trend — рост местных отраслей быстрее страны за последнее
/// время (доля); Industries — доли отраслей в выпуске региона (порядок industries.json); Known — чем регион отличается от страны; Factors — почему такое настроение.
/// </summary>
public sealed record RegionLife(string Id, string Country, double Population, double Share, double Output, double Income, double IncomePpp,
    double Unemployment, double Mood, double Trend, IReadOnlyList<double> Industries, IReadOnlyList<int> Known, IReadOnlyList<StatFactor> Factors);

/// <summary>Помощь региону, которая идёт сейчас. Cost — % ВВП страны в год на начало; Weight — сила действия (повторная помощь даёт меньше).</summary>
public sealed record RegionProgram(string Region, string Program, DateOnly Started, DateOnly Ends, double Cost, double Weight)
{
    /// <summary>Какая часть срока прошла, 0–1.</summary>
    public double Progress(DateOnly date) =>
        Math.Clamp((date.DayNumber - Started.DayNumber) / (double)Math.Max(1, Ends.DayNumber - Started.DayNumber), 0, 1);
}

/// <summary>Что осталось в регионе от решений игрока: благодарность, рабочие места (п. п. безработицы), прибавка дохода; предупреждали ли о недовольстве.</summary>
public sealed class RegionMemory
{
    public double Goodwill { get; set; }
    public double Jobs { get; set; }
    public double Income { get; set; }
    public bool Alerted { get; set; }
    /// <summary>Обида за закрытый завод, пункты настроения.</summary>
    public double Closed { get; set; }
}

/// <summary>Регион в январе: доход людей (долл. по ППС), безработица, настроение.</summary>
public sealed record RegionYear(int Year, double IncomePpp, double Unemployment, double Mood);

/// <summary>Регионы одной страны: средние доли отраслей за год и решения игрока.</summary>
public sealed class CountryRegions
{
    /// <summary>Доля каждой отрасли в выпуске страны, сглаженная за год: с ней сравнивается нынешняя.</summary>
    public double[] Slow { get; set; } = [];
    /// <summary>Помощь бедным регионам (region_economy.json → support); null — как обычно.</summary>
    public string? Support { get; set; }
    public DateOnly? SupportChanged { get; set; }
    public DateOnly? Visited { get; set; }
    public List<RegionProgram> Programs { get; set; } = [];
    /// <summary>Поправки к модели страны (как у законов) и общий сдвиг настроения.</summary>
    public SortedDictionary<string, double> Effects { get; set; } = new(StringComparer.Ordinal);
    public double[] Mood { get; set; } = [];
    /// <summary>Губернаторы по регионам — только в стране, которой управляет игрок.</summary>
    public SortedDictionary<string, Governor> Governors { get; set; } = new(StringComparer.Ordinal);
    /// <summary>Настроение, которое губернаторы давали при вступлении игрока в должность: на страну влияет только перемена.</summary>
    public double GovernorBase { get; set; }
    /// <summary>Заводы под угрозой и те, которым помогают, — только в стране, которой управляет игрок.</summary>
    public List<PlantClosure> Closures { get; set; } = [];
    public int NextClosure { get; set; } = 1;
    /// <summary>Когда о закрытии объявляли в последний раз.</summary>
    public DateOnly? LastClosure { get; set; }
    /// <summary>Какая компания в каком году уже собиралась закрыть завод: сразу второй раз она этого не делает.</summary>
    public SortedDictionary<int, int> Closers { get; set; } = [];
}

public sealed class WorldRegions
{
    public SortedDictionary<string, CountryRegions> Countries { get; set; } = new(StringComparer.Ordinal);
    /// <summary>Номер следующего губернатора: по нему подбирается портрет.</summary>
    public int NextGovernor { get; set; }
    /// <summary>Только регионы, которых коснулись решения игрока.</summary>
    public SortedDictionary<string, RegionMemory> Memory { get; set; } = new(StringComparer.Ordinal);
    /// <summary>История регионов страны игрока.</summary>
    public SortedDictionary<string, List<RegionYear>> History { get; set; } = new(StringComparer.Ordinal);

    // Рассчитанное не сохраняется: его можно пересчитать в любой момент.
    [JsonIgnore]
    internal Dictionary<string, RegionBase>? Base { get; set; }
    [JsonIgnore]
    internal Dictionary<string, IReadOnlyList<RegionLife>> Life { get; } = new(StringComparer.Ordinal);
    [JsonIgnore]
    internal IReadOnlyDictionary<string, RegionLife>? All { get; set; }
    /// <summary>Регионы по стране, которая ими управляет: чтобы не искать их среди всех регионов мира для каждой страны.</summary>
    [JsonIgnore]
    internal ILookup<string, Region>? Held { get; set; }
    /// <summary>Удачи и неудачи региона на начало года: меняются раз в год, а нужны каждый месяц.</summary>
    [JsonIgnore]
    internal Dictionary<(string Region, int Year), double> Luck { get; } = [];
}

/// <summary>
/// Постоянное о регионе: выпуск на жителя на старте (в деньгах, общих для всех стран), доли отраслей в нём, во сколько раз отрасли здесь
/// больше, чем в среднем по стране, постоянная случайная часть безработицы, отрасли, которыми он
/// известен по данным.
/// </summary>
internal sealed record RegionBase(double Level, double[] Structure, double[] Quotient, double Jobs, IReadOnlyList<int>? Main);
