using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Scenarios;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Окно цели сценария. Итоги — когда цель достигнута или провалена: почему, мерка цели, главные показатели страны
/// на старте и в конце; можно продолжить партию без цели или выбрать другой сценарий. Пока цель решается
/// (щелчок по цели вверху) — то же окно с показателями на сегодня.
/// </summary>
public partial class ScenarioResultDialog : ModalDialog
{
    GameData _data = null!;

    /// <summary>«Другой сценарий»: открыть выбор сценария.</summary>
    public event Action? AnotherChosen;

    /// <summary>Что показано: won, lost или active (для дымового теста).</summary>
    public string? Shown { get; private set; }

    public void Setup(GameData data)
    {
        _data = data;
        InitDialog(600);
    }

    public void Show(ScenarioSnapshot goal, string countryName, WorldSnapshot snapshot)
    {
        if (_data.Scenarios.Scenario(goal.Scenario) is not { } record)
            return;
        ClearContent();
        ClearButtons();
        Shown = goal.Status;
        var ended = goal.Ended ?? snapshot.Date;
        Title.Text = goal.Status switch
        {
            ScenarioStatus.Won => $"Цель достигнута: {record.Name}",
            ScenarioStatus.Lost => $"Цель не достигнута: {record.Name}",
            _ => $"Цель: {record.Name}",
        };
        var months = (ended.Year - goal.Since.Year) * 12 + ended.Month - goal.Since.Month;
        Subtitle.Text = goal.Active
            ? $"{countryName} · {ScenarioText.Goal(record)} · {ScenarioText.Remaining(snapshot.Date, goal.Deadline)} (до {Fmt.Date(goal.Deadline)})"
            : $"{countryName} · с {Fmt.Date(goal.Since)} по {Fmt.Date(ended)} — {ScenarioText.Duration(months)}";

        if (goal.Reason != null)
            Content.AddChild(Line(goal.Reason, 16, goal.Status == ScenarioStatus.Won ? UiTheme.AccentStrong : UiTheme.TextPrimary, UiTheme.Medium));
        Content.AddChild(Line("Цель — " + ScenarioText.Goal(record) + ". Итог: " + ScenarioText.Progress(record, goal.Value, goal.StartValue) + ".", 14));
        Content.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });

        var end = goal.Active || goal.End.Count == 0 ? Current(snapshot, goal.Country) : goal.End;
        var header = new HBoxContainer();
        header.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        header.AddChild(Cell("на старте", 130, UiTheme.TextMuted, UiTheme.Regular));
        header.AddChild(UiTheme.Text("  ", 14));
        header.AddChild(Cell(goal.Active ? "сейчас" : "в конце", 130, UiTheme.TextMuted, UiTheme.Regular));
        Content.AddChild(header);
        foreach (var id in PoliticsActions.ReignStats)
        {
            if (!goal.Start.TryGetValue(id, out var start) || !end.TryGetValue(id, out var now))
                continue;
            var def = _data.Indicator(id);
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            var name = UiTheme.Text(def.Name, 14, null, UiTheme.TextSecondary);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(name);
            row.AddChild(Cell(Fmt.Value(def.Format, start, def.Unit), 130, UiTheme.TextMuted));
            row.AddChild(UiTheme.Text("→", 14, null, UiTheme.TextMuted));
            row.AddChild(Cell(Fmt.Value(def.Format, now, def.Unit), 130));
            Content.AddChild(row);
        }

        if (goal.Active)
            AddButton("Закрыть", true, () => Visible = false);
        else
        {
            Content.AddChild(Line(goal.Status == ScenarioStatus.Won
                ? "Партию можно продолжать — уже без цели, сколько захотите."
                : "Партию можно продолжать без цели или попробовать другой сценарий.", 13, UiTheme.TextMuted));
            AddButton("Другой сценарий", false, () =>
            {
                Visible = false;
                AnotherChosen?.Invoke();
            });
            AddButton("Продолжить без цели", true, () => Visible = false);
        }
        Visible = true;
    }

    static IReadOnlyDictionary<string, double> Current(WorldSnapshot snapshot, string country) =>
        snapshot.Countries.GetValueOrDefault(country)?.Stats is { } stats
            ? PoliticsActions.ReignStats.Where(stats.ContainsKey).ToDictionary(id => id, id => stats[id].Value)
            : new Dictionary<string, double>();
}
