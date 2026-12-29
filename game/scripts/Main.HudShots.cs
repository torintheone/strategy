using Politeconomy.Sim.Entourage;
using Politeconomy.Sim.Events;

namespace Politeconomy.Game;

/// <summary>Кадры главного экрана (часть 11.1), законов и карточки страны (11.2), остальных экранов (11.3): Бразилия, два решения ждут, меню и карточки. Снимаются в обоих стилях (<c>--style dark</c>).</summary>
public partial class Main
{
    /// <summary>Какие кадры снимать: начала имён через запятую (<c>--only 120,121</c>); пусто — все.</summary>
    string[] _shotOnly = [];

    /// <summary>Кадры обоих стилей: у тёмного к имени добавляется «_dark».</summary>
    IEnumerable<(string Name, Action Setup)> HudViews()
    {
        var suffix = UI.UiTheme.Palette.Id == "dark" ? "_dark" : "";
        var ready = false;
        (string, Action) View(string name, Action setup) => (name + suffix, () =>
        {
            ready = _host!.Snapshot.PlayerCountry == "BRA";
            CloseMenu();
            _settings.Visible = _scenarioDialog.Visible = false;
            CloseDialogs();
            CloseScreens();
            CloseMenus();
            HideSideCards();
            _newsPanel.ImportantOnly = true;
            SelectRegion(null);
            SetMode(_data.MapModes.Modes[0]);
            if (!ready)
            {
                _shotDrain = true;
                _host.Post(w =>
                {
                    Sim.Politics.PoliticsActions.PlayAs(w, "BRA");
                    Sim.Agenda.AgendaModel.Begin(w);
                    foreach (var id in new[] { "doctors_strike", "new_infection" })
                        EventModel.Fire(w, w["BRA"], w.Data.Events.Event(id)!, new EventInstance { Event = id, Date = w.Date });
                });
            }
            ShowAt("BRA", 3.4f);
            setup();
        });
        return
        [
            View("120_main", () => { }),
            View("121_section_menu", () =>
            {
                var section = _data.Interface.Sections[0];
                _sectionMenu.Open(section, _dock);
                _dock.SetMenu(section.Id);
            }),
            View("122_status_card", ToggleStatus),
            View("123_map_menu", _modePanel.OpenMenu),
            View("124_map_legend", () => { SetMode(_data.MapModes.Modes.First(m => m.Id == "gdp_per_capita")); _camera.FitWorld(instant: true); }),
            View("125_agenda", ToggleAgenda),
            View("126_country", () => SelectCountry(_map.Country("BRA"))),
            View("127_budget", OpenBudget),
            View("128_news", () => { _newsPanel.SetFilter("all"); ToggleNews(); }),
            View("196_news_all", () => { _newsPanel.SetFilter("all"); ToggleNews(); _newsPanel.ImportantOnly = false; }),
            View("129_decision", () =>
            {
                _shotDrain = false;
                if (_host!.Snapshot.Events?.Pending.FirstOrDefault() is { } pending)
                    _eventDialog.Show(pending);
            }),
            View("130_settings", () => { _shotDrain = false; OpenMenu(inGame: true); _settings.Open(); }),
            View("140_laws", () => { OpenLaws("BRA"); _laws.SelectLaw("minimum_wage", "high"); }),
            View("141_laws_variants", () =>
            {
                // Законопроект — для следующего кадра: модель успеет его принять, пока снимается этот.
                _host!.Post(w => Sim.Laws.LawActions.Propose(w, "BRA", "child_benefits", "generous"));
                OpenLaws("BRA");
                _laws.SelectLaw("energy_strategy", "nuclear");
            }),
            View("142_laws_work", () => { OpenLaws("BRA"); _laws.SelectGroup(UI.LawsScreen.Work); }),
            View("143_country_foreign", () => SelectCountry(_map.Country("BOL"))),
            View("144_country_full", () => { SelectCountry(_map.Country("BOL")); _countryPanel.Full = true; }),
            View("150_government", () => { OpenGovernment("BRA"); _government.Select("finance"); }),
            View("151_ministry", () => { OpenMinistries("BRA"); _ministries.SelectPost("health"); }),
            View("152_ministry_money", () => { OpenMinistries("BRA"); _ministries.SelectPost("health"); _ministries.ShowPage("money"); }),
            View("153_ministry_works", () => { OpenMinistries("BRA"); _ministries.SelectPost("transport"); _ministries.ShowPage("works"); }),
            View("154_ministry_laws", () => { OpenMinistries("BRA"); _ministries.SelectPost("labor"); _ministries.ShowPage("laws"); }),
            View("155_politics", () => { OpenPolitics("BRA"); _politicsScreen.Open(UI.PoliticsScreen.Overview); }),
            View("156_politics_party", () => { OpenPolitics("BRA"); _politicsScreen.Open(_host!.Snapshot.Countries["BRA"].Politics!.Parties[0].Id); }),
            View("157_politics_views", () => { OpenPolitics("BRA"); _politicsScreen.Open(UI.PoliticsScreen.Views); }),
            View("210_party_ruling", () => OpenPolitics("DEU", _host!.Snapshot.Countries["DEU"].Politics!.Parties.First(p => p.Head).Id)),
            View("211_party_opposition", () => OpenPolitics("DEU", _host!.Snapshot.Countries["DEU"].Politics!.Parties.First(p => !p.Ruling).Id)),
            View("212_parties_overview", () => { OpenPolitics("DEU"); _politicsScreen.Open(UI.PoliticsScreen.Overview); }),
            View("213_parties_compare", () => { OpenPolitics("DEU"); _politicsScreen.Open(UI.PoliticsScreen.Compare); }),
            View("214_party_leaders", () => OpenCharacters("DEU", "parties")),
            View("215_election_results", () => { _shotDrain = false; ShowLastElection("DEU"); }),
            View("158_characters", () => OpenCharacters("BRA")),
            View("250_entourage", () =>
            {
                _host!.Post(w =>
                {
                    // Один министр метит на ваше место, другой уже ушёл в оппозицию.
                    var g = w.Government!["BRA"];
                    var (star, angry) = (g.Ministers["finance"], g.Ministers["energy"]);
                    (star.Popularity, w.Entourage!.People[star.Id].Ambition) = (74, 82);
                    (w.Entourage.People[star.Id].Goal, w.Entourage.People[star.Id].GoalPost) = ("top", null);
                    (angry.Popularity, w.Entourage.People[angry.Id].Ambition) = (70, 90);
                    Sim.Government.GovernmentActions.RequestCandidates(w, "BRA", "energy");
                    Sim.Government.GovernmentActions.Appoint(w, "BRA", "energy", 0);
                });
                OpenEntourage();
                _entourage.ClearChoice();
            }),
            View("251_entourage_star", () => { OpenEntourage(); _entourage.Select(_host!.Snapshot.Countries["BRA"].Government!.Minister("finance")!.Id); }),
            View("252_entourage_former", () => { OpenEntourage(); _entourage.Select(_host!.Snapshot.Entourage!.People.First(p => p.Former != null).Person.Id); }),
            View("253_entourage_swap", () => { OpenEntourage(); _entourage.Select(_host!.Snapshot.Countries["BRA"].Government!.Minister("health")!.Id); _entourage.ChooseSwap(); }),
            View("254_government_ties", () => { OpenGovernment("BRA"); _government.Select("finance"); }),
            View("255_candidates_ties", () => { OpenGovernment("BRA"); _government.ChooseReplacement("health"); }),
            View("256_heir", () =>
            {
                _host!.Post(w =>
                {
                    // Преемник набирается опыта, а двое министров и директор компании сговорились.
                    var m = w.Government!["BRA"].Ministers;
                    var e = w.Entourage!;
                    HeirModel.Name(w, "BRA", m["health"].Id);
                    e.Heir!.Ready = 62;
                    m["finance"].Loyalty = 31;
                    var state = w.Companies!["BRA"].List.First(c => c.Ownership == Sim.Companies.Company.State);
                    e.Intrigues.Add(new Intrigue { Id = e.NextIntrigue++, Leader = m["finance"].Id, Members = [m["labor"].Id, m["defense"].Id], Companies = [state.Id], Since = w.Date, Stage = 2, Strength = 57, Proof = 73 });
                });
                OpenEntourage();
                _entourage.ClearChoice();
            }),
            View("257_heir_person", () => { OpenEntourage(); _entourage.Select(_host!.Snapshot.Countries["BRA"].Government!.Minister("health")!.Id); }),
            View("258_plot", () => { _shotDrain = false; OpenEntourage(); ShowIntrigue(_host!.Snapshot.Entourage!.Intrigues.First(x => x.Kind == Intrigue.Plot).Id); }),
            View("259_leak", () =>
            {
                _shotDrain = false;
                OpenEntourage();
                _entourage.ClearChoice();
                var m = _host!.Snapshot.Entourage!.People.Where(p => p.Kind == "minister").Select(p => p.Person.Id).ToList();
                _intrigueDialog.Show(new Sim.Engine.IntrigueSnapshot(9, Intrigue.Leak, 1, _host.Snapshot.Date, _host.Snapshot.Date.AddMonths(2), [], [], false, m[3], [m[1], m[5], m[8]], false, 0, 0, 0, 0,
                    [new("search", null, null, 0.61, null), new("accuse", m[1], null, null, null), new("accuse", m[5], null, null, null), new("accuse", m[8], null, null, null), new("ignore", null, null, null, null)]),
                    _host.Snapshot.Entourage, CountryName("BRA"));
            }),
            View("159_society", () => { OpenSociety("BRA"); _society.Open(UI.SocietyScreen.Order); }),
            View("220_population", () => { OpenPopulation("BRA"); _population.Open(UI.PopulationScreen.Overview); }),
            View("221_incomes", () => { OpenPopulation("BRA"); _population.Open(UI.PopulationScreen.Incomes); }),
            View("222_population_group", () => { OpenPopulation("BRA"); _population.Open("pensioners"); }),
            View("223_incomes_russia", () => { OpenPopulation("RUS"); _population.Open(UI.PopulationScreen.Incomes); }),
            View("224_map_incomes", () => { SetMode(_data.MapModes.Modes.First(m => m.Id == "household_income")); _camera.FitWorld(instant: true); }),
            View("230_regions", () =>
            {
                _host!.Post(w =>
                {
                    var poor = Sim.Regions.RegionModel.Of(w, "BRA").Where(r => r.Share > 0.02).OrderBy(r => r.Income).ToList();
                    Sim.Regions.RegionActions.Help(w, "BRA", poor[0].Id, "roads");
                    Sim.Regions.RegionActions.Help(w, "BRA", poor[1].Id, "jobs");
                });
                OpenRegions("BRA");
                _regionsScreen.Open(UI.RegionsScreen.Overview);
            }),
            View("231_region", () => OpenRegion(_host!.Snapshot.RegionLife.Values.Where(r => r.Country == "BRA" && r.Share > 0.02).MinBy(r => r.Income)!.Id)),
            View("232_regions_russia", () => { OpenRegions("RUS"); _regionsScreen.Open("RUS-2379"); }),
            View("233_map_region_mood", () => { SetMode(_data.MapModes.Modes.First(m => m.Id == "region_mood")); ShowAt("BRA", 3f); }),
            View("234_map_region_income", () => { SetMode(_data.MapModes.Modes.First(m => m.Id == "region_income")); _camera.FitWorld(instant: true); }),
            View("235_region_menu", () => { OpenMapMenu(MapPoint("BRA")); if (_mapMenu.Items.FirstOrDefault(i => i.Text == "Помочь региону") is { } help) _mapMenu.Choose(help); }),
            View("236_region_card", () => SelectRegion(_map.Region("BRA-593"))),
            View("237_governor", () =>
            {
                _host!.Post(w =>
                {
                    var all = w.RegionLife!.Countries["BRA"].Governors;
                    var poor = Sim.Regions.RegionModel.Of(w, "BRA").Where(r => r.Share > 0.02).MinBy(r => r.Income)!.Id;
                    all[poor].Wish = new Sim.Regions.GovernorWish("factory", w.Date, w.Date.AddMonths(6));
                    all["BRA-593"].Rebel = false;
                    foreach (var g in all.Values.Skip(3).Take(1))
                        (g.Rebel, g.Person.Loyalty) = (true, 18);
                });
                OpenRegion(_host!.Snapshot.RegionLife.Values.Where(r => r.Country == "BRA" && r.Share > 0.02).MinBy(r => r.Income)!.Id);
            }),
            View("238_governors", () => { OpenRegions("BRA"); _regionsScreen.Open(UI.RegionsScreen.Overview); }),
            View("239_governor_candidates", () =>
            {
                var region = _host!.Snapshot.RegionLife.Values.Where(r => r.Country == "BRA").MaxBy(r => r.Share)!.Id;
                _host.Post(w =>
                {
                    w.RegionLife!.Countries["BRA"].Governors[region].Election = null;
                    Sim.Regions.GovernorActions.RequestCandidates(w, "BRA", region);
                });
                OpenRegion(region);
            }),
            // Окна о заводе и протесте открываются сами.
            View("240_closure", () =>
            {
                _shotDrain = false;
                _seenEvents.UnionWith((_host!.Snapshot.Events?.Pending ?? []).Select(e => $"BRA/{e.Id}"));
                _host!.Post(w => Sim.Regions.ClosureModel.Announce(w, "BRA", w.Companies!["BRA"].List.First(x => x.Industry == "machinery" && x.Ownership != Sim.Companies.Company.State)));
            }),
            View("241_protest_place", () =>
            {
                _shotDrain = false;
                _seenEvents.UnionWith((_host!.Snapshot.Events?.Pending ?? []).Select(e => $"BRA/{e.Id}"));
                _host!.Post(w =>
                {
                    var closure = w.RegionLife!.Countries["BRA"].Closures[0];
                    var p = w.Politics!["BRA"];
                    var protest = Sim.Politics.ProtestModel.Start(w, w["BRA"], p, Sim.Society.ClassIds.Skilled, "closure", 2, region: closure.Region);
                    foreach (var near in w.War!.Map.Neighbors(closure.Region).Select(n => n.Id).Where(id => w.RegionById(id)!.Controller == "BRA").Take(3))
                        protest.Regions.Add(near);
                });
            }),
            View("242_region_trouble", () => { _shotDrain = true; OpenRegion(_host!.Snapshot.Regions!.Closures[0].Region); }),
            View("243_regions_trouble", () => { OpenRegions("BRA"); _regionsScreen.Open(UI.RegionsScreen.Overview); }),
            View("244_map_trouble", () => { CloseScreens(); SelectRegion(_map.Region(_host!.Snapshot.Regions!.Closures[0].Region)); ShowAt("BRA", 3f); }),
            View("245_society_places", () => { OpenSociety("BRA"); _society.Open(UI.SocietyScreen.Order); }),
            View("161_society_group", () => { OpenSociety("BRA"); _society.Open(_host!.Snapshot.Countries["BRA"].Politics!.Groups![0].Id); }),
            View("162_science", () => { OpenScience("BRA"); _science.Open(UI.ScienceScreen.Overview); }),
            View("163_science_branch", () => { OpenScience("BRA"); _science.Open(_data.Science.Branches[0].Id); }),
            View("164_statistics", () => OpenStatistics("BRA", "gdp_growth_trend_pct", "stats")),
            View("165_statistics_places", () => OpenStatistics("BRA", null, "places")),
            View("166_diplomacy", () => { OpenDiplomacy("ARG"); _diplomacy.ShowSection("relations"); }),
            View("167_diplomacy_treaties", () => { OpenDiplomacy("ARG"); _diplomacy.ShowSection("treaties"); }),
            View("168_diplomacy_sanctions", () => { OpenDiplomacy("ARG"); _diplomacy.ShowSection("sanctions"); }),
            View("169_diplomacy_war", () => { OpenDiplomacy("ARG"); _diplomacy.ShowSection("war"); }),
            View("170_diplomacy_blocs", () => OpenDiplomacy(null, "blocs")),
            View("171_diplomacy_council", () => OpenDiplomacy(null, "council")),
            View("172_diplomacy_fund", () => OpenDiplomacy(null, "fund")),
            View("173_war_army", () => { OpenWar(); _warScreen.ShowTab("army"); }),
            View("174_war_commander", () => { OpenWar(); _warScreen.ShowTab("commander"); }),
            View("175_war_abroad", () => { OpenWar(); _warScreen.ShowTab("abroad"); }),
            View("176_intelligence", () => OpenIntelligence("ARG")),
            View("177_intelligence_networks", () => { OpenIntelligence(null); _intelligence.ShowTab("networks"); }),
            View("178_intelligence_service", () => { OpenIntelligence(null); _intelligence.ShowTab("service"); }),
            View("179_intelligence_ministers", () => { OpenIntelligence(null); _intelligence.ShowTab("ministers"); }),
            View("181_industry", () =>
            {
                // Поддержка — чтобы на кадре были приоритетные отрасли.
                _host!.Post(w => Sim.Industry.IndustryModel.SetSupport(w, "BRA", "machinery", 2));
                OpenIndustry("BRA");
                _industry.Open(UI.IndustryScreen.Overview);
                _industry.ShowTab(UI.IndustryScreen.Supplies);
            }),
            View("182_industry_cars", () => { OpenIndustry("BRA"); _industry.Open("machinery"); }),
            View("183_companies", () => { OpenIndustry("BRA"); _industry.Open(UI.IndustryScreen.Overview); _industry.ShowTab(UI.IndustryScreen.CompanyTab); }),
            View("184_companies_cars", () => { OpenIndustry("BRA"); _industry.Open("machinery"); _industry.ShowTab(UI.IndustryScreen.CompanyTab); }),
            View("185_company", () => { OpenIndustry("BRA"); _industry.OpenCompany(_host!.Snapshot.Countries["BRA"].Companies!.First(c => c.Branch == "cars").Id); }),
            View("186_nationalization", () =>
            {
                OpenIndustry("BRA");
                _industry.OpenCompany(_host!.Snapshot.Countries["BRA"].Companies!.First(c => c.Branch == "cars" && c.Ownership != Sim.Companies.Company.State).Id);
                _industry.ShowCompanyPage(UI.IndustryScreen.CompanyControlPage);
            }),
            View("187_state_company", () =>
            {
                OpenIndustry("BRA");
                _industry.OpenCompany(_host!.Snapshot.Countries["BRA"].Companies!.First(c => c.Ownership == Sim.Companies.Company.State).Id);
                _industry.ShowCompanyPage(UI.IndustryScreen.CompanyControlPage);
            }),
            View("188_state_companies", () => { OpenIndustry("BRA"); _industry.Open(UI.IndustryScreen.Overview); _industry.ShowTab(UI.IndustryScreen.StateTab); }),
            View("189_sites", () =>
            {
                // Стройки разного возраста: на кадре карты видны и кольцо, и готовые объекты.
                _host!.Post(w =>
                {
                    var regions = w.Regions.Where(r => r.Owner == "BRA").OrderByDescending(r => r.Info.Population).ToList();
                    foreach (var (site, k, age) in new[] { ("car_plant", 0, 40), ("steel_mill", 1, 20), ("nuclear_plant", 2, 30), ("hydro_plant", 4, 90), ("oil_field", 2, 25), ("renewable_park", 3, 8) })
                        if (Sim.Infrastructure.InfrastructureModel.Start(w, "BRA", site, "budget", region: regions[k].Id))
                        {
                            var p = w.Infrastructure!["BRA"].Projects[^1];
                            (p.Started, p.Ends) = (p.Started.AddMonths(-age), p.Ends.AddMonths(-age));
                        }
                });
                OpenSites(null);
                _industry.ChooseSite("car_plant", 1);
            }),
            View("192_sites_list", () => { OpenSites(null); _industry.ShowSiteList(true); }),
            View("190_site_dialog", () =>
            {
                _shotDrain = false;
                OpenSites(null);
                var region = _data.Regions.Regions.Where(r => r.Country == "BRA").MaxBy(r => r.Population)!.Id;
                ShowSite("BRA", "electronics_plant", region, 1);
            }),
            View("191_sites_map", () =>
            {
                _shotDrain = true;
                SelectRegion(_map.Region(_data.Regions.Regions.Where(r => r.Country == "BRA").MaxBy(r => r.Population)!.Id));
                ShowAt("BRA", 3.4f);
            }),
            View("193_supply_buy", () =>
            {
                CloseScreens();
                _host!.Post(w =>
                {
                    foreach (var (seller, buyer, good, size) in new[] { ("CHN", "BRA", "electronics", 1), ("BRA", "CHN", "oil_gas", 0), ("BRA", "ARE", "agriculture", 2), ("DEU", "BRA", "machinery", 0) })
                        Sim.Industry.SupplyDeals.Sign(w, "BRA", seller, buyer, good, size);
                });
                OpenIndustry("BRA");
                _industry.OpenTrade(UI.IndustryScreen.TradeBuy, "chemicals");
            }),
            View("194_supply_sell", () => { OpenIndustry("BRA"); _industry.OpenTrade(UI.IndustryScreen.TradeSell, "oil_gas"); }),
            View("195_supply_deals", () => { OpenIndustry("BRA"); _industry.OpenTrade(UI.IndustryScreen.TradeDeals); }),
            View("200_menu_foreign", () => OpenMapMenu(MapPoint("BOL"))),
            View("201_menu_treaties", () => { OpenMapMenu(MapPoint("ARG")); _mapMenu.Choose(_mapMenu.Items.First(i => i.Text == "Договоры")); }),
            View("202_menu_own", () => OpenMapMenu(MapPoint("BRA"))),
            View("203_menu_list", () => { OpenDiplomacy(null, "blocs"); ShowCountryMenu("ARG", null, new Godot.Vector2(900, 420)); }),
            View("204_menu_map", () => { OpenMapMenu(new Godot.Vector2(1500, 300)); _mapMenu.Choose(_mapMenu.Items[^1]); }),
            View("205_stat_click", () => ShowStat("BOL", "inflation_pct")),
            View("206_hover", () => { _mouse = MapPoint("BOL"); var (region, country) = Pick(_mouse); SetHovered(region, country); }),
            View("180_scenarios", () => { _shotDrain = false; _scenarioDialog.Open(_host!.Snapshot); }),
        ];
    }

    /// <summary>Где на экране подпись страны.</summary>
    Godot.Vector2 MapPoint(string id)
    {
        var country = _map.Country(id)!;
        return (new Godot.Vector2(country.LabelX, country.LabelY) - _camera.Position) * _camera.ZoomLevel + _camera.GetViewportRect().Size / 2;
    }
}
