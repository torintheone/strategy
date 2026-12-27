using Godot;
using Politeconomy.Sim.Engine;

namespace Politeconomy.Game;

/// <summary>Партии: дымовая проверка страниц и переходов (страница партии, её люди, сравнение, досье).</summary>
public partial class Main
{
    bool _smokeParties;

    /// <summary>
    /// У каждого семейства есть рисунок эмблемы; страница каждой партии показывает людей, взгляды и законы; лидер
    /// открывает досье, а досье — обратно страницу партии.
    /// </summary>
    bool SmokeParties(WorldSnapshot snapshot)
    {
        var emblems = _data.Parties.Families.Append(_data.Parties.Power).All(f => UI.PartyBadge.Emblems.Contains(f.Emblem));
        var pages = true;
        foreach (var country in new[] { "DEU", "USA", "CHN" })
            foreach (var party in snapshot.Countries[country].Politics!.Parties)
            {
                OpenPolitics(country, party.Id);
                var shown = _politicsScreen.ShownParty;
                pages &= shown.People >= 3 && shown.Stands == 3 && shown.Laws > 0;
            }
        var head = snapshot.Countries["DEU"].Politics!.Parties.First(p => p.Leader != null);
        OpenPerson("DEU", head.Leader!.Id);
        var person = _characters.Visible && _characters.Person == head.Leader.Id;
        OpenParty("DEU", head.Id);
        var back = _politicsScreen.Visible && !_characters.Visible && _politicsScreen.OpenPage == head.Id;
        CloseScreens();
        if (!emblems || !pages || !person || !back)
            GD.PrintErr($"SMOKE партии: эмблемы {emblems}, страницы {pages}, досье {person}, возврат {back}");
        return emblems && pages && person && back;
    }
}
