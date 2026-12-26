using Godot;
using Politeconomy.Sim.Data;

namespace Politeconomy.Game.UI;

/// <summary>
/// Экран — широкая панель снизу, над нижней панелью: сверху вкладки, строка о главном и крестик, ниже — содержимое
/// (<see cref="Page"/>). Карта над панелью остаётся видна: щелчок по стране закрывает экран и открывает её карточку.
/// </summary>
public abstract partial class SheetScreen : CardPanel
{
    const float SheetHeight = 720;

    Label _info = null!;

    public event Action? Closed;
    /// <summary>Нажата вкладка соседнего экрана раздела: его id из interface.json.</summary>
    public event Action<string>? ScreenRequested;

    protected TabRow Tabs { get; private set; } = null!;
    protected VBoxContainer Page { get; private set; } = null!;

    /// <summary>Вкладки — экраны раздела: «Правительство», «Ведомства»…</summary>
    protected void InitSheet(GameData data, string screen)
    {
        InitSheet(TabRow.Section(data, screen));
        Tabs.Chosen += id => ScreenRequested?.Invoke(id);
    }

    protected void InitSheet(TabRow tabs)
    {
        Hud.PlaceSheet(this, SheetHeight);
        MouseFilter = MouseFilterEnum.Stop;
        InitCard(padH: 32, padV: 22);
        Page = Kit.Column(18);
        Body.AddChild(Page);
        var header = Kit.Row(28);
        Page.AddChild(header);
        Tabs = tabs;
        header.AddChild(tabs);
        _info = Kit.Line("", 17, UiTheme.TextSecondary);
        header.AddChild(_info);
        var close = new IconButton("close") { TooltipText = "Закрыть (Esc)" };
        close.Pressed += () => Closed?.Invoke();
        header.AddChild(close);
    }

    /// <summary>Строка о главном справа от вкладок.</summary>
    protected string Info { set => Kit.SetLine(_info, value); }

    /// <summary>Столбцы экрана: список слева, выбранное справа.</summary>
    protected HBoxContainer Split()
    {
        var split = Kit.Row(14);
        split.SizeFlagsVertical = SizeFlags.ExpandFill;
        Page.AddChild(split);
        return split;
    }

    /// <summary>Показать экран; <paramref name="refresh"/> заполняет его до первого кадра.</summary>
    protected void Appear(Action refresh)
    {
        var appearing = !Visible;
        Visible = true;
        refresh();
        if (appearing)
            AnimateIn(new Vector2(0.5f, 1), 0.2f, 0.985f);
    }
}
