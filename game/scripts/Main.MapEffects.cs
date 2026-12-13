using Politeconomy.Game.Map;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Views;

namespace Politeconomy.Game;

/// <summary>Анимации карты (часть 8.4): импульсы новостей, линии торговли, мерцание фронта, границы по владельцам.</summary>
public partial class Main
{
    MapEffects _effects = null!;
    MapEffectsLayer _effectsLayer = null!;
    int _pulsedNews = -1;
    long _effectsVersion = -1;

    void BuildMapEffects(Godot.CanvasLayer layer)
    {
        _effects = new MapEffects(_data, _map);
        _effectsLayer = new MapEffectsLayer { Name = "MapEffects" };
        layer.AddChild(_effectsLayer);
        _effectsLayer.Setup();
    }

    /// <summary>Линии торговли видны, когда выбрана страна игрока или включён режим «Торговые блоки» (D-244).</summary>
    bool TradeRoutesShown(WorldSnapshot snapshot) =>
        snapshot.PlayerCountry != null && (_selectedCountry?.Id == snapshot.PlayerCountry || _mode.Mode.Kind == "blocs");

    void UpdateMapEffects(WorldSnapshot snapshot)
    {
        _effectsLayer.SetRoutes(CurrentRoutes(snapshot), TradeRoutesShown(snapshot));
        if (_effectsVersion == snapshot.Version)
            return;
        var first = _effectsVersion < 0;
        _effectsVersion = snapshot.Version;
        _mapView.SetOwners(r => MapEffects.OwnerOf(r, snapshot), animate: !first);
        _mapView.SetFront(MapEffects.Front(snapshot));

        var items = snapshot.News.Items;
        var newest = items.Count > 0 ? items.Max(i => i.Id) : 0;
        // Первый снимок и загрузка сохранения (номера новостей начались заново) — без импульсов: это не новые новости.
        if (_pulsedNews >= 0 && newest >= _pulsedNews && !first)
            _effectsLayer.AddPulses(_effects.Pulses(items, _pulsedNews));
        _pulsedNews = newest;
    }

    IReadOnlyList<TradeRoute> _routes = [];
    long _routesVersion = -1;

    IReadOnlyList<TradeRoute> CurrentRoutes(WorldSnapshot snapshot)
    {
        if (_routesVersion != snapshot.Version)
        {
            _routesVersion = snapshot.Version;
            _routes = _effects.Routes(snapshot);
        }
        return _routes;
    }

    /// <summary>
    /// Анимации карты в дымовом тесте: после мира с Грузией границы перерисованы, у войны России с Украиной мерцает
    /// фронт, за два месяца на карте расходились импульсы новостей, у выбранной России видны линии торговли.
    /// </summary>
    bool SmokeMapEffects(WorldSnapshot snapshot)
    {
        // Снимок для проверки может быть новее показанного: карта догоняет его так же, как в _Process.
        UpdateMapEffects(snapshot);
        var front = MapEffects.Front(snapshot);
        SelectCountry(_map.Country("RUS"));
        _effectsLayer.SetRoutes(CurrentRoutes(snapshot), TradeRoutesShown(snapshot));
        var routes = _effectsLayer.VisibleRoutes;
        SelectCountry(null);
        Godot.GD.Print($"Анимации карты: перерисовок границ {_mapView.BorderRebuilds}, фронт {front.Count}/{_mapView.FrontRegions}, " +
                       $"импульсов {_effectsLayer.TotalPulses}, линий торговли {routes}");
        return _mapView.BorderRebuilds > 0 && front.Count > 0 && _mapView.FrontRegions == front.Count
               && _effectsLayer.TotalPulses > 0 && routes > 0;
    }
}
