using Godot;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Меню у курсора по правой кнопке: заголовок, строки со значками и пояснениями. Строка с «›» открывает следующую страницу здесь же,
/// верхняя строка возвращает назад. Щелчок мимо закрывает меню. Что в меню — решает <see cref="MapMenu"/>.
/// </summary>
public partial class MapMenuCard : CardPanel
{
    const float Width = 380;
    const float Edge = 12;

    readonly Stack<(string Title, IReadOnlyList<MenuItem> Items)> _pages = new();
    Label _title = null!;
    Label _line = null!;
    VBoxContainer _rows = null!;
    ScrollContainer _scroll = null!;
    Vector2 _at;

    /// <summary>Страна, о которой меню (null — просто карта), и команда выбранной строки.</summary>
    public event Action<string?, string>? Chosen;

    public string? Country { get; private set; }

    /// <summary>Строки открытой страницы (для дымового теста).</summary>
    public IReadOnlyList<MenuItem> Items => _pages.Count > 0 ? _pages.Peek().Items : [];

    public void Setup()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        CustomMinimumSize = new Vector2(Width, 0);
        InitCard(radius: 14, padH: 8, padV: 10);
        var column = Kit.Column(4);
        Body.AddChild(column);
        var head = new MarginContainer();
        head.AddThemeConstantOverride("margin_left", 12);
        head.AddThemeConstantOverride("margin_right", 12);
        column.AddChild(head);
        var titles = Kit.Column(0);
        head.AddChild(titles);
        _title = Kit.Line("", 20, null, UiTheme.SerifBold);
        titles.AddChild(_title);
        _line = Kit.Wrapped("", Kit.Note);
        titles.AddChild(_line);
        column.AddChild(new HSeparator());
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        column.AddChild(_scroll);
        _rows = Kit.Column(0);
        _scroll.AddChild(_rows);
    }

    public void Open(MenuView view, string? country, Vector2 at)
    {
        (Country, _at) = (country, at);
        Kit.SetLine(_title, view.Title);
        _line.Text = view.Line;
        _line.Visible = view.Line.Length > 0;
        _line.AddThemeColorOverride("font_color", ToneColor(view.Tone, UiTheme.TextMuted));
        _pages.Clear();
        _pages.Push(("", view.Items));
        Visible = true;
        Render();
        AnimateIn(Vector2.Zero, 0.12f, 0.97f);
    }

    public void Close()
    {
        Visible = false;
        _pages.Clear();
    }

    /// <summary>На страницу назад; false — это была первая.</summary>
    public bool Back()
    {
        if (_pages.Count < 2)
            return false;
        _pages.Pop();
        Render();
        return true;
    }

    /// <summary>Выбрать строку: открыть её страницу или выполнить команду.</summary>
    public void Choose(MenuItem item)
    {
        if (!item.Enabled)
            return;
        if (item.Items is { } items)
        {
            _pages.Push((item.Text, items));
            Render();
            return;
        }
        var country = Country;
        Close();
        Chosen?.Invoke(country, item.Command);
    }

    static Color ToneColor(string tone, Color normal) => tone switch { "bad" => UiTheme.Critical, "good" => UiTheme.Good, _ => normal };

    void Render()
    {
        Kit.Clear(_rows);
        _scroll.ScrollVertical = 0;
        var (title, items) = _pages.Peek();
        if (_pages.Count > 1)
            _rows.AddChild(Row("left", title, "", UiTheme.TextMuted, true, false, () => Back()));
        foreach (var item in items)
            _rows.AddChild(Row(item.Icon, item.Text, item.Note, ToneColor(item.Tone, UiTheme.TextPrimary), item.Enabled, item.Items != null, () => Choose(item)));
        Place();
    }

    static Control Row(string icon, string text, string note, Color color, bool enabled, bool more, Action pressed)
    {
        var row = new CardButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, Disabled = !enabled };
        row.Setup(padH: 12, padV: 6, radius: 10, flat: true);
        if (!enabled)
            row.MouseDefaultCursorShape = CursorShape.Arrow;
        var line = Kit.Row(12);
        row.Body.AddChild(line);
        if (icon.Length > 0)
            line.AddChild(new GlyphIcon(icon, enabled ? UiTheme.TextSecondary : UiTheme.TextMuted, 24));
        var column = Kit.Column(0);
        column.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        line.AddChild(column);
        column.AddChild(Kit.Line(text, 17, enabled ? color : UiTheme.TextMuted, UiTheme.Medium));
        if (note.Length > 0)
            column.AddChild(Kit.Wrapped(note, 14, UiTheme.TextMuted));
        if (more)
            line.AddChild(new GlyphIcon("right", UiTheme.TextMuted, 18));
        row.PassMouse();
        row.Pressed += () => Kit.Later(pressed);
        return row;
    }

    /// <summary>Подписи с переносом узнают высоту только после раскладки, поэтому место у курсора подгоняем каждый кадр.</summary>
    public override void _Process(double delta)
    {
        if (Visible)
            Place();
    }

    void Place()
    {
        var view = GetParentControl().Size;
        var around = GetCombinedMinimumSize().Y - _scroll.GetCombinedMinimumSize().Y;
        var height = Mathf.Min(_rows.GetCombinedMinimumSize().Y, view.Y - 2 * Edge - around);
        if (!Mathf.IsEqualApprox(height, _scroll.CustomMinimumSize.Y))
            _scroll.CustomMinimumSize = new Vector2(0, height);
        Size = new Vector2(Width, 0);
        var left = _at.X + Size.X > view.X - Edge ? _at.X - Size.X : _at.X;
        Position = new Vector2(Mathf.Max(Edge, left), Mathf.Clamp(_at.Y, Edge, Mathf.Max(Edge, view.Y - Edge - Size.Y)));
    }

    /// <summary>Щелчок мимо меню закрывает его; сам щелчок идёт дальше — туда, куда нажали.</summary>
    public override void _Input(InputEvent e)
    {
        if (Visible && e is InputEventMouseButton { Pressed: true } press && !GetGlobalRect().HasPoint(press.Position))
            Close();
    }
}

/// <summary>Страна в списке или в тексте любого экрана: правая кнопка открывает о ней то же меню, что на карте.</summary>
public static class CountryLink
{
    /// <summary>Открыть меню страны у курсора; назначает главный экран.</summary>
    public static Action<string>? Requested { get; set; }

    /// <summary>Правая кнопка по этому элементу открывает меню страны.</summary>
    public static T Attach<T>(T control, string country) where T : Control
    {
        if (control.MouseFilter == Control.MouseFilterEnum.Ignore)
            control.MouseFilter = Control.MouseFilterEnum.Pass;
        control.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
                return;
            control.AcceptEvent();
            Kit.Later(() => Requested?.Invoke(country));
        };
        return control;
    }

    /// <summary>Названия стран в ряд с переносом: щелчок любой кнопкой открывает меню страны.</summary>
    public static Control Row(IEnumerable<(string Id, string Name)> countries)
    {
        var flow = new HFlowContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        flow.AddThemeConstantOverride("h_separation", 6);
        flow.AddThemeConstantOverride("v_separation", 6);
        foreach (var (id, name) in countries)
        {
            var chip = Kit.Push(name, () => Requested?.Invoke(id));
            chip.CustomMinimumSize = new Vector2(0, 32);
            chip.AddThemeFontSizeOverride("font_size", Kit.Note);
            chip.TooltipText = "Что можно сделать с этой страной";
            flow.AddChild(Attach(chip, id));
        }
        return flow;
    }
}
