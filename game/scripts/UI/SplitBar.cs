using Godot;

namespace Politeconomy.Game.UI;

/// <summary>
/// Целое, разделённое на части: полоса с просветами, крупные части подписаны прямо на ней. Подсказка — у каждой части;
/// если у части есть id, по ней можно щёлкнуть.
/// </summary>
public partial class SplitBar : Control
{
    const float Gap = 2;
    const int FontSize = 15;

    /// <summary>Label — что написать на полосе, Short — если Label не поместится, Tooltip — подсказка.</summary>
    public sealed record Part(double Value, Color Color, string Label, string Tooltip, string? Id = null, string Short = "");

    IReadOnlyList<Part> _parts = [];
    int _hover = -1;

    public event Action<string>? Chosen;

    public SplitBar()
    {
        CustomMinimumSize = new Vector2(80, 34);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Pass;
    }

    public void Show(IEnumerable<Part> parts)
    {
        _parts = parts.Where(p => p.Value > 0).ToList();
        QueueRedraw();
    }

    IEnumerable<(Part Part, float X, float Width)> Layout()
    {
        var total = _parts.Sum(p => p.Value);
        var x = 0f;
        foreach (var part in _parts)
        {
            var width = (float)(part.Value / total) * Size.X;
            yield return (part, x, width);
            x += width;
        }
    }

    int At(float x) => Layout().Select((p, i) => (p, i)).Where(p => x >= p.p.X && x < p.p.X + p.p.Width).Select(p => p.i).DefaultIfEmpty(-1).First();

    public override string _GetTooltip(Vector2 atPosition) => At(atPosition.X) is >= 0 and var i ? _parts[i].Tooltip : "";

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion motion)
            Hover(At(motion.Position.X));
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } click && At(click.Position.X) is >= 0 and var i && _parts[i].Id is { } id)
            Kit.Later(() => Chosen?.Invoke(id));
    }

    public override void _Notification(int what)
    {
        if (what == (int)NotificationMouseExit)
            Hover(-1);
    }

    void Hover(int part)
    {
        if (part == _hover)
            return;
        _hover = part;
        MouseDefaultCursorShape = part >= 0 && _parts[part].Id != null ? CursorShape.PointingHand : CursorShape.Arrow;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var i = 0;
        foreach (var (part, x, width) in Layout())
        {
            var color = _hover >= 0 && _hover != i ? new Color(part.Color, 0.45f) : part.Color;
            var rect = new Rect2(x, 0, Math.Max(1, width - Gap), Size.Y);
            DrawStyleBox(UiTheme.Box(color, null, width > 12 ? 4 : 0, 0, 0), rect);
            var label = new[] { part.Label, part.Short }.FirstOrDefault(t => UiTheme.Medium.GetStringSize(t, HorizontalAlignment.Left, -1, FontSize).X + 16 <= width) ?? "";
            if (label.Length > 0)
                DrawString(UiTheme.Medium, new Vector2(x + 8, Size.Y / 2 + 6), label, HorizontalAlignment.Left, -1, FontSize, Ink(part.Color));
            i++;
        }
    }

    /// <summary>Текст на закрашенном: белый или тёмный — что лучше читается.</summary>
    static Color Ink(Color back)
    {
        var (light, dark) = (Colors.White, UiPalette.Dark.Panel);
        return UiTheme.Contrast(light, back) >= UiTheme.Contrast(dark, back) ? light : dark;
    }
}
