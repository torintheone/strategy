using Godot;

namespace Politeconomy.Game.UI;

/// <summary>Большая круглая кнопка в середине нижней панели: запустить время или остановить.</summary>
public partial class PlayButton : Button
{
    const float Diameter = 84;
    bool _paused = true;

    public PlayButton()
    {
        CustomMinimumSize = new Vector2(Diameter, Diameter);
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        FocusMode = FocusModeEnum.None;
        AddThemeStyleboxOverride("normal", UiTheme.Box(UiTheme.Accent, null, (int)Diameter / 2, 0, 0));
        AddThemeStyleboxOverride("hover", UiTheme.Box(UiTheme.AccentStrong, null, (int)Diameter / 2, 0, 0));
        AddThemeStyleboxOverride("pressed", UiTheme.Box(UiTheme.AccentStrong, null, (int)Diameter / 2, 0, 0));
    }

    public bool Paused
    {
        get => _paused;
        set
        {
            if (_paused == value)
                return;
            _paused = value;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        // Значки рисуются сами: в шрифте нет символов ▶ и ⏸.
        var c = Size / 2;
        if (_paused)
            DrawColoredPolygon([c + new Vector2(-8, -13), c + new Vector2(14, 0), c + new Vector2(-8, 13)], UiTheme.OnAccent);
        else
        {
            DrawRect(new Rect2(c.X - 11, c.Y - 12, 7, 24), UiTheme.OnAccent);
            DrawRect(new Rect2(c.X + 4, c.Y - 12, 7, 24), UiTheme.OnAccent);
        }
    }
}
