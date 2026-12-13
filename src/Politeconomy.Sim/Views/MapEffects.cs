using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Geo;
using Politeconomy.Sim.News;

namespace Politeconomy.Sim.Views;

/// <summary>Импульс новости на карте: где (координаты карты), тон, важность, своя ли новость.</summary>
public sealed record MapPulse(int NewsId, float X, float Y, string Tone, int Weight, bool Home);

/// <summary>Линия торговли от столицы игрока к столице партнёра; Strength — толщина от 0 до 1 по доле в торговле.</summary>
public sealed record TradeRoute(string Partner, float FromX, float FromY, float ToX, float ToY, double Share, float Strength);

/// <summary>
/// Что анимировать на карте (MODEL.md, «Анимации карты»): импульсы на месте новых новостей, линии торговли страны игрока,
/// регионы, где идут бои. Чистые вычисления без движка — рисует интерфейс.
/// </summary>
public sealed class MapEffects
{
    readonly WorldMap _map;
    readonly MapEffectsBalance _balance;
    readonly Dictionary<string, CityRecord> _capitals = new(StringComparer.Ordinal);

    public MapEffects(GameData data, WorldMap map)
    {
        _map = map;
        _balance = data.MapEffectsBalance;
        foreach (var city in data.Cities.Cities.Where(c => c.Capital))
            _capitals.TryAdd(city.Country, city);
    }

    /// <summary>Точка новости: подпись региона, если новость о регионе, иначе столица страны, иначе подпись страны.</summary>
    public (float X, float Y)? Anchor(string? country, string? region)
    {
        if (region != null && _map.Region(region) is { } r)
            return (r.LabelX, r.LabelY);
        if (country == null)
            return null;
        if (_capitals.TryGetValue(country, out var capital))
            return (capital.X, capital.Y);
        return _map.Country(country) is { } c ? (c.LabelX, c.LabelY) : null;
    }

    /// <summary>
    /// Импульсы для новостей новее <paramref name="afterId"/>: не больше PulseMax самых важных; чужие — с важностью
    /// от PulseMinWeight, свои — всегда; новости о мире в целом (без страны) места на карте не имеют.
    /// </summary>
    public IReadOnlyList<MapPulse> Pulses(IReadOnlyList<NewsItem> items, int afterId)
    {
        var pulses = new List<MapPulse>();
        foreach (var item in items)
        {
            if (item.Id <= afterId || (!item.Home && item.Weight < _balance.PulseMinWeight))
                continue;
            if (Anchor(item.Country, item.Region) is { } at)
                pulses.Add(new MapPulse(item.Id, at.X, at.Y, item.Tone, item.Weight, item.Home));
        }
        return pulses.OrderByDescending(p => p.Home).ThenByDescending(p => p.Weight).ThenBy(p => p.NewsId)
            .Take(_balance.PulseMax).ToList();
    }

    /// <summary>Главные торговые партнёры страны игрока (доля от TradeMinShare %), не больше TradePartners.</summary>
    public IReadOnlyList<TradeRoute> Routes(WorldSnapshot snapshot)
    {
        if (snapshot.Diplomacy is not { } d || Anchor(d.Country, null) is not { } from)
            return [];
        var routes = new List<TradeRoute>();
        foreach (var p in d.Partners.Where(p => p.TradeShare * 100 >= _balance.TradeMinShare)
                     .OrderByDescending(p => p.TradeShare).ThenBy(p => p.Id, StringComparer.Ordinal).Take(_balance.TradePartners))
        {
            if (Anchor(p.Id, null) is not { } to)
                continue;
            var share = p.TradeShare * 100;
            var strength = (float)Math.Clamp((share - _balance.TradeMinShare) / (_balance.TradeFullShare - _balance.TradeMinShare), 0, 1);
            routes.Add(new TradeRoute(p.Id, from.X, from.Y, to.X, to.Y, share, strength));
        }
        return routes;
    }

    /// <summary>Регионы, где идут бои: на них наступает противник (фронт больше нуля) в идущей войне.</summary>
    public static IReadOnlySet<string> Front(WorldSnapshot snapshot)
    {
        var front = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var war in snapshot.Wars.Active)
            foreach (var (region, progress) in war.Front)
                if (progress > 0)
                    front.Add(region);
        return front;
    }

    /// <summary>Владелец региона для границ: страна по мирному договору или из данных карты; у нейтральных — null.</summary>
    public static string? OwnerOf(MapRegion region, WorldSnapshot snapshot) =>
        region.Country is null ? null : snapshot.OwnerOf(region.Id, region.Country);
}
