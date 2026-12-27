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
public partial class StatisticsScreen : SheetScreen
{
    static Color Good => UiTheme.Good;
    static Color Middle => UiTheme.Palette.Middle;

    /// <summary>Цвета стран на графике: первая — страна экрана (акцент), дальше — сравниваемые.</summary>
    static Color[] Palette => UiTheme.Palette.Series;

    GameData _data = null!;
    Dictionary<string, CountryRecord> _countries = null!;
    Control _statsPage = null!;
    ScrollContainer _placesPage = null!;
    GridContainer _places = null!;
    readonly Dictionary<string, (Button Row, FoldSection Group)> _statButtons = new(StringComparer.Ordinal);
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

    public string? CountryId => _countryId;
    public string Stat => _stat;
    public IReadOnlyList<string> Compared => _compare;

    public void Setup(GameData data)
    {
        _data = data;
        _countries = data.Countries.Countries.ToDictionary(c => c.Id, StringComparer.Ordinal);
        InitSheet(new TabRow([("stats", "Показатели и сравнение"), ("places", "Место в мире")], _tab));
        Tabs.Chosen += ShowTab;
        var body = Split();
        _statsPage = body;
        BuildStatList(body);
        body.AddChild(new VSeparator());
        BuildMiddle(body);
        body.AddChild(new VSeparator());
        BuildRanking(body);

        _placesPage = Kit.Scroll(0, 14, out var places);
        _placesPage.Visible = false;
        Page.AddChild(_placesPage);
        _places = new GridContainer { Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _places.AddThemeConstantOverride("h_separation", 12);
        _places.AddThemeConstantOverride("v_separation", 12);
        places.AddChild(_places);
    }

    /// <summary>Показатели по группам: группа раскрывается щелчком, при открытии экрана раскрыта только та, где выбранный показатель.</summary>
    void BuildStatList(HBoxContainer body)
    {
        body.AddChild(Kit.Scroll(290, 0, out var list));
        foreach (var group in _data.Statistics.Groups)
        {
            var fold = new FoldSection(group.Name);
            fold.Content.AddThemeConstantOverride("separation", 0);
            list.AddChild(fold);
            foreach (var stat in group.Stats)
            {
                var def = _data.Indicator(stat);
                var button = new Button
                {
                    Text = def.Name, FocusMode = FocusModeEnum.None, ToggleMode = true, Alignment = HorizontalAlignment.Left,
                    TooltipText = def.Name + "\n" + def.Description, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                };
                button.AddThemeFontSizeOverride("font_size", Kit.Body);
                button.AddThemeFontOverride("font", UiTheme.Regular);
                UiTheme.Row(button, padH: 12, padV: 5);
                button.Pressed += () => ChooseStat(stat);
                fold.Content.AddChild(button);
                _statButtons[stat] = (button, fold);
            }
        }
    }

    void BuildMiddle(HBoxContainer body)
    {
        var middle = Kit.Column(8);
        body.AddChild(middle);
        _statName = Kit.Title("");
        middle.AddChild(_statName);
        _statInfo = Kit.Wrapped("", Kit.Body, UiTheme.TextSecondary);
        middle.AddChild(_statInfo);
        _chart = new CompareChart { SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 240) };
        middle.AddChild(_chart);
        _legend = new HFlowContainer();
        _legend.AddThemeConstantOverride("h_separation", 8);
        _legend.AddThemeConstantOverride("v_separation", 8);
        middle.AddChild(_legend);
    }

    void BuildRanking(HBoxContainer body)
    {
        var right = Kit.Column(6);
        right.SizeFlagsHorizontal = SizeFlags.Fill;
        right.CustomMinimumSize = new Vector2(370, 0);
        body.AddChild(right);
        right.AddChild(Kit.Heading("Рейтинг стран"));
        right.AddChild(Kit.Muted("Щёлкните страну, чтобы сравнить её на графике. Правая кнопка — меню страны."));
        _rankingScroll = Kit.Scroll(370, 0, out _ranking);
        right.AddChild(_rankingScroll);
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
        FoldAllBut(_stat);
        Appear(() => Refresh(snapshot));
    }

    void FoldAllBut(string stat)
    {
        foreach (var (_, group) in _statButtons.Values)
            group.Open = group == _statButtons[stat].Group;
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

    /// <summary>Поставить страну на график, если её там ещё нет.</summary>
    public void Compare(string country)
    {
        if (!_compare.Contains(country))
            ToggleCompare(country);
    }

    public void ChooseStat(string stat)
    {
        _stat = stat;
        _tab = "stats";
        _statButtons[stat].Group.Open = true;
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
        Info = $"{ShortName(_countryId)}, данные на {Fmt.Date(snapshot.Date)}";
        Tabs.Active = _tab;
        _statsPage.Visible = _tab == "stats";
        _placesPage.Visible = _tab == "places";
        if (_tab == "places")
        {
            RenderPlaces(snapshot);
            return;
        }
        foreach (var (id, (button, _)) in _statButtons)
            button.SetPressedNoSignal(id == _stat);
        var def = _data.Indicator(_stat);
        var ranking = StatisticsModel.Ranking(_data, snapshot, _stat);
        Kit.SetLine(_statName, def.Name);
        var place = ranking.FirstOrDefault(r => r.Country == _countryId);
        var direction = StatisticsModel.Direction(_data, _stat);
        var better = direction > 0 ? " Чем больше, тем лучше." : direction < 0 ? " Чем меньше, тем лучше." : "";
        _statInfo.Text = def.Description + better + (place != null
            ? $" {CountryLabel(_countryId)}: {Fmt.Value(def.Format, place.Value, def.Unit)}, {place.Place}-е место из {ranking.Count}."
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
            row.TooltipText = (country == _countryId ? "Страна экрана" : compared ? "Убрать с графика" : "Добавить на график") + "\nПравая кнопка — меню страны";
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
        Kit.Clear(_legend);
        foreach (var id in _compare)
        {
            var chip = new Button
            {
                CustomMinimumSize = new Vector2(0, 36),
                Text = id == _countryId ? "● " + ShortName(id) : "● " + ShortName(id) + "  ×", FocusMode = FocusModeEnum.None,
                TooltipText = id == _countryId ? "Страна экрана" : "Убрать с графика",
            };
            chip.AddThemeFontSizeOverride("font_size", 16);
            chip.AddThemeColorOverride("font_color", ColorOf(id));
            chip.AddThemeColorOverride("font_hover_color", ColorOf(id).Lightened(0.25f));
            var cid = id;
            chip.Pressed += () => Kit.Later(() => ToggleCompare(cid));
            chip.Disabled = id == _countryId;
            chip.AddThemeColorOverride("font_disabled_color", ColorOf(id));
            _legend.AddChild(chip);
        }
    }

    void RenderRanking(IReadOnlyList<RankRow> ranking, IndicatorDef def)
    {
        Kit.Clear(_ranking);
        _rows.Clear();
        if (ranking.Count == 0)
        {
            _ranking.AddChild(UiTheme.Text("Нет данных ни по одной стране", Kit.Body, null, UiTheme.TextMuted));
            return;
        }
        foreach (var r in ranking)
        {
            var mine = r.Country == _countryId;
            var row = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 34) };
            UiTheme.Row(row);
            if (mine)
                row.AddThemeStyleboxOverride("normal", UiTheme.Box(UiTheme.Highlight, null, 6, 0, 0));
            var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            line.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            line.OffsetLeft = 6;
            line.OffsetRight = -8;
            line.AddThemeConstantOverride("separation", 8);
            row.AddChild(line);
            var place = UiTheme.Text(r.Place.ToString(), Kit.Note, UiTheme.Numbers, UiTheme.TextMuted);
            place.CustomMinimumSize = new Vector2(34, 0);
            place.HorizontalAlignment = HorizontalAlignment.Right;
            place.VerticalAlignment = VerticalAlignment.Center;
            line.AddChild(place);
            var dot = UiTheme.Text("", 14, null, UiTheme.TextMuted);
            dot.CustomMinimumSize = new Vector2(14, 0);
            dot.VerticalAlignment = VerticalAlignment.Center;
            line.AddChild(dot);
            var name = UiTheme.Text(CountryLabel(r.Country), 16, mine ? UiTheme.SemiBold : null, mine ? UiTheme.Accent : UiTheme.TextPrimary);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            name.VerticalAlignment = VerticalAlignment.Center;
            name.ClipText = true;
            name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            line.AddChild(name);
            var value = UiTheme.Text(Fmt.Value(def.Format, r.Value, def.Unit), 16, UiTheme.Numbers, mine ? UiTheme.Accent : UiTheme.TextSecondary);
            value.VerticalAlignment = VerticalAlignment.Center;
            line.AddChild(value);
            foreach (var label in new[] { place, dot, name, value })
                label.MouseFilter = MouseFilterEnum.Ignore;
            var id = r.Country;
            row.Pressed += () => ToggleCompare(id);
            CountryLink.Attach(row, id);
            _ranking.AddChild(row);
            _rows.Add((id, row, dot));
        }
    }

    void RenderPlaces(WorldSnapshot snapshot)
    {
        Kit.Clear(_places);
        foreach (var row in StatisticsModel.Overview(_data, snapshot, _countryId!))
        {
            var def = _data.Indicator(row.Stat);
            var card = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 124), SizeFlagsHorizontal = SizeFlags.ExpandFill };
            card.AddThemeStyleboxOverride("normal", UiTheme.Box(UiTheme.Tint(0.04f), null, 12, 0, 0));
            card.AddThemeStyleboxOverride("hover", UiTheme.Box(UiTheme.ButtonHover, null, 12, 0, 0));
            card.AddThemeStyleboxOverride("pressed", UiTheme.Box(UiTheme.Highlight, null, 12, 0, 0));
            card.TooltipText = def.Description;
            var box = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            box.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            box.OffsetLeft = 16;
            box.OffsetRight = -16;
            box.OffsetTop = 12;
            box.OffsetBottom = -14;
            box.AddThemeConstantOverride("separation", 4);
            card.AddChild(box);
            var name = UiTheme.Text(def.Name, 16, null, UiTheme.TextSecondary);
            name.ClipText = true;
            name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            box.AddChild(name);
            var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            box.AddChild(line);
            var value = UiTheme.Text(Fmt.Value(def.Format, row.Value, def.Unit), 24, UiTheme.SemiBold, UiTheme.TextPrimary);
            value.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            line.AddChild(value);
            var color = Tone(row.Score ?? 0.5);
            var place = UiTheme.Text($"{row.Place}-е из {row.Of}", 16, UiTheme.Medium, color);
            place.VerticalAlignment = VerticalAlignment.Center;
            line.AddChild(place);
            var bar = new ScoreBar { Score = (float)(row.Score ?? 0.5), Color = color, CustomMinimumSize = new Vector2(0, 8) };
            box.AddChild(bar);
            foreach (var c in new Control[] { name, value, place, bar, line })
                c.MouseFilter = MouseFilterEnum.Ignore;
            var stat = row.Stat;
            card.Pressed += () => Kit.Later(() => ChooseStat(stat));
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

    /// <summary>Полоса оценки: тёмная дорожка и цветная часть длиной Score (0–1).</summary>
    sealed partial class ScoreBar : Control
    {
        public float Score { get; set; }
        public Color Color { get; set; }

        public override void _Draw()
        {
            var h = Size.Y;
            DrawRect(new Rect2(0, 0, Size.X, h), UiTheme.Track);
            DrawRect(new Rect2(0, 0, Math.Max(h, Size.X * Math.Clamp(Score, 0, 1)), h), Color);
        }
    }
}
