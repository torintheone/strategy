using System.Text.Json.Serialization;

namespace Politeconomy.Sim.Industry;

/// <summary>
/// Отрасли страны и поставки. Массивы *Goods — в порядке goods из data/chains.json, остальные — в порядке
/// industries.json. MODEL.md, «Отрасли и цепочки поставок».
/// </summary>
public sealed class CountryIndustry
{
    /// <summary>Сколько товара нужно стране в год и какая доля этого — своя (0–1).</summary>
    public double[] DemandGoods { get; set; } = [];
    public double[] OwnGoods { get; set; } = [];
    /// <summary>Налаженный импорт: доля спроса, которую страна привыкла ввозить.</summary>
    public double[] LinkGoods { get; set; } = [];
    /// <summary>Чего не хватает: доля спроса, которую не удалось ни сделать, ни купить.</summary>
    public double[] MissingGoods { get; set; } = [];
    /// <summary>Цена товара к началу партии (1 — как было).</summary>
    public double[] PriceGoods { get; set; } = [];
    /// <summary>На сколько нехватка поставок режет выпуск отрасли (0–1).</summary>
    public double[] Cut { get; set; } = [];
    /// <summary>Выпуск отраслей в прошлом январе и рост за последний полный год.</summary>
    public double[] LastOutput { get; set; } = [];
    public double[] Growth { get; set; } = [];
    /// <summary>Приоритетные отрасли: id → ступень поддержки (1–3).</summary>
    public SortedDictionary<string, int> Support { get; set; } = new(StringComparer.Ordinal);
    /// <summary>О нехватке в каких отраслях уже написали в журнал.</summary>
    public SortedSet<string> Alerts { get; set; } = new(StringComparer.Ordinal);
    /// <summary>Поправки к модели: деньги поддержки в расходах бюджета.</summary>
    public SortedDictionary<string, double> Effects { get; set; } = new(StringComparer.Ordinal);
}

public sealed class WorldIndustry
{
    public SortedDictionary<string, CountryIndustry> Countries { get; set; } = new(StringComparer.Ordinal);
    /// <summary>Сколько товара покупают люди и государство (доля ВВП) — подобрано так, чтобы на старте мир делал ровно то, что покупает.</summary>
    public double[] Final { get; set; } = [];
    /// <summary>Поправка к нормам расхода товара, если отраслям нужно больше, чем мир выпускает.</summary>
    public double[] Scale { get; set; } = [];
    /// <summary>Выпуск к спросу в мире, к которому все привыкли, и сколько товара можно купить сейчас (1 — сколько нужно).</summary>
    public double[] Norm { get; set; } = [];
    public double[] Available { get; set; } = [];

    [JsonIgnore]
    public CountryIndustry this[string country] => Countries[country];
}
