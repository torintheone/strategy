using Godot;

namespace Politeconomy.Game.UI;

/// <summary>
/// Полоса от нуля до значения. С дорожкой — показывает заполненность, без неё — сравнивает величины в столбце строк.
/// Значение больше края рисуется полосой с разрывом: она не в масштабе.
/// </summary>
public partial class ShareBar : Control
{
    readonly float _share;
    readonly Color _color;
    readonly bool _track;

    public ShareBar()
    {
    }

    public ShareBar(double share, Color color, bool track = false, float height = 12)
    {
        (_share, _color, _track) = ((float)share, color, track);
        CustomMinimumSize = new Vector2(60, height + 10);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Ignore;
        _height = height;
    }

    readonly float _height = 12;

    public override void _Draw()
    {
        var y = (Size.Y - _height) / 2;
        if (_track)
            DrawStyleBox(UiTheme.Box(UiTheme.Track, null, 4, 0, 0), new Rect2(0, y, Size.X, _height));
        var width = Math.Clamp(_share, 0, 1) * Size.X;
        if (width >= 1)
            DrawStyleBox(UiTheme.Box(_color, null, (int)Math.Min(4, width / 2), 0, 0), new Rect2(0, y, width, _height));
        if (_share <= 1 || _track)
            return;
        var x = Size.X * 0.86f;
        DrawColoredPolygon([new Vector2(x, y - 2), new Vector2(x + 6, y - 2), new Vector2(x, y + _height + 2), new Vector2(x - 6, y + _height + 2)], UiTheme.Panel);
    }
}
