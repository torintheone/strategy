using Godot;

namespace Politeconomy.Game.UI;

/// <summary>Вариант решения в окне: заголовок и пояснение, нажимается вся карточка. Не кнопка: её высота следует за текстом. Недоступный вариант бледный и не нажимается.</summary>
public partial class ChoiceCard : PanelContainer
{
    public ChoiceCard(string title, string text, Action? chosen, Color? color = null)
    {
        var normal = UiTheme.Box(UiTheme.Tint(0.04f), UiTheme.Hairline, 10, 14, 8);
        var hover = UiTheme.Box(new Color(UiTheme.Accent, 0.12f), UiTheme.Accent, 10, 14, 8);
        MouseFilter = MouseFilterEnum.Stop;
        AddThemeStyleboxOverride("panel", normal);
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 1);
        AddChild(column);
        var name = UiTheme.Text(title, 15, UiTheme.SemiBold, chosen == null ? UiTheme.TextMuted : color ?? UiTheme.TextPrimary);
        name.MouseFilter = MouseFilterEnum.Ignore;
        column.AddChild(name);
        var label = UiTheme.Text(text, 12, null, chosen == null ? UiTheme.TextMuted : UiTheme.TextSecondary);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.MouseFilter = MouseFilterEnum.Ignore;
        column.AddChild(label);
        if (chosen == null)
            return;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        MouseEntered += () => AddThemeStyleboxOverride("panel", hover);
        MouseExited += () => AddThemeStyleboxOverride("panel", normal);
        GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                chosen();
        };
    }
}
