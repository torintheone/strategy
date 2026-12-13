using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Statistics;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Экран «Статистика». Вкладка «Показатели»: слева — все показатели по группам, в середине — график сравнения стран
/// по годам с медианой мира, справа — рейтинг всех стран (щелчок добавляет страну на график или убирает).
/// Вкладка «Место в мире»: место страны по главным показателям и насколько это хорошо.
/// </summary>
public partial class StatisticsScreen : GlassPanel
{
    static readonly Color Good = Color.FromHtml("#7fc49a");
    static readonly Color Middle = Color.FromHtml("#d8c27a");

    /// <summary>Цвета стран на графике: первая — страна экрана (золото), дальше — сравниваемые.</summary>
    static readonly Color[] Palette =
    [
        UiTheme.Accent, Color.FromHtml("#6fa8dc"), Color.FromHtml("#e07a7a"), Color.FromHtml("#8fd19e"), Color.FromHtml("#c39bd3"),
        Color.FromHtml("#f0a35e"), Color.FromHtml("#5fc7c0"), Color.FromHtml("#d6d6d6"), Color.FromHtml("#e3a3c8"), Color.FromHtml("#a3b86c"),
    ];

    GameData _data = null!;
    Dictionary<string, CountryRecord> _countries = null!;
    Label _title = null!;
    Label _subtitle = null!;
    HBoxContainer _tabs = null!;
    Control _statsPage = null!;
    ScrollContainer _placesPage = null!;
    GridContainer _places = null!;
    readonly Dictionary<string, Button> _statButtons = new(StringComparer.Ordinal);
    Label _statName = null!;
    Label _statInfo = null!;
    CompareChart _chart = null!;
    HFlowContainer _legend = null!;
    VBoxContainer _ranking = null!;
    ScrollContainer _rankingScroll = null!;
    WorldSnapshot? _snapshot;
    string? _countryId;
    string _stat = "gdp_ppp_per_capita";
    string _tab = "stats";
    readonly List<string> _compare = [];
    string? _shown;
    /// <summary>Строки рейтинга (страна, кнопка, точка): при смене сравниваемых стран перекрашиваются, а не строятся заново.</summary>
    readonly List<(string Country, Button Row, Label Dot)> _rows = [];
    string? _rankingKey;

    public event Action? Closed;

    public string? CountryId => _countryId;
    public string Stat => _stat;
    public IReadOnlyList<string> Compared => _compare;

    public void Setup(GameData data)
    {
        _data = data;
        _countries = data.Countries.Countries.ToDictionary(c => c.Id, StringComparer.Ordinal);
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
        foreach (var (id, text) in new[] { ("stats", "Показатели и сравнение"), ("places", "Место в мире") })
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
        _statsPage = body;
        BuildStatList(body);
        BuildMiddle(body);
        BuildRanking(body);

        _placesPage = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, Visible = false,
        };
        column.AddChild(_placesPage);
        var places = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        places.AddThemeConstantOverride("separation", 10);
        _placesPage.AddChild(places);
        places.AddChild(Wrapped("Место страны среди всех стран мира по главным показателям. Полоса — насколько это хорошо: длинная зелёная — " +
                                "среди лучших, короткая красная — среди худших. Щёлкните карточку, чтобы открыть рейтинг и график.", 13, UiTheme.TextMuted));
        _places = new GridContainer { Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _places.AddThemeConstantOverride("h_separation", 10);
        _places.AddThemeConstantOverride("v_separation", 10);
        places.AddChild(_places);
    }

    void BuildStatList(HBoxContainer body)
    {
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(250, 0), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        body.AddChild(scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 1);
        scroll.AddChild(list);
        foreach (var group in _data.Statistics.Groups)
        {
            var title = UiTheme.Text(group.Name.ToUpperInvariant(), 11, UiTheme.MapCountryFont, UiTheme.Accent);
            title.CustomMinimumSize = new Vector2(0, 26);
            title.VerticalAlignment = VerticalAlignment.Bottom;
            list.AddChild(title);
            foreach (var stat in group.Stats)
            {
                var def = _data.Indicator(stat);
                var button = new Button
                {
                    Text = def.Name, Flat = true, FocusMode = FocusModeEnum.None, ToggleMode = true, Alignment = HorizontalAlignment.Left,
                    TooltipText = def.Description, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                };
                button.AddThemeFontSizeOverride("font_size", 13);
                var id = stat;
                button.Pressed += () => ChooseStat(id);
                list.AddChild(button);
                _statButtons[stat] = button;
            }
        }
    }

    void BuildMiddle(HBoxContainer body)
    {
        var middle = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        middle.AddThemeConstantOverride("separation", 8);
        body.AddChild(middle);
        _statName = UiTheme.Text("", 22, UiTheme.SerifBold);
        middle.AddChild(_statName);
        _statInfo = Wrapped("", 13, UiTheme.TextSecondary);
        middle.AddChild(_statInfo);
        _chart = new CompareChart { SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 300) };
        middle.AddChild(_chart);
        _legend = new HFlowContainer();
        _legend.AddThemeConstantOverride("h_separation", 6);
        _legend.AddThemeConstantOverride("v_separation", 6);
        middle.AddChild(_legend);
        middle.AddChild(Wrapped("Щёлкните страну в рейтинге справа, чтобы добавить её на график или убрать. Серый пунктир — медиана мира: " +
                                "у половины стран больше, у половины меньше.", 12, UiTheme.TextMuted));
    }

    void BuildRanking(HBoxContainer body)
    {
        var right = new VBoxContainer { CustomMinimumSize = new Vector2(340, 0) };
        right.AddThemeConstantOverride("separation", 6);
        body.AddChild(right);
        right.AddChild(UiTheme.Text("РЕЙТИНГ СТРАН", 11, UiTheme.MapCountryFont, UiTheme.Accent));
        _rankingScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        right.AddChild(_rankingScroll);
        _ranking = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _ranking.AddThemeConstantOverride("separation", 0);
        _rankingScroll.AddChild(_ranking);
    }

    /// <summary>Открыть экран для страны; stat — какой показатель показать сразу, tab — вкладку (stats или places).</summary>
    public void ShowCountry(string countryId, WorldSnapshot snapshot, string? stat = null, string? tab = null)
    {
        if (countryId != _countryId)
        {
            _countryId = countryId;
            _compare.Clear();
            _compare.Add(countryId);
            _compare.AddRange(StatisticsModel.Peers(_data, snapshot, countryId, 3));
        }
        if (stat != null && _statButtons.ContainsKey(stat))
            _stat = stat;
        if (tab is "stats" or "places")
            _tab = tab;
        _shown = null;
        var appearing = !Visible;
        Visible = true;
        Refresh(snapshot);
        if (appearing)
            AnimateIn(new Vector2(0, 0.1f), 0.2f, 0.985f);
    }

    /// <summary>Добавить страну на график или убрать её (страну экрана убрать нельзя).</summary>
    public void ToggleCompare(string country)
    {
        if (country == _countryId)
            return;
        if (!_compare.Remove(country))
        {
            if (_compare.Count >= _data.Statistics.CompareMax)
                _compare.RemoveAt(_compare.Count - 1);
            _compare.Add(country);
        }
        _shown = null;
        Render();
    }

    public void ChooseStat(string stat)
    {
        _stat = stat;
        _tab = "stats";
        _shown = null;
        Render();
        _rankingScroll.ScrollVertical = 0;
    }

    void ShowTab(string tab)
    {
        _tab = tab;
        _shown = null;
        Render();
    }

    public void Refresh(WorldSnapshot snapshot)
    {
        _snapshot = snapshot;
        // Показатели меняются каждый день, а перестраивать рейтинг из двухсот строк дорого — обновляем раз в месяц.
        var signature = $"{snapshot.Date:yyyy-MM}|{_countryId}|{_stat}|{_tab}|{string.Join(",", _compare)}";
        if (signature == _shown)
            return;
        _shown = signature;
        Render();
    }

    void Render()
    {
        if (_snapshot is not { } snapshot || _countryId == null || !snapshot.Countries.ContainsKey(_countryId))
            return;
        _shown = $"{snapshot.Date:yyyy-MM}|{_countryId}|{_stat}|{_tab}|{string.Join(",", _compare)}";
        _title.Text = "Статистика: " + CountryLabel(_countryId);
        _subtitle.Text = $"{_data.Statistics.Groups.Sum(g => g.Stats.Count)} показателей по всем странам мира · данные на {Fmt.Date(snapshot.Date)}";
        foreach (var child in _tabs.GetChildren().OfType<Button>())
        {
            var active = (string)child.GetMeta("tab") == _tab;
            child.AddThemeColorOverride("font_color", active ? UiTheme.Accent : UiTheme.TextSecondary);
            child.AddThemeColorOverride("font_hover_color", active ? UiTheme.AccentLight : UiTheme.TextPrimary);
        }
        _statsPage.Visible = _tab == "stats";
        _placesPage.Visible = _tab == "places";
        if (_tab == "places")
        {
            RenderPlaces(snapshot);
            return;
        }
        foreach (var (id, button) in _statButtons)
            button.SetPressedNoSignal(id == _stat);
        var def = _data.Indicator(_stat);
        var ranking = StatisticsModel.Ranking(_data, snapshot, _stat);
        _statName.Text = def.Name;
        var place = ranking.FirstOrDefault(r => r.Country == _countryId);
        var direction = StatisticsModel.Direction(_data, _stat);
        var better = direction > 0 ? " Чем больше, тем лучше." : direction < 0 ? " Чем меньше, тем лучше." : "";
        _statInfo.Text = def.Description + better + (place != null
            ? $" {CountryLabel(_countryId)}: {Fmt.Value(def.Format, place.Value, def.Unit)} — {place.Place}-е место из {ranking.Count}."
            : $" У страны «{CountryLabel(_countryId)}» нет данных.");
        RenderChart(snapshot, def);
        RenderLegend();
        var key = $"{snapshot.Date:yyyy-MM}|{_countryId}|{_stat}";
        if (key != _rankingKey)
        {
            _rankingKey = key;
            RenderRanking(ranking, def);
        }
        MarkRanking();
    }

    /// <summary>Точки цвета линии у стран на графике и подсказки «добавить» или «убрать».</summary>
    void MarkRanking()
    {
        foreach (var (country, row, dot) in _rows)
        {
            var compared = _compare.Contains(country);
            dot.Text = compared ? "●" : "";
            dot.AddThemeColorOverride("font_color", ColorOf(country));
            row.TooltipText = country == _countryId ? "Страна экрана" : compared ? "Убрать с графика" : "Добавить на график";
        }
    }

    void RenderChart(WorldSnapshot snapshot, IndicatorDef def)
    {
        var lines = _compare.Where(snapshot.Countries.ContainsKey)
            .Select(id => (Id: (string?)id, Line: StatisticsModel.Series(snapshot.Countries[id], _stat)))
            .Append((Id: null, Line: StatisticsModel.WorldMedian(snapshot, _stat)))
            .ToList();
        var years = lines.SelectMany(l => l.Line.Years.Select(y => y.Year)).Distinct().Order().ToList();
        var now = lines.Any(l => l.Line.Now != null);
        var columns = years.Select(y => y.ToString()).ToList();
        if (now)
            columns.Add("сейчас");
        var series = new List<CompareChart.Series>();
        foreach (var (id, line) in lines)
        {
            var byYear = line.Years.ToDictionary(y => y.Year, y => y.Value);
            var values = years.Select(y => byYear.TryGetValue(y, out var v) ? v : double.NaN).ToList();
            if (now)
                values.Add(line.Now ?? double.NaN);
            series.Add(id == null
                ? new CompareChart.Series("Медиана мира", UiTheme.TextMuted, values, Dashed: true)
                : new CompareChart.Series(ShortName(id), ColorOf(id), values));
        }
        _chart.Show(columns, series, def.Format, def.Unit, now);
    }

    void RenderLegend()
    {
        Clear(_legend);
        foreach (var id in _compare)
        {
            var chip = new Button
            {
                Text = id == _countryId ? "● " + ShortName(id) : "● " + ShortName(id) + "  ×", FocusMode = FocusModeEnum.None,
                TooltipText = id == _countryId ? "Страна экрана" : "Убрать с графика",
            };
            chip.AddThemeFontSizeOverride("font_size", 13);
            chip.AddThemeColorOverride("font_color", ColorOf(id));
            chip.AddThemeColorOverride("font_hover_color", ColorOf(id).Lightened(0.25f));
            var cid = id;
            chip.Pressed += () => ToggleCompare(cid);
            chip.Disabled = id == _countryId;
            chip.AddThemeColorOverride("font_disabled_color", ColorOf(id));
            _legend.AddChild(chip);
        }
    }

    void RenderRanking(IReadOnlyList<RankRow> ranking, IndicatorDef def)
    {
        Clear(_ranking);
        _rows.Clear();
        if (ranking.Count == 0)
        {
            _ranking.AddChild(UiTheme.Text("Нет данных ни по одной стране", 13, null, UiTheme.TextMuted));
            return;
        }
        foreach (var r in ranking)
        {
            var mine = r.Country == _countryId;
            var row = new Button { Flat = true, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 26) };
            if (mine)
                row.AddThemeStyleboxOverride("normal", UiTheme.Box(UiTheme.ButtonPressed, null, 6, 0, 0));
            var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            line.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            line.OffsetLeft = 6;
            line.OffsetRight = -8;
            line.AddThemeConstantOverride("separation", 8);
            row.AddChild(line);
            var place = UiTheme.Text(r.Place.ToString(), 12, UiTheme.Numbers, UiTheme.TextMuted);
            place.CustomMinimumSize = new Vector2(30, 0);
            place.HorizontalAlignment = HorizontalAlignment.Right;
            place.VerticalAlignment = VerticalAlignment.Center;
            line.AddChild(place);
            var dot = UiTheme.Text("", 11, null, UiTheme.TextMuted);
            dot.CustomMinimumSize = new Vector2(10, 0);
            dot.VerticalAlignment = VerticalAlignment.Center;
            line.AddChild(dot);
            var name = UiTheme.Text(CountryLabel(r.Country), 13, mine ? UiTheme.SemiBold : null, mine ? UiTheme.Accent : UiTheme.TextPrimary);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            name.VerticalAlignment = VerticalAlignment.Center;
            name.ClipText = true;
            name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            line.AddChild(name);
            var value = UiTheme.Text(Fmt.Value(def.Format, r.Value, def.Unit), 13, UiTheme.Numbers, mine ? UiTheme.Accent : UiTheme.TextSecondary);
            value.VerticalAlignment = VerticalAlignment.Center;
            line.AddChild(value);
            foreach (var label in new[] { place, dot, name, value })
                label.MouseFilter = MouseFilterEnum.Ignore;
            var id = r.Country;
            row.Pressed += () => ToggleCompare(id);
            _ranking.AddChild(row);
            _rows.Add((id, row, dot));
        }
    }

    void RenderPlaces(WorldSnapshot snapshot)
    {
        Clear(_places);
        foreach (var row in StatisticsModel.Overview(_data, snapshot, _countryId!))
        {
            var def = _data.Indicator(row.Stat);
            var card = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 96), SizeFlagsHorizontal = SizeFlags.ExpandFill };
            card.AddThemeStyleboxOverride("normal", UiTheme.Box(UiTheme.ButtonBg, UiTheme.PanelBorder, 10, 0, 0));
            card.AddThemeStyleboxOverride("hover", UiTheme.Box(UiTheme.ButtonHover, UiTheme.PanelBorder, 10, 0, 0));
            card.AddThemeStyleboxOverride("pressed", UiTheme.Box(UiTheme.ButtonPressed, UiTheme.PanelBorder, 10, 0, 0));
            card.TooltipText = def.Description;
            var box = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            box.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            box.OffsetLeft = 12;
            box.OffsetRight = -12;
            box.OffsetTop = 10;
            box.OffsetBottom = -10;
            box.AddThemeConstantOverride("separation", 4);
            card.AddChild(box);
            var name = UiTheme.Text(def.Name, 13, null, UiTheme.TextSecondary);
            name.ClipText = true;
            name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            box.AddChild(name);
            var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            box.AddChild(line);
            var value = UiTheme.Text(Fmt.Value(def.Format, row.Value, def.Unit), 20, UiTheme.Numbers, UiTheme.TextPrimary);
            value.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            line.AddChild(value);
            var color = Tone(row.Score ?? 0.5);
            var place = UiTheme.Text($"{row.Place}-е из {row.Of}", 14, UiTheme.Medium, color);
            place.VerticalAlignment = VerticalAlignment.Center;
            line.AddChild(place);
            var bar = new ScoreBar { Score = (float)(row.Score ?? 0.5), Color = color, CustomMinimumSize = new Vector2(0, 6) };
            box.AddChild(bar);
            foreach (var c in new Control[] { name, value, place, bar, line })
                c.MouseFilter = MouseFilterEnum.Ignore;
            var stat = row.Stat;
            card.Pressed += () => ChooseStat(stat);
            _places.AddChild(card);
        }
    }

    /// <summary>Оценка места: верхняя треть — зелёный, нижняя — красный.</summary>
    static Color Tone(double score) => score >= 2.0 / 3 ? Good : score <= 1.0 / 3 ? UiTheme.Critical : Middle;

    Color ColorOf(string id)
    {
        var i = _compare.IndexOf(id);
        return i < 0 ? UiTheme.TextMuted : Palette[i % Palette.Length];
    }

    string CountryLabel(string id) => _countries.TryGetValue(id, out var c) ? c.Name : id;

    string ShortName(string id) => _countries.TryGetValue(id, out var c) ? c.ShortName : id;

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

    /// <summary>Полоса оценки: тёмная дорожка и цветная часть длиной Score (0–1).</summary>
    sealed partial class ScoreBar : Control
    {
        public float Score { get; set; }
        public Color Color { get; set; }

        public override void _Draw()
        {
            var h = Size.Y;
            DrawRect(new Rect2(0, 0, Size.X, h), new Color(1, 1, 1, 0.07f));
            DrawRect(new Rect2(0, 0, Math.Max(h, Size.X * Math.Clamp(Score, 0, 1)), h), Color);
        }
    }
}
