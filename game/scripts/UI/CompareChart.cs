using Godot;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Сравнение стран по одному показателю: линия на каждую страну её цветом по годам, последняя точка — «сейчас»
/// (к ней ведёт пунктир). Медиана мира — тонкий серый пунктир. Справа у конца линий — подписи со значением,
/// под курсором — вертикальная линия и табличка со всеми странами в этом году.
/// </summary>
public partial class CompareChart : Control
{
    /// <summary>Линия: подпись, цвет, значения по столбцам (NaN — нет данных), пунктир ли (медиана мира).</summary>
    public sealed record Series(string Label, Color Color, IReadOnlyList<double> Values, bool Dashed = false);

    IReadOnlyList<string> _columns = [];
    IReadOnlyList<Series> _series = [];
    string _format = "number1";
    string? _unit;
    bool _lastIsNow;
    int _hover = -1;

    const float Top = 12;
    const float Bottom = 20;
    const float Left = 56;
    const float Right = 150;
    const int FontSize = 11;

    public CompareChart()
    {
        CustomMinimumSize = new Vector2(0, 260);
        MouseFilter = MouseFilterEnum.Pass;
    }

    /// <summary>Columns — подписи столбцов (годы, последний может быть «сейчас»); у серий значения по тем же столбцам.</summary>
    public void Show(IReadOnlyList<string> columns, IReadOnlyList<Series> series, string format, string? unit, bool lastIsNow)
    {
        (_columns, _series, _format, _unit, _lastIsNow) = (columns, series, format, unit, lastIsNow);
        _hover = -1;
        QueueRedraw();
    }

    (double Min, double Max) Range()
    {
        var values = _series.SelectMany(s => s.Values).Where(double.IsFinite).ToList();
        var min = values.Min();
        var max = values.Max();
        var pad = Math.Max((max - min) * 0.1, Math.Max(Math.Abs(max), 1) * 0.02);
        if (_format == "rating")
            pad = Math.Max(pad, 1.5);
        var floor = min >= 0 ? 0 : double.NegativeInfinity;
        return (Math.Max(floor, min - pad), max + pad);
    }

    float X(int i) => Left + (_columns.Count <= 1 ? (Size.X - Left - Right) / 2 : (Size.X - Left - Right) * i / (_columns.Count - 1));

    float Y(double v, double min, double max) => Top + (Size.Y - Top - Bottom) * (float)(1 - (v - min) / (max - min));

    public override void _Draw()
    {
        if (_columns.Count == 0 || !_series.Any(s => s.Values.Any(double.IsFinite)))
        {
            DrawString(UiTheme.Regular, new Vector2(Left, Size.Y / 2), "Нет данных", HorizontalAlignment.Left, -1, 13, UiTheme.TextMuted);
            return;
        }
        var (min, max) = Range();
        var grid = new Color(1, 1, 1, 0.06f);
        for (var g = 0; g <= 3; g++)
        {
            var value = min + (max - min) * g / 3;
            var y = Y(value, min, max);
            DrawLine(new Vector2(Left, y), new Vector2(Size.X - Right + 8, y), grid, 1);
            var text = Fmt.Compact(_format, value);
            var w = UiTheme.Numbers.GetStringSize(text, HorizontalAlignment.Left, -1, FontSize).X;
            DrawString(UiTheme.Numbers, new Vector2(Left - 8 - w, y + 4), text, HorizontalAlignment.Left, -1, FontSize, UiTheme.TextMuted);
        }

        // Сначала медиана мира (под линиями стран), потом страны; страна игрока — первая серия — рисуется последней, поверх всех.
        foreach (var s in _series.Where(s => s.Dashed).Concat(_series.Where(s => !s.Dashed).Reverse()))
            DrawSeries(s, min, max);

        var labels = _series
            .Select(s => (s, Value: s.Values.LastOrDefault(double.IsFinite, double.NaN)))
            .Where(x => double.IsFinite(x.Value))
            .OrderBy(x => Y(x.Value, min, max))
            .ToList();
        var placed = new List<float>();
        foreach (var (s, value) in labels)
        {
            var y0 = Y(value, min, max);
            var y = placed.Count > 0 ? Math.Max(y0, placed[^1] + 14) : y0;
            placed.Add(y);
            var x = Size.X - Right + 14;
            DrawCircle(new Vector2(x, y), 3.5f, s.Color);
            DrawString(UiTheme.Medium, new Vector2(x + 8, y + 4), $"{Short(s.Label)} {Fmt.Compact(_format, value)}", HorizontalAlignment.Left,
                Right - 26, FontSize, s.Dashed ? UiTheme.TextMuted : UiTheme.TextSecondary);
        }

        var marks = new SortedSet<int> { 0, _columns.Count - 1 };
        if (_columns.Count > 6)
            marks.Add((_columns.Count - 1) / 2);
        foreach (var i in marks)
        {
            var text = _columns[i];
            var w = UiTheme.Numbers.GetStringSize(text, HorizontalAlignment.Left, -1, FontSize).X;
            var x = Math.Clamp(X(i) - w / 2, Left - 4, Size.X - Right - w);
            DrawString(UiTheme.Numbers, new Vector2(x, Size.Y - 4), text, HorizontalAlignment.Left, -1, FontSize, UiTheme.TextMuted);
        }

        if (_hover >= 0 && _hover < _columns.Count)
            DrawHover(_hover, min, max);
    }

    void DrawSeries(Series s, double min, double max)
    {
        var indices = Enumerable.Range(0, Math.Min(_columns.Count, s.Values.Count)).Where(i => double.IsFinite(s.Values[i])).ToList();
        var points = indices.Select(i => new Vector2(X(i), Y(s.Values[i], min, max))).ToArray();
        var color = s.Dashed ? new Color(UiTheme.TextMuted, 0.8f) : s.Color;
        if (points.Length == 0)
            return;
        var nowSplit = _lastIsNow && indices[^1] == _columns.Count - 1 && points.Length > 1;
        var solid = nowSplit ? points[..^1] : points;
        if (s.Dashed)
        {
            for (var i = 0; i + 1 < points.Length; i++)
                DrawDashedLine(points[i], points[i + 1], color, 1.5f, 5, true, true);
        }
        else
        {
            if (solid.Length > 1)
                DrawPolyline(solid, color, 2, true);
            if (nowSplit)
                DrawDashedLine(points[^2], points[^1], color, 2, 4, true, true);
        }
        DrawCircle(points[^1], s.Dashed ? 2.5f : 3.5f, color);
    }

    static string Short(string label) => label.Length > 13 ? label[..12] + "…" : label;

    void DrawHover(int i, double min, double max)
    {
        var x = X(i);
        DrawLine(new Vector2(x, Top), new Vector2(x, Size.Y - Bottom), new Color(1, 1, 1, 0.25f), 1);
        var rows = _series.Where(s => i < s.Values.Count && double.IsFinite(s.Values[i])).OrderByDescending(s => s.Values[i]).ToList();
        foreach (var s in rows)
        {
            var y = Y(s.Values[i], min, max);
            DrawCircle(new Vector2(x, y), 5, UiTheme.PanelRaised);
            DrawCircle(new Vector2(x, y), 3.5f, s.Dashed ? UiTheme.TextMuted : s.Color);
        }
        const float lineHeight = 16;
        const float width = 210f;
        var height = 10 + lineHeight * (rows.Count + 1);
        var left = x + 12 + width > Size.X ? x - 12 - width : x + 12;
        DrawStyleBox(UiTheme.Box(UiTheme.PanelRaised, UiTheme.PanelBorder, 8, 0, 0), new Rect2(left, Top, width, height));
        DrawString(UiTheme.Medium, new Vector2(left + 10, Top + 16), _columns[i], HorizontalAlignment.Left, -1, 12, UiTheme.TextPrimary);
        for (var r = 0; r < rows.Count; r++)
        {
            var y = Top + 16 + lineHeight * (r + 1);
            DrawCircle(new Vector2(left + 14, y - 4), 3.5f, rows[r].Dashed ? UiTheme.TextMuted : rows[r].Color);
            DrawString(UiTheme.Regular, new Vector2(left + 24, y), Short(rows[r].Label), HorizontalAlignment.Left, 100, 12, UiTheme.TextSecondary);
            var value = Fmt.Value(_format, rows[r].Values[i], _unit);
            var w = UiTheme.Numbers.GetStringSize(value, HorizontalAlignment.Left, -1, 12).X;
            DrawString(UiTheme.Numbers, new Vector2(left + width - 10 - w, y), value, HorizontalAlignment.Left, -1, 12, UiTheme.TextPrimary);
        }
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseMotion motion || _columns.Count == 0)
            return;
        var width = Size.X - Left - Right;
        var i = _columns.Count == 1 ? 0 : Math.Clamp((int)Math.Round((motion.Position.X - Left) / width * (_columns.Count - 1)), 0, _columns.Count - 1);
        if (motion.Position.X > Size.X - Right + 8)
            i = -1;
        if (i == _hover)
            return;
        _hover = i;
        QueueRedraw();
    }

    public override void _Notification(int what)
    {
        if (what == (int)NotificationMouseExit && _hover >= 0)
        {
            _hover = -1;
            QueueRedraw();
        }
    }
}
