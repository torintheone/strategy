using Godot;

namespace Politeconomy.Game.UI;

/// <summary>Столбик группы статей на экране бюджета: сумма, столбик и название. Нажатие открывает статьи группы.</summary>
public partial class BudgetGroupBar : Button
{
    const float NameHeight = 46;
    const float AmountHeight = 32;

    string _amount = "";
    float _share;
    Color _color;

    public BudgetGroupBar()
    {
    }

    public BudgetGroupBar(string name, Color color, ButtonGroup group)
    {
        _color = color;
        ToggleMode = true;
        ButtonGroup = group;
        FocusMode = FocusModeEnum.None;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        CustomMinimumSize = new Vector2(84, 170);
        UiTheme.Row(this, 14);
        var label = UiTheme.Text(name, 13, UiTheme.Medium);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.AutowrapMode = TextServer.AutowrapMode.Word;
        label.MouseFilter = MouseFilterEnum.Ignore;
        label.SetAnchorsPreset(LayoutPreset.BottomWide);
        (label.OffsetTop, label.OffsetBottom, label.OffsetLeft, label.OffsetRight) = (-NameHeight, -4, 0, 0);
        AddChild(label);
    }

    /// <summary>Сумма над столбиком и его высота — доля от самого высокого столбика экрана.</summary>
    public void Show(string amount, double share)
    {
        if (_amount == amount && Mathf.IsEqualApprox(_share, (float)share))
            return;
        (_amount, _share) = (amount, Mathf.Clamp((float)share, 0, 1));
        QueueRedraw();
    }

    public override void _Draw()
    {
        var room = Size.Y - NameHeight - AmountHeight - 12;
        var height = Mathf.Max(3, room * _share);
        var width = Mathf.Min(72, Size.X - 24);
        var bottom = Size.Y - NameHeight - 6;
        DrawStyleBox(UiTheme.Box(_color, null, 6, 0, 0), new Rect2((Size.X - width) / 2, bottom - height, width, height));
        var size = UiTheme.SemiBold.GetStringSize(_amount, HorizontalAlignment.Left, -1, 18).X > Size.X - 6 ? 15 : 18;
        DrawString(UiTheme.SemiBold, new Vector2(0, bottom - height - 9), _amount, HorizontalAlignment.Center, Size.X, size, UiTheme.TextPrimary);
    }
}
