using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Карточка страны справа. Сначала коротко: отношения с нами (у своей страны — одобрение), четыре показателя со словами и что можно
/// сделать. Кнопка «Полное досье» раскрывает всё остальное — разделы показателей, решения правительства, регионы
/// (CountryPanel.Full.cs). Высота — по содержимому, но не больше места между верхней строкой и нижней панелью.
/// </summary>
public partial class CountryPanel : CardPanel
{
    /// <summary>Поле справа, в котором ходит полоса прокрутки, и ширина самой полосы.</summary>
    const int ScrollRoom = 14;
    const int ScrollBar = 4;

    GameData _data = null!;
    Dictionary<string, RegionRecord> _regions = null!;
    Label _name = null!;
    Label _headline = null!;
    Label _status = null!;
    PanelContainer _regionBox = null!;
    Label _regionTitle = null!;
    Label _regionLine = null!;
    Label _regionControl = null!;
    Label _regionSites = null!;
    Label _regionLife = null!;
    Button _regionBuild = null!;
    Control _regionButtons = null!;
    ScrollContainer _scroll = null!;
    VBoxContainer _scrollBody = null!;
    VBoxContainer _brief = null!;
    HBoxContainer _summary = null!;
    Label _big = null!;
    Label _summaryText = null!;
    readonly Dictionary<string, (Control Row, Label Word, Label Value)> _stats = new();
    VBoxContainer _actions = null!;
    string? _actionsShown;
    Button _play = null!;
    Button _toggle = null!;
    string? _countryId;
    string? _regionId;
    WorldSnapshot? _snapshot;

    public event Action? Closed;
    public event Action<string>? PlayAs;
    public event Action<string>? RegionChosen;
    /// <summary>Открыть экран об этой стране: government, politics, diplomacy, wars или intelligence.</summary>
    public event Action<string, string>? ScreenRequested;
    /// <summary>Действие дипломатии: страна и команда (visit, aid, propose:вид, lift).</summary>
    public event Action<string, string>? ActionChosen;

    /// <summary>Построить что-нибудь в этой области своей страны.</summary>
    public event Action<string>? BuildRequested;

    /// <summary>Открыть страницу региона.</summary>
    public event Action<string>? RegionRequested;

    /// <summary>Щелчок по показателю: страна и показатель, который открыть в «Статистике».</summary>
    public event Action<string, string>? StatRequested;

    public string? CountryId => _countryId;

    /// <summary>Сколько действий предложено и сколько показателей видно со значением (для дымового теста).</summary>
    public (int Actions, int Stats) Shown => (_actions.Visible ? _actions.GetChildCount() : 0, _stats.Values.Count(s => s.Value.Text is { Length: > 0 } and not "—"));

    public void Setup(GameData data)
    {
        _data = data;
        _regions = data.Regions.Regions.ToDictionary(r => r.Id, StringComparer.Ordinal);
        Hud.PlaceRight(this, fullHeight: false);
        MouseFilter = MouseFilterEnum.Stop;
        InitCard(padH: 24, padV: 20);

        // Полоса прокрутки ходит в поле карточки, поэтому справа у всего, кроме неё, свой отступ.
        Body.AddThemeConstantOverride("margin_right", 24 - ScrollRoom);
        var column = Column(14);
        Body.AddChild(column);
        BuildHeader(Inset(column, ScrollRoom));
        _scroll = Hud.SteadyScroll();
        column.AddChild(_scroll);
        _scrollBody = Inset(_scroll, ScrollRoom - ScrollBar);
        var bottom = Inset(column, ScrollRoom);
        BuildBrief();
        BuildFull();

        _play = new Button { Text = "Играть за эту страну", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 50) };
        UiTheme.Primary(_play, 12, 14, 8);
        _play.AddThemeFontSizeOverride("font_size", 18);
        _play.Pressed += () =>
        {
            if (_countryId != null)
                PlayAs?.Invoke(_countryId);
        };
        bottom.AddChild(_play);
        _toggle = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 46) };
        _toggle.AddThemeFontSizeOverride("font_size", 17);
        foreach (var (state, bg) in new[] { ("normal", Colors.Transparent), ("hover", UiTheme.ButtonBg), ("pressed", UiTheme.ButtonHover) })
        {
            var box = UiTheme.Box(bg, UiTheme.Hairline, 12, 14, 8);
            box.SetBorderWidthAll(2);
            _toggle.AddThemeStyleboxOverride(state, box);
        }
        _toggle.AddThemeColorOverride("font_pressed_color", UiTheme.TextPrimary);
        _toggle.Pressed += () => Full = !Full;
        bottom.AddChild(_toggle);
        Full = false;
    }

    /// <summary>Показано полное досье (иначе — короткая карточка).</summary>
    public bool Full
    {
        get => _full.Visible;
        set
        {
            _full.Visible = value;
            _brief.Visible = !value;
            _toggle.Text = value ? "Коротко" : "Полное досье";
            _scroll.ScrollVertical = 0;
            if (_snapshot != null)
                Refresh(_snapshot);
        }
    }

    /// <summary>Столбец внутри контейнера с отступом справа.</summary>
    static VBoxContainer Inset(Container parent, int right)
    {
        var margin = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        margin.AddThemeConstantOverride("margin_right", right);
        parent.AddChild(margin);
        var column = Column(14);
        margin.AddChild(column);
        return column;
    }

    static VBoxContainer Column(int separation)
    {
        var box = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", separation);
        return box;
    }

    void BuildHeader(VBoxContainer column)
    {
        var header = new HBoxContainer();
        column.AddChild(header);
        var titles = Column(2);
        header.AddChild(titles);
        _name = Wrapped("", 28, UiTheme.TextPrimary);
        _name.AddThemeFontOverride("font", UiTheme.SerifBold);
        titles.AddChild(_name);
        _headline = Wrapped("", 16, UiTheme.TextMuted);
        titles.AddChild(_headline);
        var close = new IconButton("close") { TooltipText = "Закрыть (Esc)", SizeFlagsVertical = SizeFlags.ShrinkBegin };
        close.Pressed += () => Closed?.Invoke();
        header.AddChild(close);
        _status = Wrapped("", 15, UiTheme.AccentStrong);
        column.AddChild(_status);

        // Выбранный на карте регион.
        _regionBox = new PanelContainer();
        _regionBox.AddThemeStyleboxOverride("panel", UiTheme.Box(UiTheme.ButtonBg, null, 10, 14, 8));
        column.AddChild(_regionBox);
        var region = Column(0);
        _regionBox.AddChild(region);
        _regionTitle = Wrapped("", 16, UiTheme.TextPrimary);
        _regionTitle.AddThemeFontOverride("font", UiTheme.SemiBold);
        _regionLine = Wrapped("", 15, UiTheme.TextSecondary);
        _regionLine.MouseFilter = MouseFilterEnum.Stop;
        _regionControl = Wrapped("", 15, UiTheme.Critical);
        _regionSites = Wrapped("", 15, UiTheme.TextPrimary);
        _regionLife = Wrapped("", 15, UiTheme.TextPrimary);
        foreach (var label in new[] { _regionTitle, _regionLine, _regionLife, _regionControl, _regionSites })
            region.AddChild(label);
        _regionBuild = Kit.Push("Построить здесь", () =>
        {
            if (_regionId != null)
                BuildRequested?.Invoke(_regionId);
        }, primary: true);
        _regionBuild.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        var air = new MarginContainer();
        air.AddThemeConstantOverride("margin_top", 6);
        var buttons = Kit.Row(8);
        air.AddChild(buttons);
        buttons.AddChild(_regionBuild);
        buttons.AddChild(Kit.Push("О регионе", () =>
        {
            if (_regionId != null)
                RegionRequested?.Invoke(_regionId);
        }));
        _regionButtons = air;
        region.AddChild(air);
    }

    void BuildBrief()
    {
        _brief = Column(14);
        _scrollBody.AddChild(_brief);
        _summary = new HBoxContainer { MouseFilter = MouseFilterEnum.Stop };
        _summary.AddThemeConstantOverride("separation", 18);
        _brief.AddChild(_summary);
        _big = UiTheme.Text("", 44, UiTheme.SemiBold);
        _summary.AddChild(_big);
        _summaryText = Wrapped("", 17, UiTheme.TextPrimary);
        _summaryText.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _summaryText.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _summary.AddChild(_summaryText);

        var stats = Column(0);
        _brief.AddChild(stats);
        foreach (var id in _data.Interface.Dossier.Stats)
        {
            stats.AddChild(new HSeparator());
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Pass, CustomMinimumSize = new Vector2(0, 26) };
            row.AddThemeConstantOverride("separation", 16);
            var name = UiTheme.Text(_data.Indicator(id).Name, 17);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var word = UiTheme.Text("", 16);
            var value = UiTheme.Text("", 18, UiTheme.Numbers);
            value.CustomMinimumSize = new Vector2(84, 0);
            value.HorizontalAlignment = HorizontalAlignment.Right;
            foreach (var label in new[] { name, word, value })
                row.AddChild(label);
            stats.AddChild(row);
            StatRow(row, id);
            _stats[id] = (row, word, value);
        }
        _actions = Column(0);
        _brief.AddChild(_actions);
    }

    public void ShowCountry(string id, string? regionId, WorldSnapshot snapshot)
    {
        var changedCountry = id != _countryId;
        _countryId = id;
        _regionId = regionId;
        var record = _data.Countries.Countries.First(c => c.Id == id);
        _name.Text = record.Name;
        _name.TooltipText = record.OfficialName;
        _name.MouseFilter = MouseFilterEnum.Stop;
        _status.Text = record.UnMember ? "" : "Не член ООН. " + record.StatusNote;
        _status.Visible = !record.UnMember;
        if (changedCountry)
        {
            _scroll.ScrollVertical = 0;
            FillFacts(record, snapshot);
            FillRegionList(id);
        }
        // Карточка всегда открывается короткой; пока она открыта, выбор другой страны не сбрасывает полное досье.
        var appearing = !Visible;
        if (appearing)
            Full = false;
        Visible = true;
        Refresh(snapshot);
        if (appearing)
            AnimateIn(new Vector2(1, 0.1f));
    }

    /// <summary>Обновить значения из нового снимка мира.</summary>
    public void Refresh(WorldSnapshot snapshot)
    {
        _snapshot = snapshot;
        if (_countryId == null || !snapshot.Countries.TryGetValue(_countryId, out var country))
            return;
        var isPlayer = snapshot.PlayerCountry == _countryId;
        var record = _data.Countries.Countries.First(c => c.Id == _countryId);
        var people = country.Stat("population") is { } population ? $", {Fmt.People(population.Value)} человек" : "";
        _headline.Text = $"Столица {record.Capital}{people}";
        // До начала игры главное в карточке — выбрать страну; потом сменить её можно в конце полного досье.
        _play.Visible = snapshot.PlayerCountry == null;
        ShowRegion(snapshot);
        if (Full)
            RefreshFull(country, isPlayer, snapshot);
        else
            RefreshBrief(country, isPlayer, snapshot);
    }

    void RefreshBrief(CountrySnapshot country, bool isPlayer, WorldSnapshot snapshot)
    {
        var partner = isPlayer ? null : snapshot.Diplomacy?.Partners.FirstOrDefault(p => p.Id == country.Id);
        var leader = country.Government is { } g ? $"{g.LeaderTitle} {g.Leader.Name}." : "";
        _big.Visible = partner != null || isPlayer;
        _summary.TooltipText = "";
        if (partner != null)
        {
            var level = _data.Interface.Dossier.RelationsLevel(partner.Relations);
            _big.Text = Fmt.Signed(partner.Relations, 0);
            _big.AddThemeColorOverride("font_color", ToneColor(level.Tone));
            _summaryText.Text = $"Отношения {level.Text}.\nДоля в нашей торговле {Fmt.Value("percent", partner.TradeShare * 100)}.";
            _summary.TooltipText = "Из чего сложились отношения:\n" + string.Join('\n', partner.Factors.Select(f => $"{f.Label}: {Fmt.Signed(f.Value, 0)}"));
        }
        else if (isPlayer && country.Stat("approval_pct") is { } approval)
        {
            var level = _data.Interface.Status.First(s => s.Indicator == "approval_pct").LevelOf(approval.Value);
            _big.Text = Fmt.Value("percent", approval.Value);
            _big.AddThemeColorOverride("font_color", ToneColor(level.Tone));
            _summaryText.Text = $"Одобрение власти: {level.Text}.\n{leader}";
            _summary.TooltipText = Explain.Stat(_data.Indicator("approval_pct"), approval);
        }
        else
            _summaryText.Text = $"{SystemName(country)}, {RegimeName(country).ToLowerInvariant()}.\n{leader}";

        foreach (var (id, (row, word, value)) in _stats)
        {
            var def = _data.Indicator(id);
            var stat = country.Stat(id);
            value.Text = stat == null ? "—" : Fmt.Value(StatusBar.ShortFormat(def), stat.Value, def.Unit);
            row.TooltipText = Explain.Stat(def, stat) + StatHint;
            var level = stat == null ? null : _data.Interface.Status.FirstOrDefault(s => s.Indicator == id)?.LevelOf(stat.Value);
            word.Text = level?.Text ?? (id == "gdp_per_capita_usd" ? IncomeName(country).ToLowerInvariant() : "");
            word.AddThemeColorOverride("font_color", level?.Tone switch { "bad" => UiTheme.Critical, "good" => UiTheme.Good, _ => UiTheme.TextMuted });
        }
        ShowActions(partner, isPlayer);
    }

    const string StatHint = "\n\nЩелчок — сравнить с другими странами.";

    /// <summary>Щелчок по строке показателя открывает его в «Статистике», если он там есть.</summary>
    bool StatRow(Control row, string stat)
    {
        if (!_data.Statistics.Groups.Any(g => g.Stats.Contains(stat)))
            return false;
        Kit.Clickable(row, () =>
        {
            if (_countryId != null)
                StatRequested?.Invoke(_countryId, stat);
        });
        return true;
    }

    static Color ToneColor(string tone) => tone switch { "bad" => UiTheme.Critical, "good" => UiTheme.Good, _ => UiTheme.TextPrimary };

    /// <summary>«Что можно сделать»: чужой стране — действия дипломатии, своей — главные экраны; до начала игры раздела нет.</summary>
    void ShowActions(PartnerSnapshot? partner, bool isPlayer)
    {
        _actions.Visible = partner != null || isPlayer;
        IReadOnlyList<DossierAction> actions = partner != null ? DossierText.Actions(_data, partner)
            : isPlayer ?
            [
                new("Правительство", "Министры: назначить и сменить", "Открыть", "open:government"),
                new("Партии и выборы", "Опросы, парламент, кампания", "Открыть", "open:politics"),
            ]
            : [];
        // Перерисовываем, только когда действия стали другими: иначе кнопка менялась бы под курсором каждый день.
        var key = _countryId + string.Join('|', actions);
        if (key == _actionsShown)
            return;
        _actionsShown = key;
        foreach (var child in _actions.GetChildren())
        {
            _actions.RemoveChild(child);
            child.QueueFree();
        }
        var head = new HBoxContainer();
        _actions.AddChild(head);
        var caption = UiTheme.Text("Что можно сделать", 18, UiTheme.SemiBold);
        caption.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        head.AddChild(caption);
        var all = Kit.Push("Все действия", () =>
        {
            if (_countryId != null)
                CountryLink.Requested?.Invoke(_countryId);
        });
        all.TooltipText = "То же меню открывает правая кнопка мыши по стране на карте";
        head.AddChild(all);
        foreach (var action in actions)
            _actions.AddChild(ActionRow(action));
    }

    Control ActionRow(DossierAction action)
    {
        var block = Column(0);
        block.AddChild(new HSeparator());
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        block.AddChild(row);
        var text = Column(2);
        row.AddChild(text);
        var name = Wrapped(action.Name, 17, UiTheme.TextPrimary);
        name.AddThemeFontOverride("font", UiTheme.SemiBold);
        text.AddChild(name);
        text.AddChild(Wrapped(action.Text, 15, UiTheme.TextMuted));
        var button = new Button
        {
            Text = action.Button, Disabled = !action.Enabled, FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(124, 42), SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        button.AddThemeFontSizeOverride("font_size", 16);
        var command = action.Command;
        button.Pressed += () =>
        {
            if (_countryId == null)
                return;
            if (command.StartsWith("open:", StringComparison.Ordinal))
                ScreenRequested?.Invoke(_countryId, command["open:".Length..]);
            else
                ActionChosen?.Invoke(_countryId, command);
        };
        row.AddChild(button);
        return block;
    }

    void ShowRegion(WorldSnapshot snapshot)
    {
        var region = _regionId is null ? null : _regions.GetValueOrDefault(_regionId);
        _regionBox.Visible = region != null;
        if (region == null)
            return;
        _regionTitle.Text = region.Name;
        var capital = string.IsNullOrEmpty(region.Capital) ? "" : $", главный город {region.Capital}";
        _regionLine.Text = $"{Fmt.People(region.Population)} жителей{capital}";
        _regionLine.TooltipText = RegionTooltip(region);
        var controller = snapshot.ControllerOf(region.Id, region.Country);
        var owner = snapshot.OwnerOf(region.Id, region.Country);
        var life = snapshot.RegionLife.GetValueOrDefault(region.Id);
        _regionLife.Visible = _regionButtons.Visible = life != null;
        _regionLife.Text = life == null ? "" : RegionText.Life(life);
        var sites = TroubleLines(snapshot, region.Id, controller).Concat(SiteLines(snapshot, region.Id, region.Country)).ToList();
        _regionSites.Text = string.Join('\n', sites);
        _regionSites.Visible = sites.Count > 0;
        _regionBuild.Visible = snapshot.PlayerCountry != null && owner == snapshot.PlayerCountry && controller == owner;
        _regionControl.Visible = controller != owner || owner != region.Country;
        if (controller != owner)
            _regionControl.Text = "Под контролем: " + _data.Countries.Countries.First(c => c.Id == controller).Name;
        else if (owner != region.Country)
            _regionControl.Text = "Передан по мирному договору: прежде — " + _data.Countries.Countries.First(c => c.Id == region.Country).Name;
    }

    /// <summary>Заводы и станции области по строкам: что стоит и что строится — у хозяина области, будь то игрок или ИИ.</summary>
    public static IReadOnlyList<string> SiteLines(WorldSnapshot snapshot, string region, string? home) =>
        home != null && snapshot.OwnerOf(region, home) is var owner && snapshot.Countries.GetValueOrDefault(owner)?.Infrastructure is { } infrastructure
            ? infrastructure.Projects.Where(p => p.Region == region).OrderByDescending(p => p.Done)
                .Select(p => p.Done ? $"{p.Name}: работает" : $"{p.Name}: готово {Fmt.Number(p.Progress(snapshot.Date) * 100, 0)}%, до {Fmt.Date(p.Ends)}").ToList()
            : [];

    /// <summary>Закрытие завода и протесты в регионе, коротко.</summary>
    static IEnumerable<string> TroubleLines(WorldSnapshot snapshot, string region, string controller) =>
        (snapshot.Regions?.Closures ?? []).Where(x => x.Region == region && x.Decision == null).Select(x => $"{TroubleText.Plant(x)}: хотят закрыть")
            .Concat((snapshot.Countries.GetValueOrDefault(controller)?.Politics?.Protests ?? []).Where(p => p.Regions.Contains(region))
                .Select(p => $"Протест: {p.StageName}{(p.Regions[0] == region ? ", начался здесь" : "")}"));

    /// <summary>
    /// Высота карточки: сколько нужно содержимому, но не больше места на экране — остальное прокручивается.
    /// Подписи с переносом узнают свою высоту только после раскладки, поэтому подгоняем каждый кадр, а не один раз.
    /// </summary>
    public override void _Process(double delta)
    {
        if (!Visible)
            return;
        var around = GetCombinedMinimumSize().Y - _scroll.GetCombinedMinimumSize().Y;
        var room = GetParentControl().Size.Y - Hud.Top - Hud.Bottom - around;
        var height = Mathf.Max(80, Mathf.Min(_scrollBody.GetParentControl().GetCombinedMinimumSize().Y, room));
        if (!Mathf.IsEqualApprox(height, _scroll.CustomMinimumSize.Y))
            _scroll.CustomMinimumSize = new Vector2(0, height);
    }

    static Label Wrapped(string text, int size, Color color)
    {
        var label = UiTheme.Text(text, size, null, color);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }
}
