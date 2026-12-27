using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.News;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Список новостей справа внизу: отовсюду, только свои («Дома») или только чужие («В мире»), свежие сверху; на вкладке
/// «Выпуски» — прошлые телевыпуски. Щелчок по новости показывает её страну на карте, по выпуску — открывает его.
/// Переключатель «Только важные» — прятать ли остальные новости (здесь и в сводке в углу); на вкладке «Выпуски» его
/// место занимает «Выпуск окном» — показывать телевыпуск окном (с паузой) или только строкой в ленте.
/// </summary>
public partial class NewsPanel : CardPanel
{
    /// <summary>Сколько новостей в списке: больше не прочитать, а строить список приходится на ходу.</summary>
    const int MaxRows = 80;

    GameData _data = null!;
    Dictionary<string, string> _names = null!;
    VBoxContainer _list = null!;
    ScrollContainer _scroll = null!;
    Label _count = null!;
    readonly Dictionary<string, Button> _filters = new();
    string _filter = "all";
    int _version = -1;
    string? _player;
    string? _shownFilter;

    /// <summary>Щелчок по новости: страна, о которой она.</summary>
    public event Action<string>? CountryChosen;
    /// <summary>Щелчок по выпуску на вкладке «Выпуски»: его номер.</summary>
    public event Action<int>? BroadcastChosen;
    /// <summary>Переключатель «Выпуск окном»: новое значение.</summary>
    public event Action<bool>? BroadcastWindowToggled;

    /// <summary>Переключатель «Только важные»: новое значение.</summary>
    public event Action<bool>? ImportantOnlyToggled;

    /// <summary>Открыть газету.</summary>
    public event Action? PaperRequested;

    Button _tv = null!;
    Button _paper = null!;
    CheckButton _window = null!;
    CheckButton _important = null!;
    IReadOnlyList<Politeconomy.Sim.News.Broadcast> _broadcasts = [];
    public event Action? Closed;

    public void Setup(GameData data)
    {
        _data = data;
        _names = data.Countries.Countries.ToDictionary(c => c.Id, c => c.Name, StringComparer.Ordinal);
        SetAnchorsPreset(LayoutPreset.BottomRight);
        GrowHorizontal = GrowDirection.Begin;
        (OffsetLeft, OffsetRight, OffsetTop, OffsetBottom) = (-Hud.Margin - 680, -Hud.Margin, -Hud.Bottom - 600, -Hud.Bottom);
        MouseFilter = MouseFilterEnum.Stop;
        InitCard(padH: 24, padV: 18);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        Body.AddChild(column);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 8);
        column.AddChild(header);
        header.AddChild(UiTheme.Text("Новости", 26, UiTheme.SerifBold));
        header.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _tv = new Button { Text = "Телевыпуск", FocusMode = FocusModeEnum.None, Visible = false, TooltipText = "Последний телевыпуск «Итоги месяца»" };
        _tv.Pressed += () =>
        {
            if (_broadcasts.Count > 0)
                BroadcastChosen?.Invoke(_broadcasts[^1].Id);
        };
        header.AddChild(_tv);
        _paper = new Button { Text = "Газета", FocusMode = FocusModeEnum.None, Visible = false, TooltipText = "Газета выходит 1-го числа (K)" };
        _paper.Pressed += () => PaperRequested?.Invoke();
        header.AddChild(_paper);
        var close = new IconButton("close") { TooltipText = "Закрыть (Esc)" };
        close.Pressed += () => Closed?.Invoke();
        header.AddChild(close);

        var filters = new HBoxContainer();
        filters.AddThemeConstantOverride("separation", 8);
        column.AddChild(filters);
        var group = new ButtonGroup();
        foreach (var (id, name, tip) in new[]
                 {
                     ("all", "Везде", "Новости вашей страны и мира вместе"), ("home", "Дома", "Новости вашей страны и то, что её касается"),
                     ("world", "В мире", "Важное в других странах и на мировых рынках"),
                     ("tv", "Выпуски", "Телевыпуски «Итоги месяца» — 1-го числа"),
                 })
        {
            var button = new Button { Text = name, ToggleMode = true, ButtonGroup = group, FocusMode = FocusModeEnum.None, TooltipText = tip, ButtonPressed = id == _filter };
            button.Pressed += () =>
            {
                _filter = id;
                Rebuild();
            };
            filters.AddChild(button);
            _filters[id] = button;
        }
        _count = UiTheme.Text("", 13, null, UiTheme.TextMuted);
        _count.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _count.HorizontalAlignment = HorizontalAlignment.Right;
        filters.AddChild(_count);
        _window = new CheckButton
        {
            Text = "Выпуск окном", FocusMode = FocusModeEnum.None,
            TooltipText = "Телевыпуск выходит 1-го числа. Включено — он открывается окном и игра встаёт на паузу; " +
                          "выключено — о выпуске сообщает строка в ленте (с озвучкой ведущий читает его на фоне), а посмотреть его можно щелчком или на вкладке «Выпуски».",
        };
        _window.AddThemeFontSizeOverride("font_size", 13);
        _window.Toggled += on => BroadcastWindowToggled?.Invoke(on);
        filters.AddChild(_window);
        _important = new CheckButton
        {
            Text = "Только важные", FocusMode = FocusModeEnum.None, ButtonPressed = true,
            TooltipText = "Включено — здесь и в сводке в углу экрана только важные новости: выборы, войны, кризисы, катастрофы. " +
                          "Выключено — все новости.",
        };
        _important.AddThemeFontSizeOverride("font_size", 13);
        _important.Toggled += on =>
        {
            Rebuild();
            ImportantOnlyToggled?.Invoke(on);
        };
        filters.AddChild(_important);
        column.AddChild(new HSeparator());

        _scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        column.AddChild(_scroll);
        _list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 2);
        _scroll.AddChild(_list);
    }

    IReadOnlyList<NewsItem> _items = [];

    /// <summary>Выбрать, что показывать: all, home или world.</summary>
    public void SetFilter(string filter)
    {
        _filter = filter;
        foreach (var (id, button) in _filters)
            button.SetPressedNoSignal(id == filter);
        Rebuild();
    }

    /// <summary>Кнопка «Газета»: видна, когда номер уже вышел; свежий непрочитанный — выделена.</summary>
    public void SetPaper(bool any, bool unread)
    {
        _paper.Visible = any;
        _paper.Text = unread ? "Свежая газета" : "Газета";
        _paper.AddThemeColorOverride("font_color", unread ? UiTheme.AccentStrong : UiTheme.TextPrimary);
    }

    /// <summary>Поставить переключатель «Выпуск окном», не вызывая событие.</summary>
    public void SetBroadcastWindow(bool on) => _window.SetPressedNoSignal(on);

    /// <summary>Поставить переключатель «Только важные», не вызывая событие.</summary>
    public void SetImportantOnly(bool on) => _important.SetPressedNoSignal(on);

    /// <summary>Переключатель «Только важные», как если бы его нажал игрок.</summary>
    public bool ImportantOnly { get => _important.ButtonPressed; set => _important.ButtonPressed = value; }

    /// <summary>Сколько новостей сейчас в списке.</summary>
    public int Rows { get; private set; }

    public void Refresh(NewsSnapshot news, string? player)
    {
        if (news.Version == _version && player == _player && _shownFilter == _filter)
            return;
        _version = news.Version;
        _player = player;
        _items = news.Items;
        _broadcasts = news.Broadcasts?.Where(b => b.Country == player).ToList() ?? [];
        _tv.Visible = _broadcasts.Count > 0;
        Rebuild();
    }

    void Rebuild()
    {
        _shownFilter = _filter;
        _window.Visible = _filter == "tv";
        _important.Visible = _filter != "tv";
        foreach (var child in _list.GetChildren())
        {
            _list.RemoveChild(child);
            child.QueueFree();
        }
        if (_filter == "tv")
        {
            for (var i = _broadcasts.Count - 1; i >= 0; i--)
                _list.AddChild(BroadcastRow(_broadcasts[i]));
            _count.Text = _broadcasts.Count == 0 ? "" : Fmt.Plural(_broadcasts.Count, "выпуск", "выпуска", "выпусков");
            if (_broadcasts.Count == 0)
            {
                var none = UiTheme.Text(_player == null
                    ? "Телевыпуск выходит для вашей страны — сначала выберите её."
                    : "Выпусков пока не было. «Итоги месяца» выходят 1-го числа.", 14, null, UiTheme.TextMuted);
                none.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                _list.AddChild(none);
            }
            return;
        }
        var shown = 0;
        var total = 0;
        var hidden = 0;
        for (var i = _items.Count - 1; i >= 0; i--)
        {
            var item = _items[i];
            if ((_filter == "home" && !item.Home) || (_filter == "world" && item.Home))
                continue;
            if (_important.ButtonPressed && !NewsModel.Important(_data.NewsBalance, item))
            {
                hidden++;
                continue;
            }
            total++;
            if (shown >= MaxRows)
                continue;
            _list.AddChild(Row(item));
            shown++;
        }
        Rows = shown;
        _count.Text = hidden > 0 ? $"{total} из {total + hidden}" : total == 0 ? "" : shown < total ? $"последние {shown} из {total}" : Fmt.Plural(total, "новость", "новости", "новостей");
        if (total == 0)
        {
            var empty = UiTheme.Text(_filter == "home" && _player == null
                ? "Вы ещё не выбрали страну: домашних новостей нет."
                : hidden > 0
                ? "Важных новостей пока нет. Чтобы увидеть остальные, выключите «Только важные»."
                : "Новостей пока нет. Запустите время — они появятся здесь.", 14, null, UiTheme.TextMuted);
            empty.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _list.AddChild(empty);
        }
    }

    /// <summary>Строка выпуска: дата, ведущий и заголовки сюжетов; щелчок открывает выпуск.</summary>
    Control BroadcastRow(Politeconomy.Sim.News.Broadcast b)
    {
        var normal = UiTheme.Box(Colors.Transparent, null, 8, 10, 6);
        var hover = UiTheme.Box(UiTheme.Tint(0.07f), null, 8, 10, 6);
        var row = new PanelContainer { MouseFilter = MouseFilterEnum.Pass, MouseDefaultCursorShape = CursorShape.PointingHand, TooltipText = "Щелчок — открыть выпуск" };
        row.AddThemeStyleboxOverride("panel", normal);
        var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        line.AddThemeConstantOverride("separation", 10);
        row.AddChild(line);
        var date = UiTheme.Text(Fmt.Date(b.Date), 13, UiTheme.Numbers, UiTheme.TextMuted);
        date.CustomMinimumSize = new Vector2(132, 0);
        date.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        date.MouseFilter = MouseFilterEnum.Ignore;
        line.AddChild(date);
        var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 2);
        line.AddChild(column);
        var title = UiTheme.Text($"{Fmt.Quote(b.Show)} · ведёт {b.Anchor.Name}", 13, UiTheme.SemiBold, UiTheme.Accent);
        title.MouseFilter = MouseFilterEnum.Ignore;
        column.AddChild(title);
        var text = UiTheme.Text(string.Join(" · ", b.Stories.Select(s => s.Headline)), 14, null, UiTheme.TextSecondary);
        text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        text.MouseFilter = MouseFilterEnum.Ignore;
        column.AddChild(text);
        row.MouseEntered += () => row.AddThemeStyleboxOverride("panel", hover);
        row.MouseExited += () => row.AddThemeStyleboxOverride("panel", normal);
        var id = b.Id;
        row.GuiInput += e =>
        {
            if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
            {
                BroadcastChosen?.Invoke(id);
                row.AcceptEvent();
            }
        };
        return row;
    }

    Control Row(NewsItem item)
    {
        var (tag, color, tone) = NewsTicker.Describe(_data, _names, item, _player);
        var normal = UiTheme.Box(Colors.Transparent, null, 8, 10, 6);
        var hover = UiTheme.Box(UiTheme.Tint(0.07f), null, 8, 10, 6);
        var row = new PanelContainer { MouseFilter = MouseFilterEnum.Pass };
        row.AddThemeStyleboxOverride("panel", normal);
        var topic = _data.News.Topic(item.Topic)?.Name ?? "";
        row.TooltipText = item.Country == null ? topic : $"{topic}. Щелчок — показать страну на карте, правая кнопка — меню страны.";
        var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        line.AddThemeConstantOverride("separation", 10);
        row.AddChild(line);

        var date = UiTheme.Text(Fmt.Date(item.Date), 13, UiTheme.Numbers, UiTheme.TextMuted);
        date.CustomMinimumSize = new Vector2(132, 0);
        date.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        date.MouseFilter = MouseFilterEnum.Ignore;
        line.AddChild(date);
        var dot = new Panel { CustomMinimumSize = new Vector2(8, 8), SizeFlagsVertical = SizeFlags.ShrinkBegin, MouseFilter = MouseFilterEnum.Ignore };
        dot.AddThemeStyleboxOverride("panel", UiTheme.Box(tone, null, 4, 0, 0));
        var dotBox = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        dotBox.AddThemeConstantOverride("margin_top", 6);
        dotBox.AddChild(dot);
        line.AddChild(dotBox);
        var label = UiTheme.Text(tag, 13, UiTheme.SemiBold, color);
        label.CustomMinimumSize = new Vector2(150, 0);
        label.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        label.ClipText = true;
        label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        label.MouseFilter = MouseFilterEnum.Ignore;
        line.AddChild(label);
        var text = UiTheme.Text(item.Text, 14, null, item.Home ? UiTheme.TextPrimary : UiTheme.TextSecondary);
        text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        text.MouseFilter = MouseFilterEnum.Ignore;
        line.AddChild(text);

        if (item.Country is { } country)
        {
            row.MouseDefaultCursorShape = CursorShape.PointingHand;
            CountryLink.Attach(row, country);
            row.MouseEntered += () => row.AddThemeStyleboxOverride("panel", hover);
            row.MouseExited += () => row.AddThemeStyleboxOverride("panel", normal);
            row.GuiInput += e =>
            {
                if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
                {
                    CountryChosen?.Invoke(country);
                    row.AcceptEvent();
                }
            };
        }
        return row;
    }
}
