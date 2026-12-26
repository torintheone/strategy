using Godot;

namespace Politeconomy.Game.UI;

/// <summary>
/// Панель справа поверх карты: заголовок, строка о главном, вкладки и столбец с прокруткой. Для экранов, которым нужна
/// карта рядом: «Война», «Разведка».
/// </summary>
public abstract partial class SidePanel : CardPanel
{
    Label _title = null!;
    Label _info = null!;
    ScrollContainer _scroll = null!;

    public event Action? Closed;

    protected TabRow Tabs { get; private set; } = null!;
    protected VBoxContainer Content { get; private set; } = null!;

    protected void InitPanel(IEnumerable<(string Id, string Name)> tabs, string active)
    {
        Hud.PlaceRight(this, 560);
        MouseFilter = MouseFilterEnum.Stop;
        InitCard(padH: 24, padV: 20);
        var column = Kit.Column(12);
        Body.AddChild(column);
        var header = Kit.Row(8);
        column.AddChild(header);
        var titles = Kit.Column(2);
        header.AddChild(titles);
        _title = Kit.Title("");
        titles.AddChild(_title);
        _info = Kit.Muted("");
        titles.AddChild(_info);
        var close = new IconButton("close") { TooltipText = "Закрыть (Esc)", SizeFlagsVertical = SizeFlags.ShrinkBegin };
        close.Pressed += () => Closed?.Invoke();
        header.AddChild(close);
        Tabs = new TabRow(tabs, active, small: true);
        Tabs.Chosen += ShowTab;
        column.AddChild(Tabs);
        _scroll = Kit.Scroll(0, 12, out var content);
        Content = content;
        column.AddChild(_scroll);
    }

    protected void SetHeader(string title, string info)
    {
        Kit.SetLine(_title, title);
        _info.Text = info;
    }

    /// <summary>Открыть вкладку по id.</summary>
    public void ShowTab(string id)
    {
        Tabs.Active = id;
        _scroll.ScrollVertical = 0;
        Redraw();
    }

    protected void ScrollToTop() => _scroll.ScrollVertical = 0;

    /// <summary>Заполнить открытую вкладку заново по последним данным.</summary>
    protected abstract void Redraw();

    /// <summary>Заголовок раздела с воздухом над ним.</summary>
    protected void Section(string text)
    {
        if (Content.GetChildCount() > 0)
            Content.AddChild(new HSeparator());
        Content.AddChild(Kit.Heading(text));
    }

    /// <summary>Открыть вкладку, где есть раздел с заголовком section, и прокрутить к нему. Возвращает false, если такого раздела нет.</summary>
    public bool ScrollTo(string section)
    {
        foreach (var id in Tabs.Ids.Where(Tabs.Has))
        {
            Tabs.Active = id;
            Redraw();
            if (Content.GetChildren().OfType<Label>().FirstOrDefault(l => l.Text == section) is not { } label)
                continue;
            Kit.Later(() =>
            {
                if (IsInstanceValid(label) && label.IsInsideTree())
                    _scroll.ScrollVertical = (int)label.Position.Y;
            });
            return true;
        }
        return false;
    }
}
