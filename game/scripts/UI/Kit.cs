using Godot;

namespace Politeconomy.Game.UI;

/// <summary>
/// Общие детали экранов: подписи, столбцы, строки списков, кнопки и строки действий одного размера и вида.
/// Текст экрана — 16, пояснения — 15, заголовки разделов — 18.
/// </summary>
public static class Kit
{
    public const int Body = 16;
    public const int Note = 15;

    /// <summary>
    /// Подпись с переносом. Всегда тянется на свободное место: иначе в строке Godot сжимает её до одной буквы в ширину.
    /// </summary>
    public static Label Wrapped(string text, int size = Body, Color? color = null, Font? font = null)
    {
        var label = UiTheme.Text(text, size, font, color ?? UiTheme.TextPrimary);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return label;
    }

    /// <summary>Пояснение: мельче и тише обычного текста.</summary>
    public static Label Muted(string text) => Wrapped(text, Note, UiTheme.TextMuted);

    /// <summary>Подпись в одну строку: что не поместилось, заменяется многоточием, целиком — в подсказке.</summary>
    public static Label Line(string text, int size = Body, Color? color = null, Font? font = null)
    {
        var label = UiTheme.Text("", size, font, color ?? UiTheme.TextPrimary);
        label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        label.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        label.ClipText = true;
        label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        label.MouseFilter = Control.MouseFilterEnum.Pass;
        SetLine(label, text);
        return label;
    }

    public static void SetLine(Label line, string text) => line.Text = line.TooltipText = text;

    public static Label Title(string text)
    {
        var label = Line(text, 27, null, UiTheme.SerifBold);
        return label;
    }

    /// <summary>Заголовок раздела внутри экрана.</summary>
    public static Label Heading(string text) => UiTheme.Text(text, 18, UiTheme.SemiBold);

    /// <summary>Число или слово справа в строке.</summary>
    public static Label Value(string text, Color? color = null, int size = Body, float width = 0)
    {
        var label = UiTheme.Text(text, size, UiTheme.Numbers, color ?? UiTheme.TextPrimary);
        label.HorizontalAlignment = HorizontalAlignment.Right;
        label.VerticalAlignment = VerticalAlignment.Center;
        label.CustomMinimumSize = new Vector2(width, 0);
        return label;
    }

    /// <summary>Подсказка у подписи: сама подпись мышь не ловит, поэтому включаем это вместе с текстом.</summary>
    public static T Hint<T>(T control, string text) where T : Control
    {
        control.TooltipText = text;
        control.MouseFilter = Control.MouseFilterEnum.Pass;
        return control;
    }

    public static VBoxContainer Column(int separation = 8, float ratio = 1)
    {
        var box = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsStretchRatio = ratio };
        box.AddThemeConstantOverride("separation", separation);
        return box;
    }

    public static HBoxContainer Row(int separation = 12)
    {
        var box = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", separation);
        return box;
    }

    /// <summary>Столбец с прокруткой (место под полосу занято всегда, D-356); width 0 — на всё свободное место.</summary>
    public static ScrollContainer Scroll(float width, int separation, out VBoxContainer content)
    {
        var scroll = Hud.SteadyScroll(width);
        scroll.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        if (width <= 0)
            scroll.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var margin = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        margin.AddThemeConstantOverride("margin_right", 10);
        scroll.AddChild(margin);
        content = Column(separation);
        margin.AddChild(content);
        return scroll;
    }

    public static Control Dot(string color, float size = 12)
    {
        var dot = new Panel
        {
            CustomMinimumSize = new Vector2(size, size), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        dot.AddThemeStyleboxOverride("panel", UiTheme.Box(UiTheme.Hex(color), null, (int)(size / 2), 0, 0));
        return dot;
    }

    /// <summary>
    /// Строка списка: нажимается целиком, выбранная мягко подсвечена. Слева может стоять точка цвета, справа — слово или число.
    /// </summary>
    public static CardButton ListRow(string name, Action pressed, bool selected = false, string right = "", Color? rightColor = null, string? dot = null, Color? color = null)
    {
        var row = ListRow(pressed, selected);
        var line = Row(10);
        row.Body.AddChild(line);
        if (dot != null)
            line.AddChild(Dot(dot));
        line.AddChild(Line(name, 17, color));
        if (right.Length > 0)
            line.AddChild(Value(right, rightColor ?? UiTheme.TextMuted, Note));
        row.TooltipText = name;
        row.PassMouse();
        return row;
    }

    /// <summary>Пустая строка списка: содержимое кладётся в <see cref="CardButton.Body"/>.</summary>
    public static CardButton ListRow(Action pressed, bool selected, int padV = 6)
    {
        var row = new CardButton { ToggleMode = true, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        row.Setup(padH: 12, padV: padV, radius: 10, flat: true);
        UiTheme.Row(row, 10);
        row.SetPressedNoSignal(selected);
        row.Pressed += () =>
        {
            row.SetPressedNoSignal(selected);
            Later(pressed);
        };
        return row;
    }

    /// <summary>Строка с числом, по которой можно щёлкнуть: рука вместо стрелки и мягкая подсветка под курсором.</summary>
    public static T Clickable<T>(T row, Action pressed) where T : Control
    {
        row.MouseFilter = Control.MouseFilterEnum.Pass;
        row.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
        var hover = false;
        void Hover(bool on)
        {
            hover = on;
            row.QueueRedraw();
        }
        row.MouseEntered += () => Hover(true);
        row.MouseExited += () => Hover(false);
        row.Draw += () =>
        {
            if (hover)
                row.DrawStyleBox(UiTheme.Box(UiTheme.ButtonBg, null, 8, 0, 0), new Rect2(-8, 0, row.Size.X + 16, row.Size.Y));
        };
        row.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
                return;
            row.AcceptEvent();
            Later(pressed);
        };
        return row;
    }

    /// <summary>Обычная кнопка экрана.</summary>
    public static Button Push(string text, Action pressed, float width = 0, bool primary = false, bool critical = false)
    {
        var button = new Button
        {
            Text = text, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(width, primary ? 46 : 38), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        if (primary)
            UiTheme.Primary(button, 12, 22, 8);
        button.AddThemeFontSizeOverride("font_size", primary ? 17 : 16);
        if (critical)
            foreach (var state in new[] { "font_color", "font_hover_color", "font_focus_color" })
                button.AddThemeColorOverride(state, UiTheme.Critical);
        button.Pressed += () => Later(pressed);
        return button;
    }

    /// <summary>Один из вариантов в ряду: выбранный залит цветом, повторный щелчок по нему ничего не делает.</summary>
    public static Button Choice(string text, bool on, string tooltip, Action pressed)
    {
        var button = new Button
        {
            Text = text, ToggleMode = true, ButtonPressed = on, FocusMode = Control.FocusModeEnum.None, TooltipText = tooltip,
            CustomMinimumSize = new Vector2(0, 38), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ClipText = true,
        };
        button.AddThemeFontSizeOverride("font_size", 16);
        button.Pressed += () =>
        {
            button.SetPressedNoSignal(on);
            if (!on)
                Later(pressed);
        };
        return button;
    }

    /// <summary>Действие: название, одна-две строки о том, что будет, и кнопка (или слово) справа.</summary>
    public static HBoxContainer ActionRow(string title, string text, Control? right, Color? color = null)
    {
        var row = Row(16);
        var column = Column(0);
        row.AddChild(column);
        column.AddChild(Wrapped(title, 17, color, UiTheme.SemiBold));
        if (text.Length > 0)
            column.AddChild(Muted(text));
        if (right != null)
        {
            right.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            row.AddChild(right);
        }
        return row;
    }

    /// <summary>Главное число: подпись мелко, значение крупно, под ним — слово о том, много это или мало.</summary>
    public static Control Fact(string name, string value, string note = "", Color? color = null, string tooltip = "")
    {
        var column = Column(0);
        column.AddChild(Line(name, Note, UiTheme.TextMuted));
        column.AddChild(Line(value, 24, color, UiTheme.SemiBold));
        if (note.Length > 0)
            column.AddChild(Line(note, Note, color ?? UiTheme.TextSecondary));
        return tooltip.Length > 0 ? Hint(column, tooltip) : column;
    }

    /// <summary>Подложка для карточки внутри экрана.</summary>
    public static StyleBoxFlat CardBox(float padH = 16, float padV = 12) => UiTheme.Box(UiTheme.Tint(0.04f), null, 12, padH, padV);

    /// <summary>
    /// Выполнить после щелчка: если убрать нажатую кнопку прямо в её обработчике, отпускание мыши дойдёт до карты
    /// и закроет экран.
    /// </summary>
    public static void Later(Action action) => Callable.From(action).CallDeferred();

    public static void Clear(Node box)
    {
        foreach (var child in box.GetChildren())
        {
            box.RemoveChild(child);
            child.QueueFree();
        }
    }
}
