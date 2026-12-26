using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Цель сценария в левой колонке под решениями: сценарий, ход к цели, сколько осталось и полоса пути. Пока цель решается —
/// цветная полоса; достигнута — зелёная, провалена — красная. Щелчок открывает окно цели.
/// </summary>
public partial class GoalPanel : CardPanel
{
    GameData _data = null!;
    Label _title = null!;
    Label _line = null!;
    ProgressLine _bar = null!;
    int _version = -1;
    DateOnly _date;

    public event Action? Clicked;

    public void Setup(GameData data)
    {
        _data = data;
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        Visible = false;
        InitCard(padH: 20, padV: 14);
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 4);
        Body.AddChild(column);
        _title = UiTheme.Text("", 17, UiTheme.SemiBold);
        _title.MouseFilter = MouseFilterEnum.Ignore;
        column.AddChild(_title);
        _line = UiTheme.Text("", 15, null, UiTheme.TextSecondary);
        _line.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _line.CustomMinimumSize = new Vector2(Hud.SideWidth - 40, 0);
        _line.MouseFilter = MouseFilterEnum.Ignore;
        column.AddChild(_line);
        _bar = new ProgressLine();
        column.AddChild(_bar);
        GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                Clicked?.Invoke();
        };
    }

    /// <summary>Каждый кадр: показать цель (перерисовывается, только когда она или дата сменились).</summary>
    public void Refresh(WorldSnapshot snapshot)
    {
        if (snapshot.Goal is not { } goal || _data.Scenarios.Scenario(goal.Scenario) is not { } record)
        {
            Visible = false;
            return;
        }
        Visible = true;
        if (goal.Version == _version && snapshot.Date == _date)
            return;
        (_version, _date) = (goal.Version, snapshot.Date);
        _title.Text = "Цель: " + record.Name;
        var progress = ScenarioText.Progress(record, goal.Value, goal.StartValue);
        _line.Text = goal.Status switch
        {
            Politeconomy.Sim.Scenarios.ScenarioStatus.Won => "Достигнута · " + progress,
            Politeconomy.Sim.Scenarios.ScenarioStatus.Lost => "Не достигнута · " + progress,
            _ => $"{Capital(progress)} · {ScenarioText.Remaining(snapshot.Date, goal.Deadline)}",
        };
        var color = goal.Status switch
        {
            Politeconomy.Sim.Scenarios.ScenarioStatus.Won => UiTheme.Good,
            Politeconomy.Sim.Scenarios.ScenarioStatus.Lost => UiTheme.Critical,
            _ => UiTheme.Accent,
        };
        // Вторая отметка — сколько срока прошло: видно, обгоняет ли игрок время.
        var elapsed = (snapshot.Date.DayNumber - goal.Since.DayNumber) / (double)Math.Max(1, goal.Deadline.DayNumber - goal.Since.DayNumber);
        _bar.Show(goal.Progress, Math.Clamp(elapsed, 0, 1), color);
        TooltipText = $"{record.Description}\n\nЦель: {ScenarioText.Goal(record)}. Срок — {Fmt.Date(goal.Deadline)}.\nПолоса — путь к цели, черта на ней — сколько прошло времени. Щёлкните, чтобы открыть подробности.";
    }

    static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>Полоса пути к цели и отметка прошедшего времени.</summary>
    partial class ProgressLine : Control
    {
        double _value;
        double _time;
        Color _color;

        public ProgressLine()
        {
            CustomMinimumSize = new Vector2(0, 16);
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public void Show(double value, double time, Color color)
        {
            (_value, _time, _color) = (value, time, color);
            QueueRedraw();
        }

        public override void _Draw()
        {
            var y = 8f;
            DrawStyleBox(UiTheme.Box(UiTheme.Track, null, 4, 0, 0), new Rect2(0, y - 4, Size.X, 8));
            if (_value > 0)
                DrawStyleBox(UiTheme.Box(_color, null, 4, 0, 0), new Rect2(0, y - 4, Math.Max(8, Size.X * (float)Math.Clamp(_value, 0, 1)), 8));
            var t = Size.X * (float)_time;
            DrawLine(new Vector2(t, 0), new Vector2(t, 16), UiTheme.TextPrimary, 2);
        }
    }
}
