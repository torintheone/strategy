using System.Linq;
using Politeconomy.Game.Map;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Infrastructure;

namespace Politeconomy.Game;

/// <summary>Заводы и электростанции в областях (часть 12.4): значки на карте, переход «карта — стройки — оплата», проверка в дымовом тесте.</summary>
public partial class Main
{
    SitesLayer _sitesLayer = null!;

    void BuildSites(Godot.CanvasLayer layer)
    {
        _sitesLayer = new SitesLayer { Name = "Sites" };
        layer.AddChild(_sitesLayer);
        _sitesLayer.Setup(_map);
    }

    void ConnectSites()
    {
        ConnectSupply();
        _industry.SiteRequested += ShowSite;
        _industry.RegionRequested += region =>
        {
            CloseScreens();
            SelectRegion(_map.Region(region), center: true);
        };
    }

    /// <summary>Страница «Стройки» своей страны: с областью (кнопка на карте) или с объектом (кнопка ведомства).</summary>
    void OpenSites(string? region, string? site = null)
    {
        if (_host?.Snapshot.PlayerCountry is not { } player)
            return;
        OpenIndustry(player);
        _industry.OpenSites(region, site);
    }

    /// <summary>Как платить за завод или станцию.</summary>
    void ShowSite(string country, string site, string region, int size)
    {
        if (_host?.Snapshot.Countries.GetValueOrDefault(country)?.Infrastructure?.Offers?.FirstOrDefault(o => o.Id == site && o.Size == size) is { } offer)
            _projectDialog.Show(country, "", offer, _regionInfo[region]);
    }

    string? _smokeSite;

    /// <summary>Автозавод в самой населённой области России, из бюджета.</summary>
    void SmokeSitesSetup(Politeconomy.Sim.Model.World w)
    {
        _smokeSite = w.Regions.Where(r => r.Owner == "RUS" && r.Controller == "RUS").MaxBy(r => r.Info.Population)!.Id;
        InfrastructureModel.Start(w, "RUS", "car_plant", "budget", region: _smokeSite);
        Sim.Regions.RegionActions.Help(w, "RUS", _smokeSite, "roads");
        w.RegionLife!.Countries["RUS"].Governors[_smokeSite].Election = null;
        Sim.Regions.GovernorActions.RequestCandidates(w, "RUS", _smokeSite);
        // Закрывается завод, и там же начинается протест.
        var closure = Sim.Regions.ClosureModel.Announce(w, "RUS", w.Companies!["RUS"].List.First(x => x.Industry == "metallurgy" && x.Ownership != Sim.Companies.Company.State))!;
        closure.Deadline = w.Date.AddYears(5);
        Sim.Politics.ProtestModel.Start(w, w["RUS"], w.Politics!["RUS"], Sim.Society.ClassIds.Skilled, "closure", 2, region: closure.Region);
    }

    /// <summary>Стройка идёт, видна на карте и в карточке области, а окно оплаты открывается со страницы строек.</summary>
    bool SmokeSites(CountrySnapshot country, WorldSnapshot snapshot)
    {
        _sitesLayer.Show(snapshot);
        ShowSite("RUS", "gas_plant", _smokeSite!, 1);
        var dialog = _projectDialog.Visible;
        _projectDialog.Visible = false;
        return dialog && _sitesLayer.Count == 1 && _sitesLayer.Troubles >= 2 && UI.CountryPanel.SiteLines(snapshot, _smokeSite!, "RUS").Count == 1
               && country.Infrastructure!.Projects.Any(p => p.Region == _smokeSite && p.Template == "car_plant");
    }
}
