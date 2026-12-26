using Godot;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// «Просьбы ведомств»: 2–3 задачи от министров и партии — кто просит, что сдвинуть, к какому сроку и насколько продвинулись.
/// Щелчок по задаче открывает ведомство того, кто просит (у партии — экран «Политика»).
/// </summary>
public partial class AgendaPanel : SideCard
{
    int _version = -1;
    DateOnly _date;

    /// <summary>Выбрана задача: пост того, кто просит, или «party».</summary>
    public event Action<string>? TaskChosen;

    /// <summary>Сколько задач показано (для дымового теста).</summary>
    public int Shown { get; private set; }

    public void Setup() => InitSide("Просьбы ведомств");

    public void Open(WorldSnapshot snapshot)
    {
        Visible = true;
        _version = -1;
        Refresh(snapshot);
        if (Visible)
            AnimateIn(new Vector2(1, 0));
    }

    /// <summary>Обновить открытую карточку, когда повестка или дата сменились.</summary>
    public void Refresh(WorldSnapshot snapshot)
    {
        if (snapshot.Agenda is not { Tasks.Count: > 0 } agenda)
        {
            Visible = false;
            return;
        }
        if (agenda.Version == _version && snapshot.Date == _date)
            return;
        (_version, _date) = (agenda.Version, snapshot.Date);
        Clear(Content);
        Shown = agenda.Tasks.Count;
        foreach (var task in agenda.Tasks)
        {
            Content.AddChild(new HSeparator());
            Content.AddChild(Row(snapshot.Date, task));
        }
        if (agenda.Completed + agenda.Failed > 0)
        {
            Content.AddChild(new HSeparator());
            Content.AddChild(UiTheme.Text($"Выполнено {agenda.Completed} из {agenda.Completed + agenda.Failed}", 15, null, UiTheme.TextMuted));
        }
    }

    Control Row(DateOnly today, AgendaTaskSnapshot task)
    {
        var row = new CardButton { TooltipText = $"{task.Request}\n\nЩёлкните, чтобы открыть {(task.Post == "party" ? "экран «Партии и выборы»" : "ведомство")}." };
        row.Setup(padH: 8, padV: 6, radius: 12, flat: true);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 4);
        row.Body.AddChild(column);
        column.AddChild(UiTheme.Text(task.Who, 15, null, UiTheme.TextMuted));
        column.AddChild(UiTheme.Text(task.Title, 18, UiTheme.SemiBold));
        var urgent = task.Deadline.DayNumber - today.DayNumber <= 60;
        column.AddChild(new Bar(task.Share, urgent ? UiTheme.Critical : UiTheme.Accent));
        column.AddChild(Wrapped($"{Capital(task.Progress)} · до {Fmt.MonthYear(task.Deadline)}", urgent ? UiTheme.Critical : UiTheme.TextSecondary));
        column.AddChild(Wrapped(task.Reward + ".", UiTheme.TextMuted));
        row.PassMouse();
        var post = task.Post;
        row.Pressed += () => TaskChosen?.Invoke(post);
        return row;
    }

    static Label Wrapped(string text, Color color)
    {
        var label = UiTheme.Text(text, 15, null, color);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.CustomMinimumSize = new Vector2(Hud.RightCardWidth - 70, 0);
        return label;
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
            CustomMinimumSize = new Vector2(0, 14);
        }

        public override void _Draw()
        {
            DrawStyleBox(UiTheme.Box(UiTheme.Track, null, 4, 0, 0), new Rect2(0, 3, Size.X, 8));
            if (_value > 0)
                DrawStyleBox(UiTheme.Box(_color, null, 4, 0, 0), new Rect2(0, 3, Math.Max(8, Size.X * (float)Math.Clamp(_value, 0, 1)), 8));
        }
    }
}

/// <summary>Кнопка под решениями слева: «Просьбы ведомств: 3».</summary>
public partial class AgendaButton : CardButton
{
    Label _text = null!;

    public void Setup()
    {
        Setup(padH: 20, padV: 8);
        Floor = new Vector2(0, 56);
        Visible = false;
        TooltipText = "Чего хотят министры и ваша партия. Выполните к сроку — получите награду.";
        var row = new HBoxContainer();
        Body.AddChild(row);
        _text = UiTheme.Text("", 17, UiTheme.Medium);
        _text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _text.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(_text);
        row.AddChild(new GlyphIcon("right", UiTheme.TextPrimary, 20));
        PassMouse();
    }

    public void Show(int count)
    {
        Visible = count > 0;
        _text.Text = $"Просьбы ведомств: {count}";
    }
}
