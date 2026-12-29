using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Statistics;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Экран «Персонажи»: правительство страны, лидеры партий и главы других стран. Слева — список, справа — досье
/// выбранного человека: должность и срок, партия, качества, черты и взгляды.
/// </summary>
public partial class CharactersScreen : SheetScreen
{
    static readonly string[] Lists = ["government", "parties", "world"];

    GameData _data = null!;
    Dictionary<string, CountryRecord> _countries = null!;
    Dictionary<string, TraitRecord> _traits = null!;
    TabRow _tabs = null!;
    LineEdit _search = null!;
    VBoxContainer _list = null!;
    ScrollContainer _listScroll = null!;
    VBoxContainer _detail = null!;
    WorldSnapshot? _snapshot;
    string? _countryId;
    string _tab = "government";
    int? _person;
    string? _shown;

    /// <summary>Открыть правительство страны (щелчок «Правительство страны» в досье главы другой страны).</summary>
    public event Action<string>? GovernmentRequested;
    /// <summary>Открыть страницу партии: страна, партия.</summary>
    public event Action<string, string>? PartyRequested;

    public string? CountryId => _countryId;
    public string Tab => _tab;
    /// <summary>Чьё досье открыто.</summary>
    public int? Person => _person;

    public void Setup(GameData data)
    {
        _data = data;
        _countries = data.Countries.Countries.ToDictionary(c => c.Id, StringComparer.Ordinal);
        _traits = data.Government.Traits.ToDictionary(t => t.Id, StringComparer.Ordinal);
        InitSheet(data, "characters");
        var split = Split();
        var left = Kit.Column(10);
        left.SizeFlagsHorizontal = SizeFlags.Fill;
        left.CustomMinimumSize = new Vector2(430, 0);
        split.AddChild(left);
        _tabs = new TabRow([("government", "Правительство"), ("parties", "Партии"), ("world", "Лидеры мира")], _tab, small: true);
        _tabs.Chosen += ShowTab;
        left.AddChild(_tabs);
        _search = new LineEdit { PlaceholderText = "Найти страну или имя", ClearButtonEnabled = true, Visible = false, CustomMinimumSize = new Vector2(0, 40) };
        _search.AddThemeFontSizeOverride("font_size", 16);
        _search.TextChanged += _ => Render();
        left.AddChild(_search);
        _listScroll = Kit.Scroll(430, 2, out _list);
        left.AddChild(_listScroll);
        split.AddChild(new VSeparator());
        split.AddChild(Kit.Scroll(0, 14, out _detail));
    }

    /// <summary>Открыть экран для страны; tab — government, parties или world.</summary>
    public void ShowCountry(string countryId, WorldSnapshot snapshot, string? tab = null)
    {
        if (countryId != _countryId)
        {
            _countryId = countryId;
            _person = null;
        }
        if (tab != null && Lists.Contains(tab))
            ShowTabQuiet(tab);
        _shown = null;
        _snapshot = snapshot;
        Appear(() => Refresh(snapshot));
    }

    /// <summary>Открыть досье человека; в каком он списке — экран находит сам.</summary>
    public void ShowPerson(string countryId, WorldSnapshot snapshot, int person)
    {
        var government = CharactersModel.Government(_data, snapshot, countryId).Any(r => r.Person.Id == person);
        ShowCountry(countryId, snapshot, government ? "government" : "parties");
        _person = person;
        _shown = null;
        Refresh(snapshot);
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
        _tabs.Active = _tab;
        var rows = Rows(snapshot);
        Info = (_countryId == snapshot.PlayerCountry || _tab == "world" ? "" : CountryLabel(_countryId) + ". ") + _tab switch
        {
            "government" => "Глава власти и министры",
            "parties" => rows.Count == 0
                ? "Партий в стране нет"
                : "Лидеры всех партий, от самой популярной",
            _ => "Главы всех стран, от самой мощной",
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
            case "parties":
                return CharactersModel.PartyLeaders(snapshot, _countryId!);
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
        Kit.Clear(_list);
        if (rows.Count == 0)
        {
            _list.AddChild(Kit.Wrapped(_tab == "world" ? "Никого не нашли." : "Здесь пока никого нет.", Kit.Body, UiTheme.TextMuted));
            return;
        }
        foreach (var r in rows)
        {
            var id = r.Person.Id;
            var row = Kit.ListRow(() =>
            {
                _person = id;
                Render();
            }, id == _person, 5);
            var line = Kit.Row(12);
            row.Body.AddChild(line);
            var portrait = new Portrait { CustomMinimumSize = new Vector2(48, 62), SizeFlagsVertical = SizeFlags.ShrinkCenter };
            portrait.Show(snapshot, r.Country, r.Person);
            line.AddChild(portrait);
            var text = Kit.Column(0);
            text.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            line.AddChild(text);
            text.AddChild(Kit.Line(r.Person.Name, 17, null, UiTheme.Medium));
            text.AddChild(Kit.Line(_tab == "world" ? $"{CountryLabel(r.Country)}, {r.Role.ToLowerInvariant()}" : r.Role, Kit.Note, UiTheme.TextMuted));
            if (_tab != "world" && r.Party is { } party)
                line.AddChild(new PartyBadge(party, 28));
            if (_tab == "parties" && r.Poll is { } poll)
                line.AddChild(Kit.Value(Fmt.Value("percent", poll * 100), null, 17));
            row.TooltipText = r.Person.Name;
            row.PassMouse();
            if (_tab == "world")
                CountryLink.Attach(row, r.Country);
            _list.AddChild(row);
        }
    }

    void RenderDetail(PersonRow? row, WorldSnapshot snapshot)
    {
        Kit.Clear(_detail);
        if (row == null)
            return;
        var p = row.Person;
        var top = Kit.Row(24);
        _detail.AddChild(top);
        var portrait = new Portrait { CustomMinimumSize = new Vector2(156, 204) };
        portrait.Show(snapshot, row.Country, p);
        top.AddChild(portrait);
        var head = Kit.Column(4);
        head.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        top.AddChild(head);
        head.AddChild(Kit.Title(p.Name));
        head.AddChild(Kit.Wrapped(row.Role + (row.Country != _countryId || _tab == "world" ? ", " + CountryLabel(row.Country) : ""), 17, UiTheme.Accent));
        var post = _tab == "parties" ? "во главе партии" : "на посту";
        head.AddChild(Kit.Wrapped($"{Fmt.Age(p.Age)}, {post} {CharactersModel.Tenure(p.Since, snapshot.Date)}", Kit.Body, UiTheme.TextSecondary));
        if (row.Party is { } party)
        {
            var home = row.Country;
            head.AddChild(PartyBadge.Link(party, () => PartyRequested?.Invoke(home, party.Id)));
        }
        else
            head.AddChild(Kit.Wrapped(snapshot.Countries[row.Country].Politics is { Parties.Count: > 0 } ? (p.Female ? "Беспартийная" : "Беспартийный") : "Партий в стране нет", Kit.Body, UiTheme.TextSecondary));
        if (_tab == "parties" && row.Poll is { } poll)
            head.AddChild(Kit.Wrapped($"В опросах {Fmt.Value("percent", poll * 100)}, мест в парламенте {row.Seats ?? 0}", Kit.Body, UiTheme.TextSecondary));
        if (_tab == "world")
        {
            var country = snapshot.Countries[row.Country];
            var parts = new List<string>();
            if (StatisticsModel.Value(country, "power_rank") is { } r)
                parts.Add($"{r:0}-е место по мощи");
            if (StatisticsModel.Value(country, "approval_pct") is { } a)
                parts.Add($"одобрение власти {Fmt.Value("percent", a)}");
            head.AddChild(Kit.Wrapped(string.Join(", ", parts), Kit.Body, UiTheme.TextSecondary));
            var cid = row.Country;
            var open = Kit.Push("Правительство страны", () => GovernmentRequested?.Invoke(cid));
            open.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            head.AddChild(open);
        }
        _detail.AddChild(new HSeparator());

        var columns = Kit.Row(44);
        _detail.AddChild(columns);
        var left = Kit.Column(6);
        columns.AddChild(left);
        left.AddChild(Kit.Heading("Качества"));
        foreach (var (label, value, color) in GovernmentScreen.Qualities(p).Append(("Популярность", p.Popularity, UiTheme.Palette.Series[2])))
        {
            var meter = new Meter();
            meter.Show(label, value, color);
            left.AddChild(meter);
        }
        foreach (var t in p.Traits)
            if (_traits.TryGetValue(t, out var trait))
                left.AddChild(Kit.ActionRow(trait.Name, trait.Description, null));

        var right = Kit.Column(6);
        columns.AddChild(right);
        right.AddChild(Kit.Heading("Взгляды"));
        var words = CharactersModel.ViewWords(p.Views);
        right.AddChild(Kit.Wrapped(words.Count == 0 ? "Умеренные по всем вопросам." : "Выступает " + string.Join(", ", words) + ".", Kit.Body, UiTheme.TextSecondary));
        var tone = row.Party != null ? UiTheme.Hex(row.Party.Color) : UiTheme.Accent;
        for (var a = 0; a < _data.Parties.Axes.Count && a < p.Views.Count; a++)
        {
            var scale = new AxisScale { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            scale.Show(_data.Parties.Axes[a], p.Views[a], tone);
            right.AddChild(scale);
        }
    }

    string CountryLabel(string id) => _countries.TryGetValue(id, out var c) ? c.Name : id;
}
