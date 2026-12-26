using Godot;
using Politeconomy.Sim.Data;

namespace Politeconomy.Game.UI;

/// <summary>Меню раздела над нижней панелью: экраны раздела с пояснением в одну строку и клавишей.</summary>
public partial class SectionMenu : CardPanel
{
    const float Width = 370;
    VBoxContainer _rows = null!;

    public event Action<string>? ScreenChosen;

    /// <summary>Раздел, меню которого открыто.</summary>
    public string? Section { get; private set; }

    public void Setup()
    {
        SetAnchorsPreset(LayoutPreset.BottomLeft);
        GrowVertical = GrowDirection.Begin;
        CustomMinimumSize = new Vector2(Width, 0);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        InitCard(padH: 10, padV: 10);
        _rows = new VBoxContainer();
        _rows.AddThemeConstantOverride("separation", 2);
        Body.AddChild(_rows);
    }

    public void Open(SectionRecord section, Control above)
    {
        foreach (var child in _rows.GetChildren())
        {
            _rows.RemoveChild(child);
            child.QueueFree();
        }
        foreach (var screen in section.Screens)
        {
            var id = screen.Id;
            var row = new CardButton();
            row.Setup(padH: 16, padV: 9, radius: 12, flat: true);
            var line = new HBoxContainer();
            row.Body.AddChild(line);
            var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            text.AddThemeConstantOverride("separation", 0);
            line.AddChild(text);
            text.AddChild(UiTheme.Text(screen.Name, 17, UiTheme.SemiBold));
            text.AddChild(UiTheme.Text(screen.Hint, 15, null, UiTheme.TextMuted));
            line.AddChild(UiTheme.Text(screen.Key, 14, null, UiTheme.TextMuted));
            row.PassMouse();
            row.Pressed += () => ScreenChosen?.Invoke(id);
            _rows.AddChild(row);
        }
        Section = section.Id;
        var screenWidth = GetViewportRect().Size.X;
        var left = Mathf.Clamp(above.GetGlobalRect().Position.X, Hud.Margin, screenWidth - Hud.Margin - Width);
        (OffsetLeft, OffsetRight, OffsetBottom, OffsetTop) = (left, left + Width, -Hud.Bottom, -Hud.Bottom);
        Visible = true;
        AnimateIn(new Vector2(0.3f, 1), 0.16f);
    }

    public void Close()
    {
        Visible = false;
        Section = null;
    }
}
