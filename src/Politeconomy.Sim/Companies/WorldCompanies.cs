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
}

public sealed class CountryCompanies
{
    public List<Company> List { get; set; } = [];
    public int NextId { get; set; } = 1;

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
