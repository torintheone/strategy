using Godot;
using Politeconomy.Sim.Data;

namespace Politeconomy.Game.UI;

/// <summary>
/// Вкладки в ряд. Нажатие только сообщает о выборе; какая вкладка горит, решает экран через <see cref="Active"/>.
/// Крупные — в заголовке экрана, мелкие — внутри него.
/// </summary>
public partial class TabRow : HBoxContainer
{
    readonly Dictionary<string, Button> _tabs = new(StringComparer.Ordinal);
    readonly bool _small;
    string _active = "";

    public event Action<string>? Chosen;

    public TabRow(IEnumerable<(string Id, string Name)> tabs, string active, bool small = false)
    {
        _small = small;
        AddThemeConstantOverride("separation", small ? 4 : 8);
        foreach (var (id, name) in tabs)
        {
            var tab = new Button { Text = name, ToggleMode = true, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, small ? 38 : 44) };
            tab.AddThemeFontSizeOverride("font_size", small ? 16 : 18);
            tab.AddThemeFontOverride("font", UiTheme.SemiBold);
            tab.Pressed += () =>
            {
                tab.SetPressedNoSignal(id == _active);
                if (id != _active)
                    Kit.Later(() => Chosen?.Invoke(id));
            };
            AddChild(tab);
            _tabs[id] = tab;
        }
        Active = active;
    }

    /// <summary>Экраны раздела нижней панели, к которому относится экран (interface.json).</summary>
    public static TabRow Section(GameData data, string screen) =>
        new(data.Interface.Sections.First(s => s.Screens.Any(x => x.Id == screen)).Screens.Select(s => (s.Id, s.Name)), screen);

    public string Active
    {
        get => _active;
        set
        {
            _active = value;
            foreach (var (id, tab) in _tabs)
            {
                var on = id == value;
                tab.SetPressedNoSignal(on);
                var (radius, padH) = _small ? (10, 14) : (12, 22);
                if (on)
                {
                    foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
                        tab.AddThemeStyleboxOverride(state, UiTheme.Box(UiTheme.Selected, null, radius, padH, 6));
                    foreach (var state in new[] { "font_pressed_color", "font_hover_pressed_color" })
                        tab.AddThemeColorOverride(state, UiTheme.OnSelected);
                }
                else
                    UiTheme.Row(tab, radius, padH, 6);
            }
        }
    }

    /// <summary>Спрятать вкладку, которой сейчас нечего показать.</summary>
    public void SetVisible(string id, bool visible) => _tabs[id].Visible = visible;

    public IEnumerable<string> Ids => _tabs.Keys;

    public bool Has(string id) => _tabs.TryGetValue(id, out var tab) && tab.Visible;
}
