using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Statistics;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Экран «Персонажи»: правительство страны, лидеры оппозиции и главы других стран. Слева — список, справа — досье
/// выбранного человека: должность и срок, партия, качества, черты и взгляды. Портретов пока нет — силуэты.
/// </summary>
public partial class CharactersScreen : GlassPanel
{
    static readonly string[] Tabs = ["government", "opposition", "world"];

    GameData _data = null!;
    Dictionary<string, CountryRecord> _countries = null!;
    Dictionary<string, TraitRecord> _traits = null!;
    Label _title = null!;
    Label _subtitle = null!;
    HBoxContainer _tabs = null!;
    LineEdit _search = null!;
    VBoxContainer _list = null!;
    ScrollContainer _listScroll = null!;
    VBoxContainer _detail = null!;
    WorldSnapshot? _snapshot;
    string? _countryId;
    string _tab = "government";
    int? _person;
    string? _shown;

    public event Action? Closed;
    /// <summary>Открыть правительство страны (щелчок «Правительство страны» в досье главы другой страны).</summary>
    public event Action<string>? GovernmentRequested;

    public string? CountryId => _countryId;
    public string Tab => _tab;

    public void Setup(GameData data)
    {
        _data = data;
        _countries = data.Countries.Countries.ToDictionary(c => c.Id, StringComparer.Ordinal);
        _traits = data.Government.Traits.ToDictionary(t => t.Id, StringComparer.Ordinal);
        SetAnchorsPreset(LayoutPreset.FullRect);
        OffsetLeft = 76;
        OffsetRight = -12;
        OffsetTop = 78;
        OffsetBottom = -12;
        MouseFilter = MouseFilterEnum.Stop;
        InitGlass(radius: 16, padH: 22, padV: 18, tint: 0.9f);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 12);
        Body.AddChild(column);
        var header = new HBoxContainer();
        column.AddChild(header);
        var titles = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        titles.AddThemeConstantOverride("separation", 0);
        header.AddChild(titles);
        _title = UiTheme.Text("", 26, UiTheme.SerifBold);
        titles.AddChild(_title);
        _subtitle = UiTheme.Text("", 13, null, UiTheme.TextMuted);
        titles.AddChild(_subtitle);
        var close = new Button { Text = "×", Flat = true, TooltipText = "Закрыть (Esc)", FocusMode = FocusModeEnum.None };
        close.AddThemeFontSizeOverride("font_size", 22);
        close.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        close.Pressed += () => Closed?.Invoke();
        header.AddChild(close);

        _tabs = new HBoxContainer();
        _tabs.AddThemeConstantOverride("separation", 6);
        column.AddChild(_tabs);
        foreach (var (id, text) in new[] { ("government", "Правительство"), ("opposition", "Оппозиция"), ("world", "Лидеры мира") })
        {
            var tab = new Button { Text = text, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 30) };
            tab.AddThemeFontSizeOverride("font_size", 14);
            tab.SetMeta("tab", id);
            tab.Pressed += () => ShowTab(id);
            _tabs.AddChild(tab);
        }

        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 20);
        column.AddChild(body);
        var left = new VBoxContainer { CustomMinimumSize = new Vector2(440, 0) };
        left.AddThemeConstantOverride("separation", 8);
        body.AddChild(left);
        _search = new LineEdit { PlaceholderText = "Найти страну или имя", ClearButtonEnabled = true, Visible = false };
        _search.AddThemeFontSizeOverride("font_size", 13);
        _search.TextChanged += _ =>
        {
            _shown = null;
            Render();
        };
        left.AddChild(_search);
        _listScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        left.AddChild(_listScroll);
        _list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 2);
        _listScroll.AddChild(_list);

        var detailScroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        body.AddChild(detailScroll);
        _detail = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _detail.AddThemeConstantOverride("separation", 10);
        detailScroll.AddChild(_detail);
    }

    /// <summary>Открыть экран для страны; tab — government, opposition или world.</summary>
    public void ShowCountry(string countryId, WorldSnapshot snapshot, string? tab = null)
    {
        if (countryId != _countryId)
        {
            _countryId = countryId;
            _person = null;
        }
        if (tab != null && Tabs.Contains(tab))
            ShowTabQuiet(tab);
        _shown = null;
        _snapshot = snapshot;
        var appearing = !Visible;
        Visible = true;
        Refresh(snapshot);
        if (appearing)
            AnimateIn(new Vector2(0, 0.1f), 0.2f, 0.985f);
    }

    void ShowTabQuiet(string tab)
    {
        if (tab != _tab)
            _person = null;
        _tab = tab;
        _search.Visible = tab == "world";
        _listScroll.ScrollVertical = 0;
    }

    void ShowTab(string tab)
    {
        ShowTabQuiet(tab);
        _shown = null;
        Render();
    }

    public void Refresh(WorldSnapshot snapshot)
    {
        _snapshot = snapshot;
        // Состав правительств и опросы меняются редко — перерисовываем раз в месяц или при выборе.
        var signature = $"{snapshot.Date:yyyy-MM}|{_countryId}|{_tab}|{_person}|{_search.Text}";
        if (signature == _shown)
            return;
        Render();
    }

    void Render()
    {
        if (_snapshot is not { } snapshot || _countryId == null || !snapshot.Countries.ContainsKey(_countryId))
            return;
        _shown = $"{snapshot.Date:yyyy-MM}|{_countryId}|{_tab}|{_person}|{_search.Text}";
        _title.Text = "Персонажи: " + CountryLabel(_countryId);
        foreach (var child in _tabs.GetChildren().OfType<Button>())
        {
            var active = (string)child.GetMeta("tab") == _tab;
            child.AddThemeColorOverride("font_color", active ? UiTheme.Accent : UiTheme.TextSecondary);
            child.AddThemeColorOverride("font_hover_color", active ? UiTheme.AccentLight : UiTheme.TextPrimary);
        }
        var rows = Rows(snapshot);
        _subtitle.Text = _tab switch
        {
            "government" => "Глава власти и министры. Сменить министра можно на экране «Правительство» (G).",
            "opposition" => rows.Count == 0
                ? "Оппозиции нет: в стране не действуют партии вне власти."
                : "Лидеры партий, которые не входят в правящий блок, — от самой популярной.",
            _ => "Главы всех стран мира — от самой мощной державы. Портреты появятся позже, пока — силуэты.",
        };
        if (_person == null || rows.All(r => r.Person.Id != _person))
            _person = rows.FirstOrDefault()?.Person.Id;
        RenderList(rows, snapshot);
        RenderDetail(rows.FirstOrDefault(r => r.Person.Id == _person), snapshot);
    }

    IReadOnlyList<PersonRow> Rows(WorldSnapshot snapshot)
    {
        switch (_tab)
        {
            case "government":
                return CharactersModel.Government(_data, snapshot, _countryId!);
            case "opposition":
                return CharactersModel.Opposition(snapshot, _countryId!);
            default:
                var query = _search.Text.Trim();
                var all = CharactersModel.WorldLeaders(snapshot, _countryId);
                return query.Length == 0
                    ? all
                    : all.Where(r => CountryLabel(r.Country).Contains(query, StringComparison.OrdinalIgnoreCase)
                                     || r.Person.Name.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        }
    }

    void RenderList(IReadOnlyList<PersonRow> rows, WorldSnapshot snapshot)
    {
        Clear(_list);
        if (rows.Count == 0)
        {
            _list.AddChild(Wrapped(_tab == "world" ? "Никого не нашли." : "Здесь пока никого нет.", 13, UiTheme.TextMuted));
            return;
        }
        foreach (var r in rows)
        {
            var row = new Button { Flat = true, FocusMode = FocusModeEnum.None, ToggleMode = true, ButtonPressed = r.Person.Id == _person };
            row.CustomMinimumSize = new Vector2(0, 48);
            var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            line.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            line.OffsetLeft = 6;
            line.OffsetRight = -8;
            line.AddThemeConstantOverride("separation", 10);
            row.AddChild(line);
            var portrait = new Portrait { CustomMinimumSize = new Vector2(32, 42), SizeFlagsVertical = SizeFlags.ShrinkCenter };
            portrait.Show(r.Person.Female, r.Person.Age, r.Person.Id);
            line.AddChild(portrait);
            var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
            text.AddThemeConstantOverride("separation", 0);
            text.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            line.AddChild(text);
            var name = UiTheme.Text(r.Person.Name, 14, UiTheme.Medium, UiTheme.TextPrimary);
            name.ClipText = true;
            name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            text.AddChild(name);
            var role = _tab == "world" ? $"{CountryLabel(r.Country)} · {r.Role}" : r.Role;
            var sub = UiTheme.Text(role, 12, null, UiTheme.TextMuted);
            sub.ClipText = true;
            sub.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            text.AddChild(sub);
            var right = _tab == "opposition" && r.Poll is { } poll ? Fmt.Value("percent", poll * 100) : r.Party?.Short ?? "";
            var tag = UiTheme.Text(right, 12, UiTheme.Numbers, r.Party != null ? UiTheme.Hex(r.Party.Color) : UiTheme.TextMuted);
            tag.VerticalAlignment = VerticalAlignment.Center;
            line.AddChild(tag);
            foreach (var c in new Control[] { name, sub, tag, text })
                c.MouseFilter = MouseFilterEnum.Ignore;
            var id = r.Person.Id;
            row.Pressed += () =>
            {
                _person = id;
                _shown = null;
                Render();
            };
            _list.AddChild(row);
        }
    }

    void RenderDetail(PersonRow? row, WorldSnapshot snapshot)
    {
        Clear(_detail);
        if (row == null)
            return;
        var p = row.Person;
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 18);
        _detail.AddChild(top);
        var portrait = new Portrait { CustomMinimumSize = new Vector2(120, 160) };
        portrait.Show(p.Female, p.Age, p.Id);
        top.AddChild(portrait);
        var head = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        head.AddThemeConstantOverride("separation", 4);
        top.AddChild(head);
        head.AddChild(UiTheme.Text(p.Name, 24, UiTheme.SerifBold));
        head.AddChild(Wrapped(row.Role + (row.Country != _countryId || _tab == "world" ? " · " + CountryLabel(row.Country) : ""), 15, UiTheme.Accent));
        var post = _tab == "opposition" ? "во главе партии" : "на посту";
        head.AddChild(Wrapped($"{Fmt.Age(p.Age)} · {post} {CharactersModel.Tenure(p.Since, snapshot.Date)}, с {Fmt.Date(p.Since)}", 13, UiTheme.TextSecondary));
        var partyLine = row.Party is { } party
            ? "Партия: " + Fmt.Quote(party.Name)
            : snapshot.Countries[row.Country].Politics is { Parties.Count: > 0 } ? (p.Female ? "Беспартийная" : "Беспартийный") : "Партий в стране нет";
        head.AddChild(Wrapped(partyLine, 13, UiTheme.TextSecondary));
        if (_tab == "opposition" && row.Poll is { } poll)
            head.AddChild(Wrapped($"В опросах — {Fmt.Value("percent", poll * 100)}, мест в парламенте — {row.Seats ?? 0}.", 13, UiTheme.TextSecondary));
        if (_tab == "world")
        {
            var country = snapshot.Countries[row.Country];
            var rank = StatisticsModel.Value(country, "power_rank") is { } r ? $"{r:0}-е место по мощи · " : "";
            var approval = StatisticsModel.Value(country, "approval_pct") is { } a ? $"одобрение власти {Fmt.Value("percent", a)}" : "";
            head.AddChild(Wrapped(rank + approval, 13, UiTheme.TextSecondary));
            var open = new Button { Text = "Правительство страны", FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
            open.AddThemeFontSizeOverride("font_size", 13);
            var cid = row.Country;
            open.Pressed += () => GovernmentRequested?.Invoke(cid);
            head.AddChild(open);
        }

        _detail.AddChild(UiTheme.Text("КАЧЕСТВА", 11, UiTheme.MapCountryFont, UiTheme.Accent));
        var meters = new VBoxContainer { CustomMinimumSize = new Vector2(0, 0) };
        meters.AddThemeConstantOverride("separation", 4);
        _detail.AddChild(meters);
        foreach (var (label, value, color) in GovernmentScreen.Qualities(p).Append(("Популярность", p.Popularity, Color.FromHtml("#c39bd3"))))
        {
            var meter = new Meter { CustomMinimumSize = new Vector2(420, 16), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
            meter.Show(label, value, color);
            meters.AddChild(meter);
        }
        _detail.AddChild(Wrapped("Компетентность — как быстро и хорошо работает ведомство; лояльность — насколько человек верен главе; " +
                                 "честность — как мало ворует; популярность — как к нему относятся люди.", 12, UiTheme.TextMuted));

        if (p.Traits.Count > 0)
        {
            _detail.AddChild(UiTheme.Text("ЧЕРТЫ", 11, UiTheme.MapCountryFont, UiTheme.Accent));
            foreach (var t in p.Traits)
                if (_traits.TryGetValue(t, out var trait))
                    _detail.AddChild(Wrapped($"{trait.Name} — {trait.Description}", 13, UiTheme.TextSecondary));
        }

        _detail.AddChild(UiTheme.Text("ВЗГЛЯДЫ", 11, UiTheme.MapCountryFont, UiTheme.Accent));
        var words = CharactersModel.ViewWords(p.Views);
        _detail.AddChild(Wrapped(words.Count == 0 ? "Умеренные взгляды по всем вопросам." : "Выступает " + string.Join(", ", words) + ".", 13,
            UiTheme.TextSecondary));
        var color2 = row.Party != null ? UiTheme.Hex(row.Party.Color) : UiTheme.Accent;
        for (var a = 0; a < _data.Parties.Axes.Count && a < p.Views.Count; a++)
        {
            var scale = new AxisScale { CustomMinimumSize = new Vector2(420, 16), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
            scale.Show(_data.Parties.Axes[a], p.Views[a], color2);
            _detail.AddChild(scale);
        }
    }

    string CountryLabel(string id) => _countries.TryGetValue(id, out var c) ? c.Name : id;

    static Label Wrapped(string text, int size, Color color)
    {
        var label = UiTheme.Text(text, size, null, color);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }

    static void Clear(Node node)
    {
        foreach (var child in node.GetChildren())
            child.QueueFree();
    }
}
