using Godot;
using Politeconomy.Sim.Engine;

namespace Politeconomy.Game;

/// <summary>Экран законов и карточка страны (часть 11.2): переходы между экранами и дымовая проверка.</summary>
public partial class Main
{
    /// <summary>Кнопка карточки страны ведёт на экран об этой стране.</summary>
    void OpenFromDossier(string country, string screen)
    {
        switch (screen)
        {
            case "government": OpenGovernment(country); break;
            case "politics": OpenPolitics(country); break;
            case "population": OpenPopulation(country); break;
            case "regions": OpenRegions(country); break;
            case "intelligence": OpenIntelligence(country); break;
            case "wars": OpenDiplomacy(null, "wars"); break;
            default: OpenDiplomacy(country); break;
        }
    }

    /// <summary>
    /// Дымовой тест: в каждой группе законов видны все её законы, закон открывается в своей группе, законопроект виден
    /// в списке работы; карточка чужой страны предлагает действия, раскрывается в полное досье и открывает экраны.
    /// </summary>
    bool SmokeDossier(WorldSnapshot snapshot)
    {
        CloseDialogs();
        CloseScreens();
        OpenLaws("RUS");
        var laws = true;
        foreach (var group in _data.Laws.Groups)
        {
            _laws.SelectGroup(group.Id);
            laws &= _laws.State.Rows == _data.Laws.Laws.Count(l => l.Group == group.Id);
        }
        _laws.SelectLaw("tariffs", "high");
        laws &= _laws.State is { Group: "taxes", Law: "tariffs" };
        _laws.SelectGroup(UI.LawsScreen.Work);
        laws &= _laws.State.Rows >= 1;
        CloseScreens();

        SelectCountry(_map.Country("BRA"));
        var brief = _countryPanel is { Visible: true, Full: false } && _countryPanel.Shown is { Actions: 4, Stats: 4 };
        _countryPanel.Full = true;
        var full = _countryPanel.Full;
        OpenFromDossier("BRA", "politics");
        var opened = _politicsScreen.Visible && !_countryPanel.Visible;
        CloseScreens();
        var back = _countryPanel is { Visible: true, Full: true };
        SelectCountry(null);
        SelectCountry(_map.Country("RUS"));
        var own = _countryPanel is { Full: false } && _countryPanel.Shown is { Actions: 3, Stats: 4 };
        SelectCountry(null);
        var ok = laws && brief && full && opened && back && own;
        if (!ok)
            GD.PrintErr($"SMOKE законы и карточка: законы {laws}, коротко {brief}, досье {full}, экран {opened}, возврат {back}, своя {own}");
        return ok;
    }
}
