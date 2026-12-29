using Godot;
using Politeconomy.Game.UI;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Tutorial;

namespace Politeconomy.Game;

/// <summary>
/// Главное меню, настройки, титры и обучение первым шагам (этап 8.5). Меню показывается при запуске и по Esc,
/// когда ничего не открыто; пока оно открыто, время стоит. «Новая игра» во время партии перезапускает сцену.
/// </summary>
public partial class Main
{
    /// <summary>Не показывать меню при следующем запуске сцены: «Новая игра» из меню во время партии.</summary>
    public static bool SkipMenu;

    MainMenu _menu = null!;
    SettingsDialog _settings = null!;
    CreditsDialog _credits = null!;
    ConfirmDialog _menuConfirm = null!;
    TutorialCoach _coach = null!;
    TutorialGuide? _guide;
    bool _pausedBeforeMenu;
    // Что игрок уже делал (для шагов обучения): переключал режим карты, открывал экраны и новости.
    bool _modeChanged;
    readonly HashSet<string> _screensSeen = new(StringComparer.Ordinal);
    bool _newsSeen;

    bool MenuOpen => _menu.Visible;

    /// <summary>Меню и его окна — на своём слое над всем интерфейсом.</summary>
    void BuildMenu(Theme theme)
    {
        var layer = new CanvasLayer { Layer = 20, Name = "Menu" };
        AddChild(layer);
        var root = new Control { Theme = theme, MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(root);

        _menu = new MainMenu();
        root.AddChild(_menu);
        _menu.Setup();
        _menu.ResumeChosen += CloseMenu;
        _menu.NewGameChosen += () =>
        {
            if (!_menu.InGame)
            {
                CloseMenu();
                return;
            }
            _menuConfirm.Show("Начать новую игру?", "Текущая партия закончится, мир начнётся заново с 1 января 2026 года, и вы снова выберете страну.",
                "Начать заново", RestartGame);
        };
        _menu.SettingsChosen += () => _settings.Open();
        _menu.CreditsChosen += () => _credits.Visible = true;
        _menu.ExitChosen += () =>
        {
            if (!_menu.InGame)
                Exit();
            else
                _menuConfirm.Show("Выйти из игры?", "Текущая партия закончится.", "Выйти", () => Exit());
        };

        _settings = new SettingsDialog();
        root.AddChild(_settings);
        _settings.Setup(_data, _narrator);
        _settings.Changed += () => GameSettings.Apply(GetWindow());
        _settings.StyleChosen += ChangeStyle;
        _settings.CurrencyChosen += RefreshCurrency;
        _settings.BroadcastWindowToggled += on =>
        {
            GameSettings.BroadcastWindow = on;
            _newsPanel.SetBroadcastWindow(on);
        };
        _settings.TutorialRestarted += () =>
        {
            GameSettings.TutorialDone = false;
            StartTutorial();
        };
        _credits = new CreditsDialog();
        root.AddChild(_credits);
        _credits.Setup(_data);
        _menuConfirm = new ConfirmDialog();
        root.AddChild(_menuConfirm);
        _menuConfirm.Setup();
    }

    /// <summary>Подсказка обучения — над экранами, но под окнами событий и выборов.</summary>
    void BuildCoach()
    {
        _coach = new TutorialCoach();
        _uiRoot.AddChild(_coach);
        _coach.Setup();
        _coach.NextPressed += () =>
        {
            if (_guide?.Next() == true && _guide.Finished)
                FinishTutorial();
        };
        _coach.SkipPressed += FinishTutorial;
    }

    /// <summary>В конце _Ready: меню при запуске; после «Новой игры» из меню — сразу партия и обучение.</summary>
    void ShowStartMenu()
    {
        if (RestoreAfterStyle())
        {
            SkipMenu = false;
            return;
        }
        var automated = _smoke || _shotsDir != null;
        if (!automated && !SkipMenu)
            OpenMenu(inGame: false);
        else if (!automated)
            StartTutorial();
        SkipMenu = false;
    }

    void OpenMenu(bool inGame)
    {
        if (MenuOpen || _host == null)
            return;
        _pausedBeforeMenu = _host.Snapshot.Paused;
        _host.SetPaused(true);
        SetHovered(null, null);
        _dragging = false;
        _uiRoot.Visible = false;
        _menu.Open(inGame);
        ShowSaveEntries(inGame);
    }

    void CloseMenu()
    {
        if (!MenuOpen)
            return;
        var start = !_menu.InGame;
        _menu.Visible = false;
        _settings.Visible = false;
        _credits.Visible = false;
        _menuConfirm.Visible = false;
        _saveDialog.Visible = false;
        _scenarioDialog.Visible = false;
        _uiRoot.Visible = true;
        if (start)
        {
            StartTutorial();
            _narrator.SayLine(null, Politeconomy.Sim.Voice.VoiceLines.Welcome);
        }
        else if (!_pausedBeforeMenu)
            _host?.SetPaused(false);
    }

    /// <summary>Esc при открытом меню: закрыть его окно, а если окон нет — вернуться в игру (при запуске меню не закрывается).</summary>
    void MenuEscape()
    {
        if (_settings.Visible || _credits.Visible || _menuConfirm.Visible || _saveDialog.Visible || _scenarioDialog.Visible)
        {
            _scenarioDialog.Visible = false;
            _settings.Visible = false;
            _credits.Visible = false;
            _menuConfirm.Visible = false;
            _saveDialog.Visible = false;
        }
        else if (_menu.InGame)
            CloseMenu();
    }

    void RestartGame()
    {
        SkipMenu = true;
        _host?.Dispose();
        _host = null;
        GetTree().ReloadCurrentScene();
    }

    void StartTutorial()
    {
        if (GameSettings.TutorialDone || _data.Menu.Tutorial.Count == 0)
            return;
        _guide = new TutorialGuide(_data.Menu.Tutorial);
        _coach.Reset();
        _screensSeen.Clear();
        _newsSeen = false;
        _modeChanged = false;
    }

    void FinishTutorial()
    {
        _guide?.Skip();
        _guide = null;
        _coach.Visible = false;
        GameSettings.TutorialDone = true;
    }

    /// <summary>Каждый кадр: что игрок уже сделал, какую подсказку показать и где.</summary>
    void UpdateTutorial(WorldSnapshot snapshot)
    {
        if (_guide == null)
        {
            _coach.Visible = false;
            return;
        }
        _guide.Update(TutorialFacts(snapshot));
        _coach.Show(_guide, !DialogOpen && !MenuOpen);
    }

    TutorialFacts TutorialFacts(WorldSnapshot snapshot)
    {
        if (OpenScreenId() is { } screen)
            _screensSeen.Add(screen);
        _newsSeen |= _newsPanel.Visible;
        return new(CountrySelected: _countryPanel.Visible, Playing: snapshot.PlayerCountry != null, Running: !snapshot.Paused,
            MapModeChanged: _modeChanged, Screens: _screensSeen, NewsSeen: _newsSeen);
    }

    string? OpenScreenId() =>
        _government.Visible ? "government" : _ministries.Visible ? "ministries" : _politicsScreen.Visible ? "politics" : _population.Visible ? "population" : _regionsScreen.Visible ? "regions" : _society.Visible ? "society"
        : _laws.Visible ? "laws" : _budget.Visible ? "budget" : _science.Visible ? "science" : _industry.Visible ? "industry" : _diplomacy.Visible ? "diplomacy" : _entourage.Visible ? "entourage" : null;

    /// <summary>
    /// Дымовой тест: меню открывается поверх партии и ставит время на паузу, окна настроек и титров открываются,
    /// масштаб меняется и возвращается; обучение идёт по шагам за действиями игрока и пропускается одной кнопкой.
    /// </summary>
    bool SmokeMenu(WorldSnapshot snapshot)
    {
        CloseDialogs();
        OpenMenu(inGame: true);
        var opened = MenuOpen && !_uiRoot.Visible;
        _settings.Open();
        var scale = GameSettings.UiScale;
        GameSettings.UiScale = 1.25f;
        GameSettings.Apply(GetWindow());
        var scaled = Mathf.IsEqualApprox(GetWindow().ContentScaleFactor, 1.25f);
        GameSettings.UiScale = scale;
        GameSettings.Apply(GetWindow());
        MenuEscape();
        _credits.Visible = true;
        var credits = CreditsDialog.Lines(_data) >= 10;
        MenuEscape();
        var dialogsClosed = !_settings.Visible && !_credits.Visible && MenuOpen;
        MenuEscape();
        var closed = !MenuOpen && _uiRoot.Visible;

        // Обучение: игрок уже играет за Россию — шаги «выберите страну» и «возглавьте» засчитаны сами.
        _guide = new TutorialGuide(_data.Menu.Tutorial);
        _coach.Reset();
        var welcome = _guide.Current?.Id == "welcome";
        _guide.Next();
        UpdateTutorial(snapshot);
        var skipped = _guide.Index >= 3 && _coach.ShownStep == _guide.Current?.Id && _coach.Visible;
        var saved = GameSettings.TutorialDone;
        FinishTutorial();
        GameSettings.TutorialDone = saved;
        UpdateTutorial(snapshot);
        return opened && scaled && credits && dialogsClosed && closed && welcome && skipped && !_coach.Visible;
    }
}
