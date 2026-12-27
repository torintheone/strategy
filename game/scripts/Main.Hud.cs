using Godot;
using Politeconomy.Game.UI;
using Politeconomy.Sim.Engine;

namespace Politeconomy.Game;

/// <summary>
/// Главный экран (часть 11.1): слева вверху — страна и решения, справа вверху — показатели и меню, внизу — разделы и время,
/// по нижним углам — выбор карты и новости. Справа под показателями — место для одной карточки: досье страны, состояние
/// страны, просьбы ведомств или новости; новая закрывает прежнюю.
/// </summary>
public partial class Main
{
    CountryCard _countryCard = null!;
    VBoxContainer _leftColumn = null!;
    VBoxContainer _tasks = null!;
    EventsTray _eventsTray = null!;
    AgendaButton _agendaButton = null!;
    StatusBar _statusBar = null!;
    StatusCard _statusCard = null!;
    Dock _dock = null!;
    SectionMenu _sectionMenu = null!;
    float _hudWidth;

    void BuildHud()
    {
        _leftColumn = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _leftColumn.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        (_leftColumn.OffsetLeft, _leftColumn.OffsetTop) = (Hud.Margin, Hud.Margin);
        _leftColumn.AddThemeConstantOverride("separation", (int)Hud.Gap);
        _uiRoot.AddChild(_leftColumn);
        _countryCard = new CountryCard();
        _leftColumn.AddChild(_countryCard);
        _countryCard.Setup(_data);
        _countryCard.Pressed += () =>
        {
            if (_host!.Snapshot.PlayerCountry is { } id)
                SelectCountry(_map.Country(id), center: true);
        };
        _tasks = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _tasks.AddThemeConstantOverride("separation", 10);
        _leftColumn.AddChild(_tasks);
        _eventsTray = new EventsTray();
        _tasks.AddChild(_eventsTray);
        _eventsTray.Setup();
        _eventsTray.Chosen += id =>
        {
            if (!DialogOpen && _host?.Snapshot.Events?.Pending.FirstOrDefault(p => p.Id == id) is { } pending)
            {
                _eventDialog.Show(pending);
                PauseForDialog();
            }
        };
        _agendaButton = new AgendaButton();
        _tasks.AddChild(_agendaButton);
        _agendaButton.Setup();
        _agendaButton.Pressed += ToggleAgenda;

        var top = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        top.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        top.GrowHorizontal = Control.GrowDirection.Begin;
        (top.OffsetLeft, top.OffsetRight, top.OffsetTop) = (-Hud.Margin, -Hud.Margin, Hud.Margin);
        top.AddThemeConstantOverride("separation", (int)Hud.Gap);
        _uiRoot.AddChild(top);
        _statusBar = new StatusBar();
        top.AddChild(_statusBar);
        _statusBar.Setup(_data);
        _statusBar.Pressed += ToggleStatus;
        var menu = new CardButton { Floor = new Vector2(Hud.CardHeight, Hud.CardHeight), TooltipText = "Меню: сохранить, загрузить, настройки (Esc)" };
        top.AddChild(menu);
        menu.Setup(padH: 20, padV: 20);
        menu.Body.AddChild(new GlyphIcon("menu", UiTheme.TextPrimary));
        menu.Pressed += () => OpenMenu(inGame: true);

        _dock = new Dock();
        _uiRoot.AddChild(_dock);
        _dock.Setup(_data);
        _dock.PauseToggled += () => _host!.TogglePause();
        _dock.SpeedChosen += speed => _host!.SetSpeed(speed);
        _dock.SectionChosen += (section, button) =>
        {
            var same = _sectionMenu.Section == section.Id;
            CloseMenus();
            if (same)
                return;
            _sectionMenu.Open(section, button);
            _dock.SetMenu(section.Id);
        };
        _modePanel.MenuOpened += () => CloseMenus(keepModes: true);

        _statusCard = new StatusCard();
        _uiRoot.AddChild(_statusCard);
        _statusCard.Setup(_data);
        _statusCard.Closed += () => _statusCard.Visible = false;
        _statusCard.StatRequested += stat => ShowStat(_host!.Snapshot.PlayerCountry!, stat);
        _statusCard.CompareRequested += () => ToggleScreen("statistics");

        foreach (var panel in new Control[] { _countryCard, _statusBar, menu, _dock, _statusCard })
            panel.MouseEntered += () => SetHovered(null, null);
    }

    /// <summary>Меню раздела — над экранами, поэтому создаётся после них.</summary>
    void BuildSectionMenu()
    {
        _sectionMenu = new SectionMenu();
        _uiRoot.AddChild(_sectionMenu);
        _sectionMenu.Setup();
        _sectionMenu.MouseEntered += () => SetHovered(null, null);
        _sectionMenu.ScreenChosen += screen =>
        {
            CloseMenus();
            if (OpenScreenName() != screen)
                ToggleScreen(screen);
        };
    }

    bool MenusOpen => _mapMenu.Visible || _sectionMenu.Visible || _modePanel.MenuOpen;

    /// <summary>Закрыть меню раздела и меню карты: выбор сделан, щёлкнули мимо или открылось другое.</summary>
    void CloseMenus(bool keepModes = false)
    {
        if (_mapMenu.Visible)
            _mapMenu.Close();
        if (_sectionMenu.Visible)
        {
            _sectionMenu.Close();
            _dock.SetMenu(null);
        }
        if (!keepModes && _modePanel.MenuOpen)
            _modePanel.CloseMenu();
    }

    void ToggleStatus()
    {
        var open = _statusCard.Visible;
        HideSideCards();
        if (open || _host == null)
            return;
        ClearRightSide();
        _statusCard.Open(_host.Snapshot);
    }

    void ToggleAgenda()
    {
        var open = _agendaPanel.Visible;
        HideSideCards();
        if (open || _host == null)
            return;
        ClearRightSide();
        _agendaPanel.Open(_host.Snapshot);
    }

    bool SideCardOpen => _statusCard.Visible || _agendaPanel.Visible || _newsPanel.Visible;

    void HideSideCards()
    {
        _statusCard.Visible = false;
        _agendaPanel.Visible = false;
        _newsPanel.Visible = false;
    }

    /// <summary>Освободить место справа: закрыть экран и досье.</summary>
    void ClearRightSide()
    {
        CloseMenus();
        CloseScreens();
        if (_countryPanel.Visible)
            SelectRegion(null);
    }

    /// <summary>Каждый кадр: что видно при открытом экране или окне и ширина угловых карточек по ширине окна.</summary>
    void LayoutHud()
    {
        var screen = ScreenOpen;
        if (DialogOpen)
            CloseMenus();
        if (screen || DialogOpen)
            _statusCard.Visible = _agendaPanel.Visible = false;
        if (screen)
            _newsPanel.Visible = false;
        _newsTicker.Visible = !screen;
        // Война и разведка занимают только правую часть экрана — решения слева остаются.
        _tasks.Visible = !screen || _warScreen.Visible || _intelligence.Visible;

        var width = _uiRoot.Size.X;
        if (width == _hudWidth || width <= 0)
            return;
        _hudWidth = width;
        var (dock, left, right) = Hud.Widths(width);
        (_dock.OffsetLeft, _dock.OffsetRight) = (-dock / 2, dock / 2);
        _modePanel.SetWidth(left);
        _newsTicker.SetWidth(right);
    }

    /// <summary>Новый снимок мира: показатели, решения, время.</summary>
    void UpdateHud(WorldSnapshot snapshot)
    {
        _countryCard.Show(snapshot);
        _statusBar.Show(snapshot);
        _dock.Show(snapshot);
        _eventsTray.Show(snapshot.Events?.Pending);
        _agendaButton.Show(snapshot.Agenda?.Tasks.Count ?? 0);
        if (_statusCard.Visible)
            _statusCard.Refresh(snapshot);
        if (_agendaPanel.Visible)
            _agendaPanel.Refresh(snapshot);
    }

    string? OpenScreenName() => ScreenOpen ? _dock.Active : null;

    /// <summary>
    /// Дымовой тест: меню каждого раздела открывается и ведёт на свои экраны, меню карты открывается и закрывается,
    /// карточка состояния страны показывает слова обо всех показателях, крупный масштаб не сталкивает карточки.
    /// </summary>
    bool SmokeHud(WorldSnapshot snapshot)
    {
        CloseDialogs();
        CloseScreens();
        var ok = true;
        foreach (var section in _data.Interface.Sections)
        {
            _sectionMenu.Open(section, _dock);
            ok &= _sectionMenu.Visible && _sectionMenu.Section == section.Id;
            foreach (var screen in section.Screens)
            {
                CloseMenus();
                ToggleScreen(screen.Id);
                var opened = ScreenOpen && OpenScreenName() == screen.Id;
                if (!opened)
                    GD.PrintErr($"SMOKE главный экран: не открылся {screen.Id}");
                ok &= opened;
                CloseScreens();
            }
        }
        _modePanel.OpenMenu();
        ok &= MenusOpen;
        CloseMenus();
        ok &= !MenusOpen;
        ToggleStatus();
        ok &= _statusCard.Visible && _statusCard.Shown == _data.Interface.Status.Count;
        ToggleStatus();
        ok &= !_statusCard.Visible;
        foreach (var width in new[] { 1536f, 1920f, 2560f })
        {
            var (dock, left, right) = Hud.Widths(width);
            ok &= left >= 280 && right >= 280 && dock + left + right + 2 * Hud.Margin < width;
        }
        return ok;
    }
}
