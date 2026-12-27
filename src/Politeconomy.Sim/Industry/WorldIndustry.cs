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
    /// <summary>Договоры о поставках: какая доля потребности ими закрыта и по какой средней цене (1 — как на старте). Пусто — договоров нет.</summary>
    public double[] DealGoods { get; set; } = [];
    public double[] DealPrice { get; set; } = [];
    /// <summary>Сколько страна выигрывает от твёрдых цен договоров по сравнению с рынком (меньше нуля — теряет), % ВВП в год.</summary>
    public double DealGain { get; set; }
    /// <summary>Поправки к модели: деньги поддержки в расходах бюджета, выигрыш от договоров — в доходах.</summary>
    public SortedDictionary<string, double> Effects { get; set; } = new(StringComparer.Ordinal);
}

/// <summary>
/// Договор о поставках: кто, кому, какой товар (отрасль-производитель), сколько в год (в ценах старта), по какой цене (1 — цена на
/// старте), с какой даты и до какой. Delivered — какую часть обещанного продавец сейчас поставляет. MODEL.md, «Договоры о поставках».
/// </summary>
public sealed class SupplyDeal
{
    public string Seller { get; set; } = "";
    public string Buyer { get; set; } = "";
    public string Good { get; set; } = "";
    public double Volume { get; set; }
    public double Price { get; set; } = 1;
    public DateOnly Since { get; set; }
    public DateOnly Until { get; set; }
    public double Delivered { get; set; } = 1;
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

    /// <summary>Договоры о поставках между странами, в порядке подписания.</summary>
    public List<SupplyDeal> Deals { get; set; } = [];

    /// <summary>Готовый снимок рынка для интерфейса и по какому состоянию он сделан.</summary>
    [JsonIgnore]
    public ((string?, int, int, int) Key, Engine.SupplySnapshot Value)? Snapshot { get; set; }

    [JsonIgnore]
    public CountryIndustry this[string country] => Countries[country];
}
