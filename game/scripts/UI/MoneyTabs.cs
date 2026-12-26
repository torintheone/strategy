using Godot;

namespace Politeconomy.Game.UI;

/// <summary>Вкладки раздела «Деньги, законы» в заголовке экрана: «Бюджет» и «Законы».</summary>
public partial class MoneyTabs : HBoxContainer
{
    /// <summary>Нажата другая вкладка: «budget» или «laws».</summary>
    public event Action<string>? Chosen;

    public MoneyTabs(string active)
    {
        AddThemeConstantOverride("separation", 8);
        foreach (var (id, text) in new[] { ("budget", "Бюджет"), ("laws", "Законы") })
        {
            var tab = new Button
            {
                Text = text, ToggleMode = true, ButtonPressed = id == active, FocusMode = FocusModeEnum.None,
                CustomMinimumSize = new Vector2(0, 44),
            };
            tab.AddThemeFontSizeOverride("font_size", 18);
            tab.AddThemeFontOverride("font", UiTheme.SemiBold);
            if (id == active)
            {
                var selected = UiTheme.Box(UiTheme.Selected, null, 12, 22, 6);
                foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
                    tab.AddThemeStyleboxOverride(state, selected);
            }
            else
                UiTheme.Row(tab, 12, 22, 6);
            tab.Pressed += () =>
            {
                tab.SetPressedNoSignal(id == active);
                if (id != active)
                    Chosen?.Invoke(id);
            };
            AddChild(tab);
        }
    }
}
