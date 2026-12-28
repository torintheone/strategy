using Godot;
using Politeconomy.Game.UI;
using Politeconomy.Sim.Voice;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game;

/// <summary>
/// Меню по правой кнопке (часть 13.1): на карте и по стране в любом списке. Состав — <see cref="MapMenu"/>, здесь — что делает каждая
/// команда, переход от показателя к «Статистике», двойной щелчок и дымовая проверка.
/// </summary>
public partial class Main
{
    MapMenuCard _mapMenu = null!;

    // Страна и место последнего щелчка по карте — для двойного щелчка.
    string? _clickedCountry;
    Vector2 _clickedAt;

    void BuildMapMenu()
    {
        _mapMenu = new MapMenuCard();
        _uiRoot.AddChild(_mapMenu);
        _mapMenu.Setup();
        _mapMenu.Chosen += MapMenuChosen;
        CountryLink.Requested = id => ShowCountryMenu(id, null, _uiRoot.GetLocalMousePosition());
    }

    /// <summary>Правая кнопка по карте: меню страны и области под курсором, а в море — самой карты.</summary>
    void OpenMapMenu(Vector2 screen)
    {
        if (DialogOpen || _host == null)
            return;
        var (region, country) = Pick(screen);
        if (country != null)
        {
            SetHovered(region, country);
            ShowCountryMenu(country.Id, region?.Id, screen);
            return;
        }
        var territory = region?.Territory is { } id ? _map.Territory(id) : null;
        CloseMenus();
        _mapMenu.Open(MapMenu.ForMap(_data, _host.Snapshot, territory?.Name, territory?.Note), null, screen);
        UpdateHoverCard();
    }

    void ShowCountryMenu(string country, string? region, Vector2 at)
    {
        if (DialogOpen || _host == null)
            return;
        CloseMenus();
        GameSettings.MapMenuKnown = true;
        _mapMenu.Open(MapMenu.ForCountry(_data, _host.Snapshot, country, region), country, at);
        UpdateHoverCard();
    }

    /// <summary>Команда меню: первое слово — что сделать, остальное — с чем.</summary>
    void MapMenuChosen(string? country, string command)
    {
        var (verb, rest) = command.Split(':', 2) is [var first, var tail] ? (first, tail) : (command, "");
        switch (verb)
        {
            case "world": _camera.FitWorld(); return;
            case "home" when _host?.Snapshot.PlayerCountry is { } me: FlyToCountry(me); return;
            case "mode": SetMode(_data.MapModes.Modes.First(m => m.Id == rest)); return;
            case "wars": OpenDiplomacy(null, "wars"); return;
            case "war": WarCommandChosen(rest); return;
            case "intel": IntelligenceCommand(rest); return;
            case "build": OpenSites(rest); return;
            case "region": OpenRegion(rest); return;
            case "closure": ShowClosure(int.Parse(rest, System.Globalization.CultureInfo.InvariantCulture)); return;
            case "protest" when _host?.Snapshot.PlayerCountry is { } mine: ShowProtest(mine, int.Parse(rest, System.Globalization.CultureInfo.InvariantCulture)); return;
            case "visit": VisitRegion(rest); return;
            case "help" when rest.Split(':', 2) is [var program, var place]: HelpRegion(place, program, true); return;
            case "open":
                if (OpenScreenName() != rest)
                    ToggleScreen(rest);
                return;
            case "abroad":
                OpenWar();
                _warScreen.ShowTab("abroad");
                return;
        }
        if (country == null)
            return;
        switch (verb)
        {
            case "card":
                CloseScreens();
                SelectCountry(_map.Country(country));
                break;
            case "fly":
                CloseScreens();
                FlyToCountry(country);
                break;
            case "play":
                _host!.Post(w => Politeconomy.Sim.Politics.PoliticsActions.PlayAs(w, country));
                _narrator.SayLine(null, VoiceLines.TakePower);
                break;
            case "do":
                ChooseDiplomacy(country, rest);
                break;
            case "diplomacy":
                OpenDiplomacy(country);
                _diplomacy.ShowSection(rest);
                break;
            case "intelligence":
                OpenIntelligence(country);
                break;
            case "trade" when _host?.Snapshot.PlayerCountry is { } me:
                var parts = rest.Split(':');
                OpenIndustry(me);
                _industry.OpenTrade(parts[0], parts[1]);
                break;
            case "compare" when _host?.Snapshot.PlayerCountry is { } me:
                OpenStatistics(me, null, "stats");
                _statistics.Compare(country);
                break;
            case "places":
                OpenStatistics(country, null, "places");
                break;
            case "about":
                OpenSibling(rest, country);
                break;
        }
    }

    /// <summary>Показатель страны в «Статистике»: график, рейтинг и для сравнения — наша страна.</summary>
    void ShowStat(string country, string stat)
    {
        OpenStatistics(country, stat, "stats");
        if (_host?.Snapshot.PlayerCountry is { } me)
            _statistics.Compare(me);
    }

    /// <summary>
    /// Первый щелчок по стране справа открывает карточку прямо под курсором, и второй достался бы ей. Поэтому второй щелчок
    /// в той же точке ловится раньше окон.
    /// </summary>
    public override void _Input(InputEvent e)
    {
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press)
            return;
        if (press.DoubleClick && _clickedCountry is { } id && press.Position.DistanceTo(_clickedAt) <= ClickSlop && !DialogOpen && !MenuOpen && !ScreenOpen)
        {
            FlyToCountry(id);
            GetViewport().SetInputAsHandled();
        }
        _clickedCountry = null;
    }

    /// <summary>Перелёт к главной части страны: у Франции — к Европе, а не к точке между ней и Гвианой.</summary>
    void FlyToCountry(string id)
    {
        if (_map.Country(id) is not { } country)
            return;
        var b = country.MainBounds;
        _camera.FlyTo(new Rect2(b.MinX, b.MinY, Mathf.Max(1, b.Width), Mathf.Max(1, b.Height)));
    }

    /// <summary>Курсор ушёл с карты на любую панель — карточка у курсора и подсветка под ней не нужны.</summary>
    void HideHoverUnderPanels()
    {
        if ((_hoveredRegion != null || _hoveredCountry != null) && !_mapMenu.Visible && GetViewport().GuiGetHoveredControl() != null)
            SetHovered(null, null);
    }

    /// <summary>
    /// Дымовой тест: правая кнопка открывает меню своей страны, чужой, противника и моря; все страницы не пусты; экраны из меню
    /// открываются; действие доходит до модели; Esc возвращает на страницу назад, а щелчок мимо закрывает меню.
    /// </summary>
    bool SmokeMapMenu(WorldSnapshot snapshot)
    {
        CloseDialogs();
        CloseScreens();
        var bad = new List<string>();
        void Check(string name, bool ok)
        {
            if (!ok)
                bad.Add(name);
        }

        void Click(Vector2 at, MouseButton button)
        {
            foreach (var pressed in new[] { true, false })
                _UnhandledInput(new InputEventMouseButton { ButtonIndex = button, Pressed = pressed, Position = at });
        }

        ShowAt("BRA", 4f);
        var center = _camera.GetViewportRect().Size / 2;
        Click(center, MouseButton.Right);
        Check("чужая страна", _mapMenu is { Visible: true, Country: "BRA" } && _mapMenu.Items.Count >= 8);
        _mapMenu.Choose(_mapMenu.Items.First(i => i.Items != null));
        var nested = _mapMenu.Items.Count;
        HandleKey(Key.Escape, Key.Escape);
        Check("назад", _mapMenu.Visible && nested >= 3 && _mapMenu.Items.Count >= 8);
        HandleKey(Key.Escape, Key.Escape);
        Check("закрыто", !_mapMenu.Visible);

        foreach (var (country, command, screen) in new (string, string, Control)[]
                 {
                     ("BRA", "card", _countryPanel), ("BRA", "about:government", _government), ("BRA", "about:society", _society), ("BRA", "about:population", _population), ("BRA", "compare", _statistics),
                     ("BRA", "diplomacy:treaties", _diplomacy), ("BRA", "intelligence", _intelligence), ("RUS", "open:budget", _budget), ("RUS", "places", _statistics),
                     ("UKR", "wars", _diplomacy), ("VEN", "abroad", _warScreen),
                 })
        {
            MapMenuChosen(country, command);
            Check($"{country} {command}", screen.Visible);
            if (command == "compare")
                Check("сравнение", _statistics.Compared.Contains("BRA") && _statistics.CountryId == "RUS");
            CloseScreens();
        }
        SelectCountry(null);
        ShowStat("BRA", "inflation_pct");
        Check("показатель", _statistics is { Visible: true, Stat: "inflation_pct", CountryId: "BRA" } && _statistics.Compared.Contains("RUS"));
        // Щелчок по строке карточки: карточка закрылась по нажатию, и отпускание приходит уже карте. Экран должен остаться.
        _UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = center });
        Check("отпускание кнопки не закрывает экран", _statistics.Visible);
        CloseScreens();
        ShowCountryMenu("RUS", _smokeSite, center);
        Check("своя страна", _mapMenu.Items.Any(i => i.Command == "build:" + _smokeSite) && _mapMenu.Items.Count(i => i.Items != null) == _data.Interface.Sections.Count + 1);
        ShowCountryMenu("UKR", null, center);
        Check("противник", _mapMenu.Items.Any(i => i.Command.StartsWith("do:ceasefire:", StringComparison.Ordinal)));
        CloseMenus();
        ShowAt("BRA", 4f);
        Click(center, MouseButton.Left);
        _Input(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, DoubleClick = true, Position = center });
        Check("двойной щелчок", _clickedCountry == null && _countryPanel.Visible);
        SelectCountry(null);
        _camera.FitWorld(instant: true);
        MapMenuChosen(null, "mode:gdp_per_capita");
        Check("режим карты", _mode.Mode.Id == "gdp_per_capita");
        SetMode(_data.MapModes.Modes[0]);
        MapMenuChosen("BRA", "do:declare");
        Check("война переспрошена", _confirmDialog.Visible);
        CloseDialogs();
        if (bad.Count > 0)
            GD.PrintErr("SMOKE меню карты: " + string.Join(", ", bad));
        return bad.Count == 0;
    }
}
