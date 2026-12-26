using Godot;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>Отношение класса к перемене: название, полоса от середины (вправо — за, влево — против) и число.</summary>
public partial class MoodRow : HBoxContainer
{
    public MoodRow(string name, double shift, double scale, string? tooltip = null, float width = 290)
    {
        CustomMinimumSize = new Vector2(0, 28);
        AddThemeConstantOverride("separation", 12);
        TooltipText = tooltip ?? $"{name}: закон {(shift > 0 ? "понравится" : "не понравится")}";
        var color = shift > 0 ? UiTheme.Good : UiTheme.Critical;
        var label = UiTheme.Text(name, 16);
        label.CustomMinimumSize = new Vector2(width, 0);
        label.ClipText = true;
        label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        AddChild(label);
        AddChild(new Bar((float)(shift / scale), color));
        var value = UiTheme.Text(Fmt.Signed(shift, 0), 16, UiTheme.Numbers, color);
        value.CustomMinimumSize = new Vector2(34, 0);
        value.HorizontalAlignment = HorizontalAlignment.Right;
        AddChild(value);
    }

    sealed partial class Bar : Control
    {
        readonly float _share;
        readonly Color _color;

        public Bar(float share, Color color)
        {
            (_share, _color) = (Math.Clamp(share, -1, 1), color);
            SizeFlagsHorizontal = SizeFlags.ExpandFill;
            CustomMinimumSize = new Vector2(80, 0);
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public override void _Draw()
        {
            var middle = Size / 2;
            DrawRect(new Rect2(middle.X - 1, middle.Y - 9, 2, 18), UiTheme.Track);
            var width = middle.X * Math.Abs(_share);
            DrawStyleBox(UiTheme.Box(_color, null, 3, 0, 0), new Rect2(_share > 0 ? middle.X : middle.X - width, middle.Y - 6, width, 12));
        }
    }
}
