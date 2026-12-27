namespace Politeconomy.Sim.Data;

/// <summary>Договоры о поставках сырья и деталей между странами из data/balance.json (раздел supply_deals). MODEL.md, «Договоры о поставках».</summary>
public sealed class SupplyDealsBalance
{
    /// <summary>Срок договора, лет, и сколько договоров на покупку страна может вести сразу.</summary>
    public int Years { get; init; } = 5;
    public int Limit { get; init; } = 8;
    /// <summary>Размеры договора: какая часть того, что покупатель ввозит и ещё не закрыл договорами.</summary>
    public IReadOnlyList<double> Sizes { get; init; } = [0.25, 0.5, 1];
    /// <summary>Меньше этого договора не бывает: доля потребности покупателя.</summary>
    public double MinShare { get; init; } = 0.02;
    /// <summary>Отношения, ниже которых партнёр отказывает.</summary>
    public double MinRelations { get; init; }
    /// <summary>Цена = рыночная × (1 + PriceRelations × (PriceNeutral − отношения) / 100): друзьям дешевле, прохладным партнёрам дороже.</summary>
    public double PriceRelations { get; init; } = 0.15;
    public double PriceNeutral { get; init; } = 50;
    /// <summary>Какая часть выигрыша или проигрыша от твёрдой цены доходит до бюджета (налоги, госкомпании).</summary>
    public double BudgetShare { get; init; } = 0.3;
    /// <summary>Гарантированный сбыт: продавец каждый год вкладывает в мощности такую долю проданного.</summary>
    public double SellerInvest { get; init; } = 0.01;
    /// <summary>Отношения после подписания и после разрыва раньше срока.</summary>
    public double SignRelations { get; init; } = 2;
    public double CancelRelations { get; init; } = 10;
    /// <summary>Какая часть поставок по разорванному договору пропадает сразу: замену ищут месяцами.</summary>
    public double BreakLoss { get; init; } = 0.8;
}
