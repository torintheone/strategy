namespace Politeconomy.Sim.Data;

/// <summary>data/chains.json: какие товары отрасли покупают друг у друга и сколько их нужно. Описание полей — data/README.md.</summary>
public sealed record ChainsFile(IReadOnlyList<GoodRecord> Goods, IReadOnlyList<ChainRecord> Industries);

/// <summary>Товар: кто делает (отрасль), название, родительный падеж («не хватает металла»), мировая цена — oil, ores, food или null.</summary>
public sealed record GoodRecord(string Industry, string Name, string Genitive, string? Price = null);

/// <summary>Отрасль: что выпускает и сколько чужих товаров нужно на единицу её добавленной стоимости.</summary>
public sealed record ChainRecord(string Industry, string Makes, IReadOnlyDictionary<string, double> Needs);

/// <summary>Коэффициенты отраслей и цепочек поставок из data/balance.json (раздел industry).</summary>
public sealed class IndustryBalance
{
    /// <summary>Не больше такой доли мирового выпуска товара уходит отраслям; остальное покупают люди и государство.</summary>
    public double IndustrialUse { get; init; } = 0.85;
    /// <summary>За сколько месяцев страна налаживает новый импорт, если своего товара стало меньше.</summary>
    public double ImportMonths { get; init; } = 9;
    /// <summary>Сколько сверх привычного импорта можно купить сразу (доля спроса).</summary>
    public double ImportSlack { get; init; } = 0.05;
    /// <summary>Какую часть потерянного из-за санкций и блокады импорта удаётся купить в обход.</summary>
    public double Bypass { get; init; } = 0.35;
    /// <summary>За сколько лет мир привыкает к новой нехватке товара (замена, новые месторождения).</summary>
    public double WorldAdaptYears { get; init; } = 3;
    /// <summary>Насколько нехватка товара останавливает отрасль (× доля товара в её затратах) и предел потерь.</summary>
    public double ShortageCut { get; init; } = 1.6;
    public double CutMax { get; init; } = 0.6;
    /// <summary>Насколько дорожает товар, которого не хватает, и какая часть затрат переходит в цену изделия.</summary>
    public double ShortagePrice { get; init; } = 1.5;
    public double CostPass { get; init; } = 0.8;
    /// <summary>Сколько отраслей можно поддерживать сразу и сколько денег в год на каждой ступени (доля выпуска отрасли).</summary>
    public int SupportLimit { get; init; } = 3;
    public IReadOnlyList<double> SupportRates { get; init; } = [0, 0.03, 0.06, 0.1];
    /// <summary>Сколько новых мощностей даёт рубль поддержки (вместе с деньгами самих предприятий) и сколько из этого съедает коррупция 100.</summary>
    public double SupportReturn { get; init; } = 1.4;
    public double SupportCorruption { get; init; } = 0.6;
    /// <summary>О потерях отрасли пишут в журнал с этой доли выпуска; снова — когда потери упадут вдвое и вернутся.</summary>
    public double AlertCut { get; init; } = 0.03;
}
