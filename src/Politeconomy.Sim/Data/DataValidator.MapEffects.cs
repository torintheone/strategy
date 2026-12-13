namespace Politeconomy.Sim.Data;

public static partial class DataValidator
{
    /// <summary>Анимации карты (раздел map_effects в balance.json).</summary>
    static void ValidateMapEffects(GameData data, Action<string, string> add)
    {
        var b = data.MapEffectsBalance;
        if (b.PulseMax is < 0 or > 30)
            add("balance.json", "map_effects: pulse_max от 0 до 30");
        if (b.PulseMinWeight is < 0 or > 200)
            add("balance.json", "map_effects: pulse_min_weight от 0 до 200");
        if (b.TradePartners is < 0 or > 20)
            add("balance.json", "map_effects: trade_partners от 0 до 20");
        if (!(b.TradeMinShare >= 0 && b.TradeMinShare < b.TradeFullShare && b.TradeFullShare <= 100))
            add("balance.json", "map_effects: нужно 0 ≤ trade_min_share < trade_full_share ≤ 100");
    }
}
