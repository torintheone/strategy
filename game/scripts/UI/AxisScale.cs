using Godot;
using Politeconomy.Sim.Data;

namespace Politeconomy.Game.UI;

/// <summary>
/// Одна ось взглядов: подписи краёв («перераспределение» — «рынок»), линия с отметкой середины и точка позиции.
/// Вторая, полупрозрачная точка — средние взгляды страны (для сравнения).
/// </summary>
public partial class AxisScale : Control
{
    string _low = "";
    string _high = "";
    double _value;
    double? _mean;
    Color _color = UiTheme.Accent;
    const int FontSize = 15;
    const float LabelWidth = 150;

    readonly bool _bare;

    /// <summary>Bare — без подписей краёв: они стоят в заголовке таблицы.</summary>
    public AxisScale(bool bare = false)
    {
        _bare = bare;
        CustomMinimumSize = new Vector2(0, 28);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void Show(AxisRecord axis, double value, Color color, double? mean = null)
    {
        (_low, _high, _value, _color, _mean) = (axis.Low, axis.High, value, color, mean);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var font = UiTheme.Regular;
        var lowWidth = font.GetStringSize(_low, HorizontalAlignment.Left, -1, FontSize).X;
        if (!_bare)
        {
            DrawString(font, new Vector2(LabelWidth - lowWidth, 19), _low, HorizontalAlignment.Left, -1, FontSize, UiTheme.TextMuted);
            DrawString(font, new Vector2(Size.X - LabelWidth + 8, 19), _high, HorizontalAlignment.Left, LabelWidth - 6, FontSize, UiTheme.TextMuted);
        }
        var left = _bare ? 8 : LabelWidth + 10;
        var right = Size.X - (_bare ? 8 : LabelWidth);
        const float y = 14;
        DrawLine(new Vector2(left, y), new Vector2(right, y), UiTheme.Track, 4, true);
        var middle = (left + right) / 2;
        DrawLine(new Vector2(middle, y - 7), new Vector2(middle, y + 7), UiTheme.Tint(0.25f), 1);
        float X(double v) => left + (right - left) * (float)((Math.Clamp(v, -100, 100) + 100) / 200);
        if (_mean is { } m)
            DrawCircle(new Vector2(X(m), y), 6, UiTheme.Tint(0.25f));
        DrawCircle(new Vector2(X(_value), y), 8.5f, UiTheme.Panel);
        DrawCircle(new Vector2(X(_value), y), 7, _color);
    }
}
