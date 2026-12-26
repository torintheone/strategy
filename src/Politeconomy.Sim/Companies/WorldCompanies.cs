using System.Text.Json.Serialization;

namespace Politeconomy.Sim.Companies;

/// <summary>Крупная компания. Выпуск, рабочие и прибыль считаются из доли в отрасли (<see cref="CompanyModel.Accounts"/>). MODEL.md, «Компании».</summary>
public sealed class Company
{
    public const string State = "state";
    public const string Family = "family";
    public const string Public = "public";
    public const string Foreign = "foreign";

    public int Id { get; set; }
    public string Name { get; set; } = "";
    /// <summary>Отрасль (industries.json) и направление (companies.json).</summary>
    public string Industry { get; set; } = "";
    public string Branch { get; set; } = "";
    /// <summary>Чья компания: государство, один хозяин, акционеры, иностранцы.</summary>
    public string Ownership { get; set; } = Public;
    /// <summary>Имя хозяина или код страны иностранного владельца; у остальных пусто.</summary>
    public string Holder { get; set; } = "";
    /// <summary>Доля в выпуске отрасли страны (0–1).</summary>
    public double Share { get; set; }
    /// <summary>Качество управления: на такую долю затраты ниже (плюс) или выше (минус) обычных.</summary>
    public double Efficiency { get; set; }
    /// <summary>Продажи и прибыль с начала года, долл.</summary>
    public double YearSales { get; set; }
    public double YearProfit { get; set; }
    /// <summary>То же за прошлый год; null — полного года ещё не было.</summary>
    public double? LastSales { get; set; }
    public double? LastProfit { get; set; }
    /// <summary>Сколько лет подряд компания в убытке.</summary>
    public int LossYears { get; set; }

    // --- Решения игрока (CompanyControl). Пока их не было, всё пусто и компания ничего не меняет в экономике.

    /// <summary>Чьей компания была до первой сделки игрока; null — хозяин не менялся.</summary>
    public string? Origin { get; set; }
    /// <summary>Когда государство её получило и забрало ли без выплаты (такую покупают дешевле).</summary>
    public DateOnly? Nationalized { get; set; }
    public bool Taken { get; set; }
    /// <summary>Директор, которого назначил игрок; null — его подобрало министерство.</summary>
    public Director? Director { get; set; }
    public DateOnly? DirectorChanged { get; set; }
    /// <summary>Цены (−1 ниже, 0, 1 выше), наём (−1 меньше, 0, 1 больше), вложения (ступень invest_rates).</summary>
    public int Price { get; set; }
    public int Hiring { get; set; }
    public int Invest { get; set; }
    /// <summary>Насколько директор снизил затраты (доля) и насколько решения игрока изменили выпуск компании: копятся постепенно.</summary>
    public double Skill { get; set; }
    public double Output { get; set; }
}

/// <summary>Директор государственной компании: вид — из data/companies.json, качества 0–100.</summary>
public sealed record Director(string Name, string Kind, double Competence, double Corruption, DateOnly Since);

public sealed class CountryCompanies
{
    public List<Company> List { get; set; } = [];
    public int NextId { get; set; } = 1;

    /// <summary>Игрок хоть раз распорядился компаниями: с этого дня они влияют на экономику, до него — нет.</summary>
    public bool Managed { get; set; }
    /// <summary>Год и число сделок в нём: ведомство не тянет больше deals_per_year.</summary>
    public int DealYear { get; set; }
    public int Deals { get; set; }
    /// <summary>Сколько компании принесли бюджету сверх обычного, долл. в год (меньше нуля — стоили).</summary>
    public double Dividends { get; set; }
    /// <summary>Страх инвесторов после изъятий и настроение классов после сделок: тают со временем.</summary>
    public double Fear { get; set; }
    public double[] Reaction { get; set; } = [];
    /// <summary>Настроение классов всего: сделки, цены и наём.</summary>
    public double[] Mood { get; set; } = [];
    /// <summary>Во сколько раз решения игрока изменили выпуск и цены отраслей (порядок industries.json).</summary>
    public double[] OutputFactor { get; set; } = [];
    public double[] PriceFactor { get; set; } = [];
    /// <summary>Поправки к модели: доходы госпредприятий, безработица, ставка по долгу, рост, верховенство права.</summary>
    public SortedDictionary<string, double> Effects { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Готовый снимок для интерфейса: компании меняются раз в месяц, а снимок мира делается каждый день.</summary>
    [JsonIgnore]
    public IReadOnlyList<Engine.CompanySnapshot>? Snapshot { get; set; }
}

public sealed class WorldCompanies
{
    public SortedDictionary<string, CountryCompanies> Countries { get; set; } = new(StringComparer.Ordinal);

    [JsonIgnore]
    public CountryCompanies this[string country] => Countries[country];
}
