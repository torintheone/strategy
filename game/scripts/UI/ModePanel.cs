using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Views;

namespace Politeconomy.Game.UI;

/// <summary>
/// «Карта показывает» — левый нижний угол: кнопка с названием режима карты, над ней — что значат цвета. Кнопка открывает
/// меню: слева разделы (Страны, Экономика…), справа режимы выбранного раздела.
/// </summary>
public partial class ModePanel : VBoxContainer
{
    GameData _data = null!;
    CardButton _button = null!;
    Label _name = null!;
    Holder _legend = null!;
    Holder _menu = null!;
    Control _lift = null!;
    VBoxContainer _groups = null!;
    VBoxContainer _modes = null!;
    string _group = "";
    string _mode = "";
    bool _hasLegend;

    public event Action<MapModeDef>? ModeChosen;
    /// <summary>Меню открылось — остальные меню пора закрыть.</summary>
    public event Action? MenuOpened;

    /// <summary>Открыто ли меню режимов.</summary>
    public bool MenuOpen => _menu.Visible;

    public void Setup(GameData data)
    {
        _data = data;
        SetAnchorsPreset(LayoutPreset.BottomLeft);
        GrowVertical = GrowDirection.Begin;
        (OffsetLeft, OffsetBottom, OffsetTop) = (Hud.Margin, -Hud.Margin, -Hud.Margin);
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", (int)Hud.Gap);

        _menu = new Holder(padH: 16, padV: 16) { Visible = false, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        AddChild(_menu);
        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", 12);
        _menu.Body.AddChild(columns);
        _groups = new VBoxContainer { CustomMinimumSize = new Vector2(190, 0) };
        _modes = new VBoxContainer { CustomMinimumSize = new Vector2(284, 0) };
        foreach (var column in new[] { _groups, _modes })
        {
            column.AddThemeConstantOverride("separation", 2);
            columns.AddChild(column);
        }

        // Меню шире кнопки и заходит под нижнюю панель, поэтому поднимается до её верхнего края.
        _lift = new Control { CustomMinimumSize = new Vector2(0, Hud.Bottom - Hud.Margin - Hud.CardHeight - 2 * Hud.Gap), Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_lift);

        _legend = new Holder(padH: 20, padV: 14);
        AddChild(_legend);

        _button = new CardButton { Floor = new Vector2(Hud.SideWidth, Hud.CardHeight), SizeFlagsHorizontal = SizeFlags.ShrinkBegin, TooltipText = "Выбрать, что показать на карте (клавиши F1–F12)" };
        _button.Setup(padH: 22, padV: 8);
        AddChild(_button);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        _button.Body.AddChild(row);
        row.AddChild(new GlyphIcon("layers", UiTheme.TextPrimary));
        var text = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        text.AddThemeConstantOverride("separation", 0);
        row.AddChild(text);
        text.AddChild(UiTheme.Text("Карта показывает", 15, null, UiTheme.TextMuted));
        _name = UiTheme.Text("", 17, UiTheme.SemiBold);
        _name.ClipText = true;
        _name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        text.AddChild(_name);
        _button.PassMouse();
        _button.Pressed += () =>
        {
            if (MenuOpen)
                CloseMenu();
            else
                OpenMenu();
        };
    }

    /// <summary>Ширина кнопки: на узком окне она сжимается, чтобы не упереться в нижнюю панель.</summary>
    public void SetWidth(float width) => _button.Floor = new Vector2(width, Hud.CardHeight);

    public void OpenMenu()
    {
        _group = _data.MapModes.Modes.First(m => m.Id == _mode).Group;
        BuildMenu();
        _menu.Visible = _lift.Visible = true;
        _legend.Visible = false;
        _menu.Appear();
        MenuOpened?.Invoke();
    }

    public void CloseMenu()
    {
        _menu.Visible = _lift.Visible = false;
        _legend.Visible = _hasLegend;
    }

    void BuildMenu()
    {
        Clear(_groups);
        Clear(_modes);
        foreach (var group in _data.MapModes.Groups)
        {
            var button = Item(group.Name, group.Id == _group ? UiTheme.ButtonBg : Colors.Transparent, UiTheme.TextPrimary, UiTheme.SemiBold);
            button.Pressed += () =>
            {
                _group = group.Id;
                BuildMenu();
            };
            _groups.AddChild(button);
        }
        foreach (var mode in _data.MapModes.Modes.Where(m => m.Group == _group))
        {
            var chosen = mode.Id == _mode;
            var button = Item(mode.Name, chosen ? UiTheme.Selected : Colors.Transparent, chosen ? UiTheme.OnSelected : UiTheme.TextPrimary, UiTheme.Regular);
            if (mode.Hotkey != null)
                button.TooltipText = $"Клавиша {mode.Hotkey}";
            button.Pressed += () =>
            {
                CloseMenu();
                ModeChosen?.Invoke(mode);
            };
            _modes.AddChild(button);
        }
    }

    static Button Item(string text, Color background, Color ink, Font font)
    {
        var button = new Button { Text = text, FocusMode = FocusModeEnum.None, Alignment = HorizontalAlignment.Left, CustomMinimumSize = new Vector2(0, 42) };
        button.AddThemeFontSizeOverride("font_size", 16);
        button.AddThemeFontOverride("font", font);
        foreach (var state in new[] { "font_color", "font_hover_color", "font_pressed_color" })
            button.AddThemeColorOverride(state, ink);
        button.AddThemeStyleboxOverride("normal", UiTheme.Box(background, null, 10, 14, 6));
        button.AddThemeStyleboxOverride("hover", UiTheme.Box(background.A > 0 ? background : UiTheme.ButtonBg, null, 10, 14, 6));
        button.AddThemeStyleboxOverride("pressed", UiTheme.Box(background.A > 0 ? background : UiTheme.ButtonBg, null, 10, 14, 6));
        return button;
    }

    /// <summary>Показать режим: его название на кнопке и расшифровка цветов над ней.</summary>
    public void Show(MapModeView view)
    {
        _mode = view.Mode.Id;
        _name.Text = view.Mode.Name;
        Clear(_legend.Body);
        var entries = view.Legend();
        _hasLegend = entries.Count > 0;
        if (_hasLegend)
        {
            var list = new VBoxContainer();
            list.AddThemeConstantOverride("separation", 4);
            _legend.Body.AddChild(list);
            foreach (var e in entries)
            {
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 10);
                var swatch = new Panel { CustomMinimumSize = new Vector2(26, 14), SizeFlagsVertical = SizeFlags.ShrinkCenter };
                swatch.AddThemeStyleboxOverride("panel", UiTheme.Box(UiTheme.Hex(e.Color), UiTheme.Tint(0.18f), 4, 0, 0));
                row.AddChild(swatch);
                row.AddChild(UiTheme.Text(e.Text, 15, null, UiTheme.TextSecondary));
                list.AddChild(row);
            }
        }
        if (MenuOpen)
            BuildMenu();
        else
            _legend.Visible = _hasLegend;
    }

    static void Clear(Container box)
    {
        foreach (var child in box.GetChildren())
        {
            box.RemoveChild(child);
            child.QueueFree();
        }
    }

    /// <summary>Карточка без своей логики: меню или расшифровка цветов.</summary>
    partial class Holder : CardPanel
    {
        public Holder(int padH, int padV)
        {
            MouseFilter = MouseFilterEnum.Stop;
            InitCard(padH: padH, padV: padV);
        }

        public void Appear() => AnimateIn(new Vector2(0, 1), 0.16f);
    }
}
