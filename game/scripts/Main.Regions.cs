using Godot;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Regions;

namespace Politeconomy.Game;

/// <summary>Экран «Регионы» (часть 14.1): открытие из меню, с карточки и с карты, решения игрока и дымовая проверка.</summary>
public partial class Main
{
    UI.RegionsScreen _regionsScreen = null!;

    void SetupRegions()
    {
        _regionsScreen = new UI.RegionsScreen { Visible = false };
        _uiRoot.AddChild(_regionsScreen);
        _regionsScreen.Setup(_data);
        _regionsScreen.Closed += CloseScreens;
        _regionsScreen.ScreenRequested += screen => OpenSibling(screen, _regionsScreen.CountryId);
        _regionsScreen.MapRequested += region =>
        {
            CloseScreens();
            SelectRegion(_map.Region(region), center: true);
        };
        _regionsScreen.BuildRequested += region => OpenSites(region);
        _regionsScreen.VisitChosen += VisitRegion;
        _regionsScreen.HelpChosen += HelpRegion;
        _regionsScreen.SupportChosen += support => _host!.Post(w => RegionActions.SetSupport(w, w.PlayerCountry!, support));
        _regionsScreen.TalkChosen += (region, talk) => _host!.Post(w => GovernorActions.Talk(w, w.PlayerCountry!, region, talk));
        _regionsScreen.WishRefused += region => _host!.Post(w => GovernorActions.Refuse(w, w.PlayerCountry!, region));
        _regionsScreen.CandidatesRequested += region => _host!.Post(w => GovernorActions.RequestCandidates(w, w.PlayerCountry!, region));
        _regionsScreen.AppointChosen += (region, index) => _host!.Post(w => GovernorActions.Appoint(w, w.PlayerCountry!, region, index));
        _regionsScreen.PartyRequested += OpenParty;
        _regionsScreen.ModeRequested += mode =>
        {
            var country = _regionsScreen.CountryId;
            CloseScreens();
            SetMode(_data.MapModes.Modes.First(m => m.Id == mode));
            if (country != null)
                FlyToCountry(country);
        };
        _regionsScreen.ClosureRequested += ShowClosure;
        _regionsScreen.ProtestRequested += ShowProtest;
        _countryPanel.RegionRequested += OpenRegion;
    }

    readonly HashSet<string> _seenClosures = new();

    void SetupClosures()
    {
        _closureDialog = new UI.ClosureDialog();
        _uiRoot.AddChild(_closureDialog);
        _closureDialog.Setup(_data);
        _closureDialog.RegionRequested += OpenRegion;
        _closureDialog.Answered += (id, choice) => _host!.Post(w => ClosureModel.Answer(w, w.PlayerCountry!, id, choice));
    }

    /// <summary>Окно «Закрывают завод».</summary>
    void ShowClosure(int id)
    {
        if (_host?.Snapshot is { } snapshot && snapshot.Regions?.Closures.FirstOrDefault(x => x.Id == id && x.Decision == null) is { } closure)
            _closureDialog.Show(closure, snapshot);
    }

    void OpenRegions(string countryId, string? region = null)
    {
        if (_host == null)
            return;
        HideUnderScreens();
        _regionsScreen.ShowCountry(countryId, region, _host.Snapshot);
        _dock.SetActive("regions");
        SetHovered(null, null);
    }

    /// <summary>Страница региона — у страны, которая им управляет.</summary>
    void OpenRegion(string region)
    {
        if (_host?.Snapshot.RegionLife.GetValueOrDefault(region) is { } life)
            OpenRegions(life.Country, region);
    }

    void VisitRegion(string region) => _host!.Post(w => RegionActions.Visit(w, w.PlayerCountry!, region));

    void HelpRegion(string region, string program, bool start) => _host!.Post(w =>
    {
        if (start)
            RegionActions.Help(w, w.PlayerCountry!, region, program);
        else
            RegionActions.Stop(w, w.PlayerCountry!, region, program);
    });

    /// <summary>
    /// Дымовой тест: у каждой страны с людьми есть регионы, страница региона и общая страница не пусты у своей и чужой страны, в меню
    /// карты есть помощь, режимы карты красят регионы одной страны по-разному, начатая программа дошла до модели.
    /// </summary>
    bool SmokeRegions(WorldSnapshot snapshot)
    {
        CloseDialogs();
        CloseScreens();
        var own = _smokeSite!;
        var all = snapshot.Countries.Keys.All(id => snapshot.RegionLife.Values.Any(r => r.Country == id));
        OpenRegions("RUS");
        var overview = _regionsScreen.Visible && Labels(_regionsScreen) > 20;
        OpenRegion(own);
        var page = _regionsScreen.Current == own && Labels(_regionsScreen) > 20;
        OpenRegion(_data.Regions.Regions.First(r => r.Country == "BRA").Id);
        var foreign = _regionsScreen.CountryId == "BRA" && _regionsScreen.Current != UI.RegionsScreen.Overview;
        var trouble = SmokeTrouble(snapshot);
        CloseScreens();
        SelectRegion(_map.Region(own));
        ShowCountryMenu("RUS", own, _camera.GetViewportRect().Size / 2);
        var menu = _mapMenu.Items.Any(i => i.Command == "region:" + own) && _mapMenu.Items.Any(i => i.Items?.Any(x => x.Command == "help:roads:" + own) == true);
        CloseMenus();
        SelectRegion(null);
        var colors = true;
        foreach (var mode in _data.MapModes.Modes.Where(m => m.Kind is "region_bins" or "region_diverging"))
        {
            SetMode(mode);
            colors &= _map.Country("RUS")!.Regions.Select(r => _regionColors[r.Id]).Distinct().Count() >= 2;
        }
        SetMode(_data.MapModes.Modes[0]);
        var governors = snapshot.Regions is { } room && room.Governors.Count == snapshot.RegionLife.Values.Count(r => r.Country == "RUS" && snapshot.OwnerOf(r.Id, _data.Regions.Regions.First(x => x.Id == r.Id).Country) == "RUS")
                        && room.Governors[own].Candidates.Count > 0;
        var help = snapshot.Regions?.Programs.Any(p => p.Region == own && p.Program == "roads") == true;
        var ok = all && overview && page && foreign && menu && colors && help && governors && trouble;
        if (!ok)
            GD.PrintErr($"SMOKE регионы: все страны {all}, обзор {overview}, регион {page}, чужой {foreign}, меню {menu}, цвета {colors}, помощь {help}, губернаторы {governors}, беды {trouble}");
        return ok;
    }

    /// <summary>Завод под угрозой и протест из-за него: окна, страница региона и меню карты о них знают.</summary>
    bool SmokeTrouble(WorldSnapshot snapshot)
    {
        if (snapshot.Regions?.Closures.FirstOrDefault(x => x.Decision == null) is not { } closure
            || snapshot.Countries["RUS"].Politics!.Protests!.FirstOrDefault(p => p.Cause == "closure") is not { } protest)
            return false;
        ShowClosure(closure.Id);
        var dialog = _closureDialog.Visible && Labels(_closureDialog) >= 8;
        CloseDialogs();
        OpenRegion(closure.Region);
        var page = Labels(_regionsScreen) > 20;
        CloseScreens();
        ShowCountryMenu("RUS", closure.Region, _camera.GetViewportRect().Size / 2);
        var menu = _mapMenu.Items.Any(i => i.Command == $"closure:{closure.Id}") && _mapMenu.Items.Any(i => i.Command.StartsWith("protest:", StringComparison.Ordinal));
        CloseMenus();
        return dialog && page && menu && protest.Regions[0] == closure.Region;
    }
}
