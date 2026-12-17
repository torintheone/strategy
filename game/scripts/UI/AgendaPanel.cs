using Godot;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// «Повестка» справа под верхней панелью: 2–3 задачи от министров и партии — что сдвинуть, к какому сроку и насколько
/// продвинулись. Подсказка у задачи — кто просит, просьба целиком и награда. Щелчок по задаче открывает ведомство
/// того, кто просит (у партии — экран «Политика»); щелчок по заголовку сворачивает список.
/// </summary>
public partial class AgendaPanel : GlassPanel
{
    VBoxContainer _rows = null!;
    Label _header = null!;
    int _version = -1;
    DateOnly _date;
    bool _collapsed;

    /// <summary>Выбрана задача: пост того, кто просит, или «party».</summary>
    public event Action<string>? TaskChosen;

    /// <summary>Сколько задач показано (для дымового теста).</summary>
    public int Shown { get; private set; }

    public void Setup()
    {
        SetAnchorsPreset(LayoutPreset.TopRight);
        GrowHorizontal = GrowDirection.Begin;
        OffsetRight = -12;
        OffsetLeft = -12 - 330;
        OffsetTop = 78;
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        InitGlass(radius: 12, padH: 14, padV: 10, tint: 0.88f);
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 8);
        Body.AddChild(column);
        _header = UiTheme.Text("ПОВЕСТКА", 11, UiTheme.SemiBold, UiTheme.Accent);
        _header.MouseFilter = MouseFilterEnum.Stop;
        _header.MouseDefaultCursorShape = CursorShape.PointingHand;
        _header.TooltipText = "Задачи от министров и вашей партии. Выполните к сроку — получите награду; не успеете — министр будет разочарован. Щёлкните, чтобы свернуть или развернуть.";
        _header.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                return;
            _collapsed = !_collapsed;
            _rows.Visible = !_collapsed;
            _version = -1;
        };
        column.AddChild(_header);
        _rows = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _rows.AddThemeConstantOverride("separation", 8);
        column.AddChild(_rows);
    }

    /// <summary>Показать повестку (перерисовывается, только когда она или дата сменились); hidden — место занято панелью страны.</summary>
    public void Refresh(WorldSnapshot snapshot, bool hidden)
    {
        if (hidden || snapshot.Agenda is not { Tasks.Count: > 0 } agenda)
        {
            Visible = false;
            return;
        }
        Visible = true;
        if (agenda.Version == _version && snapshot.Date == _date)
            return;
        (_version, _date) = (agenda.Version, snapshot.Date);
        var score = agenda.Completed + agenda.Failed > 0 ? $" · ВЫПОЛНЕНО {agenda.Completed} ИЗ {agenda.Completed + agenda.Failed}" : "";
        _header.Text = (_collapsed ? "▸ " : "▾ ") + "ПОВЕСТКА" + score;
        foreach (var child in _rows.GetChildren())
            child.QueueFree();
        Shown = agenda.Tasks.Count;
        foreach (var task in agenda.Tasks)
            _rows.AddChild(Row(snapshot.Date, task));
    }

    Control Row(DateOnly today, AgendaTaskSnapshot task)
    {
        var row = new VBoxContainer { MouseFilter = MouseFilterEnum.Stop, MouseDefaultCursorShape = CursorShape.PointingHand };
        row.AddThemeConstantOverride("separation", 2);
        row.TooltipText = $"{task.Who}:\n{task.Request}\n\n{task.Reward}.\nЩёлкните, чтобы открыть {(task.Post == "party" ? "экран «Политика»" : "ведомство")}.";
        var title = UiTheme.Text(task.Title, 14, UiTheme.SemiBold, UiTheme.TextPrimary);
        title.MouseFilter = MouseFilterEnum.Ignore;
        row.AddChild(title);
        var days = task.Deadline.DayNumber - today.DayNumber;
        var urgent = days <= 60;
        var line = UiTheme.Text($"{Capital(task.Progress)} · до {Fmt.MonthYear(task.Deadline)}", 12, null, urgent ? UiTheme.Critical : UiTheme.TextSecondary);
        line.MouseFilter = MouseFilterEnum.Ignore;
        line.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        row.AddChild(line);
        row.AddChild(new Bar(task.Share, urgent ? UiTheme.Critical : UiTheme.Accent));
        var post = task.Post;
        row.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                TaskChosen?.Invoke(post);
        };
        return row;
    }

    static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>Полоса пути к цели.</summary>
    partial class Bar : Control
    {
        readonly double _value;
        readonly Color _color;

        public Bar(double value, Color color)
        {
            (_value, _color) = (value, color);
            CustomMinimumSize = new Vector2(0, 6);
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public override void _Draw()
        {
            var y = 3f;
            DrawLine(new Vector2(0, y), new Vector2(Size.X, y), new Color(1, 1, 1, 0.08f), 3, true);
            DrawLine(new Vector2(0, y), new Vector2(Size.X * (float)Math.Clamp(_value, 0, 1), y), _color, 3, true);
        }
    }
}
