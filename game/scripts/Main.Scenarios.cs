using Godot;
using Politeconomy.Game.UI;
using Politeconomy.Sim.Audio;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Scenarios;

namespace Politeconomy.Game;

/// <summary>
/// Сценарии с целями (этап 9.3): пункт «Сценарии» в главном меню, цель под верхней панелью, окно итогов.
/// Сценарий во время партии начинается заново: сцена перезапускается с <see cref="PendingScenario"/>.
/// </summary>
public partial class Main
{
    /// <summary>Сценарий и страна, которые начать при следующем запуске сцены.</summary>
    public static (string Scenario, string Country)? PendingScenario;

    ScenarioDialog _scenarioDialog = null!;
    GoalPanel _goalPanel = null!;
    ScenarioResultDialog _scenarioResult = null!;
    // Итог цели, который уже показан: «сценарий/страна/дата начала».
    string? _seenGoal;

    static string GoalKey(ScenarioSnapshot g) => $"{g.Scenario}/{g.Country}/{g.Since}";

    /// <summary>После меню и сохранений: пункт меню, окно выбора (на слое меню), цель и окно итогов (в интерфейсе).</summary>
    void BuildScenarios()
    {
        _scenarioDialog = new ScenarioDialog();
        _menu.GetParent().AddChild(_scenarioDialog);
        // Под окном подтверждения меню: «Начать сценарий?» должно быть поверх выбора.
        _menu.GetParent().MoveChild(_scenarioDialog, _menuConfirm.GetIndex());
        _scenarioDialog.Setup(_data, CountryName);
        _scenarioDialog.Chosen += ChooseScenario;
        // Под «Новой игрой»: [Вернуться, Продолжить, Сохранить, Загрузить, Новая игра, Сценарии, …].
        _menu.AddEntry("Сценарии", () => _scenarioDialog.Open(_host!.Snapshot), 5,
            tooltip: "Партия с целью и сроком: удвоить ВВП на душу, выиграть выборы, пережить долговой кризис.");

        _goalPanel = new GoalPanel();
        _uiRoot.AddChild(_goalPanel);
        _goalPanel.Setup(_data);
        _goalPanel.Clicked += () =>
        {
            if (_host?.Snapshot is { Goal: { } goal } snapshot && !DialogOpen)
                _scenarioResult.Show(goal, CountryName(goal.Country), snapshot);
        };
        _goalPanel.MouseEntered += () => SetHovered(null, null);
        _scenarioResult = new ScenarioResultDialog();
        _uiRoot.AddChild(_scenarioResult);
        _scenarioResult.Setup(_data);
        _scenarioResult.AnotherChosen += () =>
        {
            OpenMenu(inGame: true);
            _scenarioDialog.Open(_host!.Snapshot);
        };

        if (PendingScenario is { } pending)
        {
            PendingScenario = null;
            _host!.Post(w => ScenarioModel.Start(w, pending.Scenario, pending.Country));
        }
    }

    /// <summary>
    /// Игрок выбрал сценарий. При запуске игры (мир ещё нетронут) — сразу в партию; во время партии — подтверждение
    /// и перезапуск сцены: мир начинается заново с 1 января 2026 года.
    /// </summary>
    void ChooseScenario(string scenario, string country)
    {
        var fresh = !_menu.InGame && _host!.Snapshot.PlayerCountry == null && _host.Snapshot.Date == _data.Scenario.StartDate
                    && _host.Snapshot.Goal == null;
        if (fresh)
        {
            _scenarioDialog.Visible = false;
            _host!.Post(w => ScenarioModel.Start(w, scenario, country));
            CloseMenu();
            if (_map.Country(country) is { } c)
                SelectCountry(c, center: true);
            return;
        }
        _menuConfirm.Show("Начать сценарий?", "Текущая партия закончится, мир начнётся заново с 1 января 2026 года.", "Начать сценарий", () =>
        {
            PendingScenario = (scenario, country);
            RestartGame();
        });
    }

    /// <summary>Каждый новый снимок: цель под верхней панелью.</summary>
    void UpdateScenario(WorldSnapshot snapshot) => _goalPanel.Refresh(snapshot);

    /// <summary>Итог цели — окно, если его ещё не показывали. true — окно открыто.</summary>
    bool ShowGoalResult(WorldSnapshot snapshot)
    {
        if (snapshot.Goal is not { Active: false } goal || GoalKey(goal) == _seenGoal)
            return false;
        _seenGoal = GoalKey(goal);
        _scenarioResult.Show(goal, CountryName(goal.Country), snapshot);
        if (goal.Status == ScenarioStatus.Won)
            _sounds.Play(Sounds.Applause);
        return true;
    }

    /// <summary>
    /// Дымовой тест: в меню есть «Сценарии», окно выбора показывает сценарии и страны, выбор страны запоминается;
    /// цель Греции в долговом сценарии (в копии мира) начинается со стартового события, окно итогов открывается.
    /// </summary>
    bool SmokeScenarios(WorldSnapshot snapshot)
    {
        CloseDialogs();
        _scenarioDialog.Open(snapshot);
        _scenarioDialog.Select("debt_crisis", "GRC");
        var picked = _scenarioDialog.Visible && _scenarioDialog.SelectedScenario == "debt_crisis" && _scenarioDialog.SelectedCountry == "GRC";
        _scenarioDialog.Select("double_gdp", "GRC");
        var fallback = _scenarioDialog.SelectedCountry == _data.Scenarios.Scenario("double_gdp")!.Countries[0];
        _scenarioDialog.Visible = false;

        var world = Politeconomy.Sim.GameSetup.NewGame(_data).Simulation.World;
        var started = ScenarioModel.Start(world, "debt_crisis", "GRC") && world.Goal is { Active: true }
                      && world.Events!["GRC"].Pending.Any(p => p.Event == "scenario_debt_crisis");
        world.Defeat = new Politeconomy.Sim.Politics.Defeat(world.Date, "GRC", "А", "Б", "В");
        ScenarioModel.Day(world);
        var goal = ScenarioSnapshot.Capture(world)!;
        _scenarioResult.Show(goal, CountryName("GRC"), snapshot);
        var result = _scenarioResult.Visible && _scenarioResult.Shown == ScenarioStatus.Lost;
        _scenarioResult.Visible = false;
        return picked && fallback && started && result;
    }

    /// <summary>Дымовая проверка части 9.4: «разумный игрок» за Грецию сразу отвечает на панику на рынке долга, в «удвоении» есть Кот-д'Ивуар.</summary>
    bool SmokeScenarioBot()
    {
        var world = Politeconomy.Sim.GameSetup.NewGame(_data).Simulation.World;
        var started = ScenarioModel.Start(world, "debt_crisis", "GRC") && world.Events!["GRC"].Pending.Count > 0;
        ScenarioBot.Day(world);
        return started && world.Events!["GRC"].Pending.Count == 0 && world.Goal is { Active: true }
               && _data.Scenarios.Scenario("double_gdp")!.Countries.Contains("CIV");
    }
}
