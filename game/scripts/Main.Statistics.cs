using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Statistics;

namespace Politeconomy.Game;

/// <summary>Экраны «Статистика» (T) и «Персонажи» (C): дымовая проверка.</summary>
public partial class Main
{
    bool _smokeStatistics;

    /// <summary>
    /// Дымовой тест: «Статистика» открывается по стране и показателю, рейтинг и место в мире считаются, страна
    /// добавляется на график и убирается; «Персонажи» показывают правительство, оппозицию и лидеров мира.
    /// </summary>
    bool SmokeStatistics(WorldSnapshot snapshot)
    {
        OpenStatistics("RUS", "gdp_ppp_per_capita", "stats");
        var opened = _statistics.Visible && _statistics.CountryId == "RUS" && _statistics.Stat == "gdp_ppp_per_capita"
                     && _statistics.Compared.Count == 4 && _statistics.Compared[0] == "RUS";
        _statistics.ToggleCompare("USA");
        var added = _statistics.Compared.Contains("USA");
        _statistics.ToggleCompare("USA");
        var removed = !_statistics.Compared.Contains("USA");
        _statistics.ChooseStat("unemployment_pct");
        OpenStatistics("RUS", null, "places");
        var ranking = StatisticsModel.Ranking(_data, snapshot, "gdp_usd");
        var places = StatisticsModel.Overview(_data, snapshot, "RUS");
        var numbers = ranking.Count > 150 && ranking[0].Country == "USA" && places.Count >= _data.Statistics.Rankings.Count - 2
                      && StatisticsModel.Series(snapshot.Countries["RUS"], "unrest_index").Now != null;

        OpenCharacters("RUS", "government");
        OpenCharacters("RUS", "opposition");
        OpenCharacters("DEU", "opposition");
        OpenCharacters("RUS", "world");
        var characters = _characters.Visible && _characters.Tab == "world"
                         && CharactersModel.Government(_data, snapshot, "RUS").Count == 1 + _data.Government.Posts.Count
                         && CharactersModel.Opposition(snapshot, "DEU").Count >= 2
                         && CharactersModel.WorldLeaders(snapshot, "RUS").Count > 150;
        ToggleScreen("characters");
        var closed = !_characters.Visible && !ScreenOpen;
        return opened && added && removed && numbers && characters && closed;
    }
}
