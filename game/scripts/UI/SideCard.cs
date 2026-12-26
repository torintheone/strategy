using Godot;

namespace Politeconomy.Game.UI;

/// <summary>Карточка справа под показателями: заголовок, крестик и содержимое. Высота — по содержимому.</summary>
public partial class SideCard : CardPanel
{
    protected VBoxContainer Content = null!;
    protected Label Title = null!;

    public event Action? Closed;

    protected void InitSide(string title)
    {
        Hud.PlaceRight(this, fullHeight: false);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        InitCard(padH: 24, padV: 20);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 12);
        Body.AddChild(column);
        var header = new HBoxContainer();
        column.AddChild(header);
        Title = UiTheme.Text(title, 26, UiTheme.SerifBold);
        Title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        header.AddChild(Title);
        var close = new IconButton("close") { TooltipText = "Закрыть (Esc)" };
        close.Pressed += () => Closed?.Invoke();
        header.AddChild(close);
        Content = new VBoxContainer();
        Content.AddThemeConstantOverride("separation", 0);
        column.AddChild(Content);
    }

    protected static void Clear(Container box)
    {
        foreach (var child in box.GetChildren())
        {
            box.RemoveChild(child);
            child.QueueFree();
        }
    }
}

/// <summary>Маленькая кнопка со значком без подписи.</summary>
public partial class IconButton : Button
{
    readonly string _glyph;

    public IconButton(string glyph, float size = 36)
    {
        _glyph = glyph;
        CustomMinimumSize = new Vector2(size, size);
        FocusMode = FocusModeEnum.None;
        AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
        AddThemeStyleboxOverride("hover", UiTheme.Box(UiTheme.ButtonBg, null, 10, 0, 0));
        AddThemeStyleboxOverride("pressed", UiTheme.Box(UiTheme.ButtonHover, null, 10, 0, 0));
    }

    public override void _Draw() => Glyphs.Draw(this, _glyph, Size / 2, UiTheme.TextPrimary);
}
