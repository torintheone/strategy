namespace Politeconomy.Game;

/// <summary>Экран «Население»: сколько людей, кто сколько получает и чем живёт.</summary>
public partial class Main
{
    void SetupPopulation()
    {
        _population = new UI.PopulationScreen { Visible = false };
        _uiRoot.AddChild(_population);
        _population.Setup(_data);
        _population.Closed += CloseScreens;
        _population.ScreenRequested += screen => OpenSibling(screen, _population.CountryId);
        _population.CurrencyChosen += RefreshCurrency;
        _population.LawRequested += (country, law, variant) =>
        {
            OpenLaws(country);
            _laws.SelectLaw(law, variant);
        };
        _population.GroupRequested += (country, group) =>
        {
            OpenSociety(country);
            _society.Open(group);
        };
    }

    void OpenPopulation(string countryId)
    {
        if (_host == null)
            return;
        HideUnderScreens();
        _population.ShowCountry(countryId, _host.Snapshot);
        _dock.SetActive("population");
        SetHovered(null, null);
    }
}
