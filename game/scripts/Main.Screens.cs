using Godot;
using Politeconomy.Sim.Engine;

namespace Politeconomy.Game;

/// <summary>Экраны в стиле «Живой атлас» (часть 11.3): переходы между соседними вкладками и дымовая проверка всех страниц.</summary>
public partial class Main
{
    bool _smokeScreens;

    /// <summary>Соседняя вкладка раздела — для той же страны.</summary>
    void OpenSibling(string screen, string? country)
    {
        if (country == null)
            return;
        switch (screen)
        {
            case "government": OpenGovernment(country); break;
            case "ministries": OpenMinistries(country); break;
            case "politics": OpenPolitics(country); break;
            case "characters": OpenCharacters(country); break;
            case "entourage": OpenEntourage(); break;
            case "population": OpenPopulation(country); break;
            case "regions": OpenRegions(country); break;
            case "society": OpenSociety(country); break;
            case "science": OpenScience(country); break;
            case "budget": OpenBudget(); break;
            case "laws": OpenLaws(country); break;
            case "industry": OpenIndustry(country); break;
        }
    }

    /// <summary>
    /// Дымовой тест: каждая страница каждого экрана открывается и не пуста, а вкладки соседних экранов показывают ту же страну.
    /// </summary>
    bool SmokeScreens(WorldSnapshot snapshot)
    {
        CloseDialogs();
        CloseScreens();
        var player = snapshot.PlayerCountry!;
        var politics = snapshot.Countries[player].Politics!;
        var empty = new List<string>();
        void Page(string name, Control screen, Action open)
        {
            open();
            if (!screen.Visible || Labels(screen) < 6)
                empty.Add(name);
        }

        foreach (var post in _data.Government.Posts)
            Page("правительство " + post.Id, _government, () => { OpenGovernment(player); _government.Select(post.Id); });
        OpenMinistries(player);
        foreach (var post in _data.Government.Posts)
            foreach (var page in new[] { "report", "money", "works", "laws" })
                Page($"ведомство {post.Id} {page}", _ministries, () => { _ministries.SelectPost(post.Id); _ministries.ShowPage(page); });
        OpenPolitics(player);
        foreach (var page in politics.Parties.Select(p => p.Id).Prepend(UI.PoliticsScreen.Views).Prepend(UI.PoliticsScreen.Compare).Prepend(UI.PoliticsScreen.Overview))
            Page("партии " + page, _politicsScreen, () => _politicsScreen.Open(page));
        foreach (var tab in new[] { "government", "parties", "world" })
            Page("персонажи " + tab, _characters, () => OpenCharacters(player, tab));
        OpenSociety(player);
        foreach (var page in (politics.Groups ?? []).Select(g => g.Id).Prepend(UI.SocietyScreen.Order))
            Page("общество " + page, _society, () => _society.Open(page));
        OpenPopulation(player);
        foreach (var page in _data.Classes.Classes.Select(c => c.Id).Prepend(UI.PopulationScreen.Incomes).Prepend(UI.PopulationScreen.Overview))
            Page("население " + page, _population, () => _population.Open(page));
        OpenScience(player);
        foreach (var page in _data.Science.Branches.Select(b => b.Id).Prepend(UI.ScienceScreen.Overview))
            Page("наука " + page, _science, () => _science.Open(page));
        OpenIndustry(player);
        foreach (var page in _data.Industries.Industries.Select(i => i.Id).Prepend(UI.IndustryScreen.Overview))
            foreach (var tab in new[] { UI.IndustryScreen.CompanyTab, UI.IndustryScreen.Supplies })
                Page($"отрасли {page} {tab}", _industry, () => { _industry.Open(page); _industry.ShowTab(tab); });
        foreach (var company in (_host!.Snapshot.Countries[player].Companies ?? []).DistinctBy(c => c.Industry))
            Page("компания " + company.Name, _industry, () => _industry.OpenCompany(company.Id));
        // Страница управления: у государственной компании и у частной.
        foreach (var company in (_host!.Snapshot.Countries[player].Companies ?? []).DistinctBy(c => c.Ownership == Sim.Companies.Company.State))
            Page("управление " + company.Name, _industry, () => { _industry.OpenCompany(company.Id); _industry.ShowCompanyPage(UI.IndustryScreen.CompanyControlPage); });
        _industry.ShowCompanyPage(UI.IndustryScreen.CompanyMoney);
        _industry.Open(UI.IndustryScreen.Overview);
        Page("государственные компании", _industry, () => _industry.ShowTab(UI.IndustryScreen.StateTab));
        _industry.ShowTab(UI.IndustryScreen.Supplies);
        foreach (var site in _data.Infrastructure.Projects.Where(p => p.Placed))
            Page("стройка " + site.Name, _industry, () => { _industry.OpenSites(); _industry.ChooseSite(site.Id, 2); });
        foreach (var good in _data.Chains.Goods)
            foreach (var tab in new[] { UI.IndustryScreen.TradeBuy, UI.IndustryScreen.TradeSell })
                Page($"поставки {good.Industry} {tab}", _industry, () => _industry.OpenTrade(tab, good.Industry));
        Page("договоры о поставках", _industry, () => _industry.OpenTrade(UI.IndustryScreen.TradeDeals));
        Page("идущие стройки", _industry, () => { _industry.OpenSites(); _industry.ShowSiteList(true); });
        _industry.Open(UI.IndustryScreen.Overview);
        foreach (var tab in new[] { "stats", "places" })
            Page("статистика " + tab, _statistics, () => OpenStatistics(player, null, tab));
        var partner = player == "DEU" ? "FRA" : "DEU";
        OpenDiplomacy(partner);
        foreach (var section in new[] { "relations", "treaties", "sanctions", "council", "war" })
            Page("дипломатия " + section, _diplomacy, () => _diplomacy.ShowSection(section));
        foreach (var tab in new[] { "blocs", "council", "fund", "wars" })
            Page("дипломатия " + tab, _diplomacy, () => OpenDiplomacy(null, tab));
        CloseScreens();
        OpenWar();
        foreach (var tab in new[] { "army", "commander", "abroad" })
            Page("война " + tab, _warScreen, () => _warScreen.ShowTab(tab));
        CloseScreens();
        OpenIntelligence(partner);
        foreach (var tab in new[] { "target", "networks", "service", "ministers" })
            Page("разведка " + tab, _intelligence, () => _intelligence.ShowTab(tab));
        CloseScreens();

        OpenGovernment(partner);
        OpenSibling("politics", _government.CountryId);
        var sibling = _politicsScreen.Visible && !_government.Visible && _politicsScreen.CountryId == partner;
        CloseScreens();
        SetMode(_data.MapModes.Modes[0]);
        if (empty.Count > 0 || !sibling)
            GD.PrintErr($"SMOKE экраны: пустые страницы: {string.Join(", ", empty)}; соседняя вкладка {sibling}");
        return empty.Count == 0 && sibling;
    }

    static int Labels(Node node) =>
        node.GetChildren().Sum(child => child is CanvasItem { Visible: false } ? 0 : (child is Label { Text.Length: > 0 } ? 1 : 0) + Labels(child));
}
