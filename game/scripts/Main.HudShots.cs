using Politeconomy.Sim.Events;

namespace Politeconomy.Game;

/// <summary>Кадры главного экрана (часть 11.1): Бразилия, два решения ждут, меню и карточки. Снимаются в обоих стилях (<c>--style dark</c>).</summary>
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
            CloseDialogs();
            CloseScreens();
            CloseMenus();
            HideSideCards();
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
            View("128_news", ToggleNews),
            View("129_decision", () =>
            {
                _shotDrain = false;
                if (_host!.Snapshot.Events?.Pending.FirstOrDefault() is { } pending)
                    _eventDialog.Show(pending);
            }),
            View("130_settings", () => { _shotDrain = false; OpenMenu(inGame: true); _settings.Open(); }),
        ];
    }
}
