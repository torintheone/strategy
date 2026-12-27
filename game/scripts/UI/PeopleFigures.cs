using Godot;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Сто человечков: страна, сжатая до ста людей. Каждая доля — свой цвет, доли идут столбцами слева направо. Под курсором
/// доля выделяется, остальные бледнеют; в подсказке — кто это и сколько их.
/// </summary>
public partial class PeopleFigures : Control
{
    const int Columns = 20;
    const int Rows = 5;

    IReadOnlyList<(int Count, Color Color, string Name)> _parts = [];
    int _hover = -1;

    public PeopleFigures()
    {
        CustomMinimumSize = new Vector2(420, 190);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Pass;
    }

    /// <summary>Доли в людях из ста; сумма — 100.</summary>
    public void Show(IReadOnlyList<(int Count, Color Color, string Name)> parts)
    {
        _parts = parts;
        QueueRedraw();
    }

    Vector2 Cell => new(Size.X / Columns, Size.Y / Rows);

    int PartAt(int person)
    {
        for (var i = 0; i < _parts.Count; i++)
            if ((person -= _parts[i].Count) < 0)
                return i;
        return -1;
    }

    int PartAt(Vector2 at)
    {
        var (x, y) = ((int)(at.X / Cell.X), (int)(at.Y / Cell.Y));
        return x is < 0 or >= Columns || y is < 0 or >= Rows ? -1 : PartAt(x * Rows + y);
    }

    public override string _GetTooltip(Vector2 atPosition) =>
        PartAt(atPosition) is >= 0 and var i ? $"{_parts[i].Name}: {_parts[i].Count} из 100 человек" : "";

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion motion)
            Hover(PartAt(motion.Position));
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
        QueueRedraw();
    }

    public override void _Draw()
    {
        var cell = Cell;
        // Человечек вдвое выше своей ширины: голова и туловище.
        var height = Math.Min(cell.Y - 6, (cell.X - 4) * 2);
        for (var person = 0; person < Columns * Rows; person++)
        {
            var part = PartAt(person);
            if (part < 0)
                return;
            var color = _parts[part].Color;
            if (_hover >= 0 && _hover != part)
                color = new Color(color, 0.25f);
            var center = new Vector2((person / Rows + 0.5f) * cell.X, (person % Rows + 0.5f) * cell.Y);
            var head = height * 0.17f;
            DrawCircle(center + new Vector2(0, -height / 2 + head), head, color, true, -1, true);
            var body = new Rect2(center.X - height * 0.22f, center.Y - height / 2 + head * 2 + 2, height * 0.44f, height - head * 2 - 2);
            var box = UiTheme.Box(color, null, (int)(height * 0.2f), 0, 0);
            box.CornerRadiusBottomLeft = box.CornerRadiusBottomRight = 3;
            DrawStyleBox(box, body);
        }
    }
}
