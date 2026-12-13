namespace Politeconomy.Sim.Data;

/// <summary>
/// Анимации карты из data/balance.json (раздел map_effects): сколько импульсов новостей за раз и с какой важности,
/// сколько линий торговли и с какой доли партнёра в торговле, при какой доле линия самая толстая. MODEL.md, «Анимации карты».
/// </summary>
public sealed class MapEffectsBalance
{
    public int PulseMax { get; init; } = 6;
    public int PulseMinWeight { get; init; } = 60;
    public int TradePartners { get; init; } = 6;
    public double TradeMinShare { get; init; } = 2;
    public double TradeFullShare { get; init; } = 20;
}
