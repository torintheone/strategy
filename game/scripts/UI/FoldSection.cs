using Godot;

namespace Politeconomy.Game.UI;

/// <summary>Раздел, который раскрывается щелчком по заголовку; содержимое — в <see cref="Content"/>.</summary>
public partial class FoldSection : VBoxContainer
{
    readonly CardButton _header = new();
    readonly Label _title;
    readonly GlyphIcon _down = new("down", UiTheme.TextMuted);
    readonly GlyphIcon _up = new("up", UiTheme.TextMuted);

    /// <summary>Раздел раскрыли или свернули щелчком.</summary>
    public event Action<bool>? Toggled;

    public VBoxContainer Content { get; } = new();

    public FoldSection(string title)
    {
        AddThemeConstantOverride("separation", 0);
        AddChild(new HSeparator());
        _header.Setup(padH: 0, padV: 5, radius: 8, flat: true);
        AddChild(_header);
        var line = new HBoxContainer();
        _header.Body.AddChild(line);
        _title = UiTheme.Text(title, 17, UiTheme.SemiBold);
        _title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        line.AddChild(_title);
        line.AddChild(_down);
        line.AddChild(_up);
        _header.PassMouse();
        _header.Pressed += () =>
        {
            Open = !Open;
            Toggled?.Invoke(Open);
        };
        Content.AddThemeConstantOverride("separation", 6);
        AddChild(Content);
        Open = false;
    }

    public string Title { set => _title.Text = value; }

    public bool Open
    {
        get => Content.Visible;
        set
        {
            Content.Visible = value;
            _down.Visible = !value;
            _up.Visible = value;
        }
    }
}
