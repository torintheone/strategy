using Godot;

namespace Politeconomy.Game.UI;

/// <summary>Карточка-кнопка: выглядит как <see cref="CardPanel"/>, нажимается целиком, растёт под содержимое <see cref="Body"/>.</summary>
public partial class CardButton : Button
{
    Vector2 _floor;

    public MarginContainer Body { get; private set; } = null!;

    /// <summary>Наименьший размер карточки: меньше она не станет, даже если содержимое меньше.</summary>
    public Vector2 Floor
    {
        get => _floor;
        set
        {
            _floor = value;
            FitBody();
        }
    }

    public void Setup(int padH = 20, int padV = 10, int radius = 18, bool flat = false)
    {
        FocusMode = FocusModeEnum.None;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        var normal = flat ? new StyleBoxFlat { BgColor = Colors.Transparent } : UiTheme.Card(radius);
        var hover = flat ? UiTheme.Box(UiTheme.ButtonBg, null, radius, 0, 0) : UiTheme.Card(radius);
        if (!flat)
            hover.BgColor = UiTheme.ButtonBg;
        AddThemeStyleboxOverride("normal", normal);
        AddThemeStyleboxOverride("hover", hover);
        AddThemeStyleboxOverride("pressed", hover);
        AddThemeStyleboxOverride("hover_pressed", hover);
        AddThemeStyleboxOverride("disabled", normal);
        Body = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        Body.SetAnchorsPreset(LayoutPreset.FullRect);
        Body.AddThemeConstantOverride("margin_left", padH);
        Body.AddThemeConstantOverride("margin_right", padH);
        Body.AddThemeConstantOverride("margin_top", padV);
        Body.AddThemeConstantOverride("margin_bottom", padV);
        AddChild(Body);
        Body.MinimumSizeChanged += FitBody;
        FitBody();
    }

    /// <summary>Встроенная кнопка считает размер только по своей надписи, поэтому размер содержимого передаём ей сами.</summary>
    void FitBody() => CustomMinimumSize = Body == null ? _floor : _floor.Max(Body.GetCombinedMinimumSize());

    /// <summary>Подписи и коробки внутри карточки не перехватывают мышь.</summary>
    public void PassMouse() => PassMouse(Body);

    static void PassMouse(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            if (child is Control control)
                control.MouseFilter = MouseFilterEnum.Ignore;
            PassMouse(child);
        }
    }
}
