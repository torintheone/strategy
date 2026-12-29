using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Экран «Правительство»: слева глава и парламент, в середине все министры — портрет, имя и одно слово о работе, справа —
/// выбранный человек подробно. В своей стране министра можно сменить: игра предлагает трёх кандидатов.
/// </summary>
public partial class GovernmentScreen : SheetScreen
{
    GameData _data = null!;
    Dictionary<string, PostRecord> _posts = null!;
    Dictionary<string, TraitRecord> _traits = null!;
    VBoxContainer _left = null!;
    readonly Dictionary<string, MinisterCard> _cards = new();
    VBoxContainer _detail = null!;
    Control _picker = null!;
    Label _pickerTitle = null!;
    HBoxContainer _pickerRow = null!;
    string? _countryId;
    /// <summary>Выбранный пост; null — глава.</summary>
    string? _post;
    string? _pickingPost;
    CountrySnapshot? _country;
    GovernmentSnapshot? _shown;
    bool _player;
    EntourageSnapshot? _entourage;
    IReadOnlyList<CharacterSnapshot>? _shownCandidates;

    public event Action<string, string>? CandidatesRequested;
    public event Action<string, string, int>? Appointed;
    /// <summary>Открыть ведомство министра: страна, пост.</summary>
    public event Action<string, string>? MinistryRequested;
    /// <summary>Открыть страницу партии: страна, партия.</summary>
    public event Action<string, string>? PartyRequested;

    /// <summary>Открыть экран «Окружение» на этом человеке.</summary>
    public event Action<int>? EntourageRequested;

    public string? CountryId => _countryId;

    public void Setup(GameData data)
    {
        _data = data;
        _posts = data.Government.Posts.ToDictionary(p => p.Id);
        _traits = data.Government.Traits.ToDictionary(t => t.Id);
        InitSheet(data, "government");
        var split = Split();
        split.AddChild(Kit.Scroll(290, 12, out _left));
        split.AddChild(new VSeparator());
        split.AddChild(Kit.Scroll(0, 8, out var middle));
        var grid = new GridContainer { Columns = 3, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 4);
        grid.AddThemeConstantOverride("v_separation", 8);
        middle.AddChild(grid);
        foreach (var post in data.Government.Posts)
        {
            var id = post.Id;
            var card = new MinisterCard(post.Short);
            card.Pressed += () => Select(id);
            grid.AddChild(card);
            _cards[id] = card;
        }
        split.AddChild(new VSeparator());
        split.AddChild(Kit.Scroll(360, 12, out _detail));
        _picker = BuildPicker();
        AddChild(_picker);
    }

    Control BuildPicker()
    {
        // Выбор замены: затемнение поверх экрана и панель с тремя кандидатами.
        var dim = new PanelContainer { Visible = false, MouseFilter = MouseFilterEnum.Stop };
        dim.AddThemeStyleboxOverride("panel", UiTheme.Box(UiTheme.Dim, null, 18, 0, 0));
        var center = new CenterContainer();
        dim.AddChild(center);
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", UiTheme.Box(UiTheme.Panel, UiTheme.PanelBorder, 18, 28, 22));
        center.AddChild(panel);
        var column = Kit.Column(14);
        panel.AddChild(column);
        _pickerTitle = Kit.Title("");
        column.AddChild(_pickerTitle);
        column.AddChild(UiTheme.Text("Прежний министр уйдёт в отставку, новый будет благодарен за назначение.", Kit.Body, null, UiTheme.TextSecondary));
        _pickerRow = Kit.Row(14);
        column.AddChild(_pickerRow);
        var cancel = Kit.Push("Оставить прежнего министра", ClosePicker);
        cancel.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        column.AddChild(cancel);
        return dim;
    }

    void ClosePicker()
    {
        _pickingPost = null;
        _picker.Visible = false;
    }

    public void ShowCountry(string countryId, WorldSnapshot snapshot)
    {
        if (_countryId != countryId)
        {
            ClosePicker();
            _post = null;
        }
        _shown = null;
        _countryId = countryId;
        Appear(() => Refresh(snapshot));
    }

    public void Refresh(WorldSnapshot snapshot)
    {
        if (_countryId == null || !snapshot.Countries.TryGetValue(_countryId, out var country) || country.Government is not { } g)
            return;
        var player = snapshot.PlayerCountry == _countryId;
        _entourage = player ? snapshot.Entourage : null;
        if (_pickingPost != null && g.Candidates.TryGetValue(_pickingPost, out var candidates) && !ReferenceEquals(candidates, _shownCandidates))
        {
            _shownCandidates = candidates;
            ShowPicker(country, _pickingPost, candidates);
        }
        if (ReferenceEquals(g, _shown) && player == _player)
            return;
        (_country, _shown, _player) = (country, g, player);
        var name = _data.Countries.Countries.First(c => c.Id == _countryId).ShortName;
        Info = player ? $"Министров: {g.Ministers.Count}, требуют внимания: {g.Ministers.Count(m => MinisterCard.Verdict(m.Person).Color == UiTheme.Critical)}"
            : $"{name}. Это не ваша страна, менять министров нельзя";
        foreach (var m in g.Ministers)
            if (_cards.TryGetValue(m.Post, out var card))
                card.Show(country.Id, country.System, m.Post, m.Person);
        Render();
    }

    /// <summary>Показать справа министра (null — главу).</summary>
    public void Select(string? post)
    {
        _post = post;
        Kit.Later(Render);
    }

    void Render()
    {
        if (_country is not { Government: { } g } country)
            return;
        foreach (var (id, card) in _cards)
            card.SetPressedNoSignal(id == _post);
        RenderLeft(country, g);
        RenderDetail(country, g);
    }

    void RenderLeft(CountrySnapshot country, GovernmentSnapshot g)
    {
        Kit.Clear(_left);
        var leader = Kit.ListRow(() => Select(null), _post == null, padV: 10);
        var row = Kit.Row(14);
        leader.Body.AddChild(row);
        var portrait = new Portrait { CustomMinimumSize = new Vector2(90, 118) };
        portrait.Show(country.Id, country.System, null, g.Leader);
        row.AddChild(portrait);
        var text = Kit.Column(0);
        text.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(text);
        text.AddChild(Kit.Wrapped(g.LeaderTitle, Kit.Note, UiTheme.TextMuted));
        text.AddChild(Kit.Wrapped(g.Leader.Name, 19, null, UiTheme.SemiBold));
        if (_player)
            text.AddChild(Kit.Line("это вы", Kit.Note, UiTheme.Accent));
        leader.PassMouse();
        _left.AddChild(leader);
        _left.AddChild(new HSeparator());

        var p = g.Parliament;
        _left.AddChild(Kit.Heading(p.Kind == "none" ? "Парламента нет" : p.Name));
        if (p.Seats > 0)
        {
            var chart = new ParliamentChart { CustomMinimumSize = new Vector2(280, 146) };
            chart.Show(p, country.Politics);
            chart.PartyPressed += party => PartyRequested?.Invoke(country.Id, party);
            _left.AddChild(chart);
            _left.AddChild(Kit.Wrapped($"У власти {Fmt.Number(p.Ruling, 0)} мест из {Fmt.Number(p.Seats, 0)}", 17, null, UiTheme.SemiBold));
        }
        _left.AddChild(Kit.Muted(p.Kind switch
        {
            "real" when p.Ruling * 2 > p.Seats => "Это большинство, но за непопулярный закон часть своих может не проголосовать.",
            "real" => "Большинства нет: закон пройдёт, только если его поддержит часть оппозиции.",
            "formal" => "Парламент одобряет почти всё, что предлагает власть.",
            _ => "Законы и бюджет вступают в силу указом, без голосования.",
        }));
    }

    void RenderDetail(CountrySnapshot country, GovernmentSnapshot g)
    {
        Kit.Clear(_detail);
        var post = _post != null ? _posts[_post] : null;
        var person = _post != null ? g.Minister(_post) : g.Leader;
        if (person == null)
            return;
        var top = Kit.Row(18);
        _detail.AddChild(top);
        var portrait = new Portrait { CustomMinimumSize = new Vector2(138, 180) };
        portrait.Show(country.Id, country.System, _post, person);
        top.AddChild(portrait);
        var head = Kit.Column(4);
        head.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        top.AddChild(head);
        head.AddChild(Kit.Wrapped(person.Name, 24, null, UiTheme.SerifBold));
        head.AddChild(Kit.Wrapped(post?.Name ?? g.LeaderTitle, Kit.Body, UiTheme.Accent));
        head.AddChild(Kit.Muted(Fmt.Age(person.Age) + (country.Politics?.Party(person.Party) == null ? PartyText(country, person) : "")));
        if (country.Politics?.Party(person.Party) is { } party)
            _detail.AddChild(PartyBadge.Link(party, () => PartyRequested?.Invoke(country.Id, party.Id)));

        var qualities = _post == null
            ? new[] { ("Компетентность", person.Competence, UiTheme.Accent), ("Популярность", person.Popularity, UiTheme.Good) }
            : Qualities(person);
        foreach (var (label, value, color) in qualities)
        {
            var meter = new Meter();
            meter.Show(label, value, color);
            _detail.AddChild(meter);
        }
        foreach (var t in person.Traits)
            if (_traits.TryGetValue(t, out var trait))
            {
                var row = Kit.Column(0);
                row.AddChild(Kit.Wrapped(trait.Name, 17, null, UiTheme.SemiBold));
                row.AddChild(Kit.Muted(trait.Description));
                _detail.AddChild(row);
            }
        _detail.AddChild(Kit.Muted($"На посту с {Fmt.Date(person.Since)}"));
        if (_post != null && _entourage?.Find(person.Id) is { } known)
            RenderTies(_entourage, known);
        if (_post is not { } id || _countryId is not { } country1)
            return;
        var buttons = Kit.Row(10);
        _detail.AddChild(buttons);
        if (_player)
            buttons.AddChild(Kit.Push("Сменить", () => ChooseReplacement(id), primary: true));
        var open = Kit.Push("Его ведомство", () => MinistryRequested?.Invoke(country1, id));
        open.Text = person.Female ? "Её ведомство" : "Его ведомство";
        open.CustomMinimumSize = new Vector2(0, 46);
        buttons.AddChild(open);
    }

    /// <summary>Чего министр хочет, с кем дружит и что будет, если его уволить.</summary>
    void RenderTies(EntourageSnapshot all, AssociateSnapshot known)
    {
        var id = known.Person.Id;
        _detail.AddChild(Kit.ActionRow(_data.Entourage.Goal(known.Goal).Name, EntourageText.Goal(_data, known), null, known.Goal == "top" ? UiTheme.Critical : null));
        foreach (var line in EntourageText.TieLines(all, id))
            _detail.AddChild(Kit.Wrapped(line.Text, Kit.Body, line.Friends ? UiTheme.Good : UiTheme.Critical));
        _detail.AddChild(Kit.Muted(EntourageText.IfFired(_data, all, known, _country?.Politics)));
        var open = Kit.Push("Отношения", () => EntourageRequested?.Invoke(id));
        open.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _detail.AddChild(open);
    }

    /// <summary>Открыть выбор замены на пост: игра подберёт кандидатов.</summary>
    public void ChooseReplacement(string post)
    {
        if (_countryId == null)
            return;
        Select(post);
        _pickingPost = post;
        _shownCandidates = null;
        Kit.SetLine(_pickerTitle, "Кого назначить: " + _posts[post].Name.ToLowerInvariant());
        Kit.Clear(_pickerRow);
        _pickerRow.AddChild(UiTheme.Text("Подбираем кандидатов…", Kit.Body, null, UiTheme.TextMuted));
        _picker.Visible = true;
        CandidatesRequested?.Invoke(_countryId, post);
    }

    void ShowPicker(CountrySnapshot country, string post, IReadOnlyList<CharacterSnapshot> candidates)
    {
        Kit.Clear(_pickerRow);
        for (var i = 0; i < candidates.Count; i++)
        {
            var index = i;
            var c = candidates[i];
            var card = new PanelContainer { CustomMinimumSize = new Vector2(330, 0) };
            card.AddThemeStyleboxOverride("panel", Kit.CardBox(18, 16));
            var column = Kit.Column(6);
            card.AddChild(column);
            var top = Kit.Row(14);
            column.AddChild(top);
            var portrait = new Portrait { CustomMinimumSize = new Vector2(108, 140) };
            portrait.Show(country.Id, country.System, post, c);
            top.AddChild(portrait);
            var head = Kit.Column(2);
            head.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            top.AddChild(head);
            head.AddChild(Kit.Wrapped(c.Name, 19, null, UiTheme.SemiBold));
            head.AddChild(Kit.Muted(Fmt.Age(c.Age) + PartyText(country, c)));
            foreach (var (label, value, color) in Qualities(c))
            {
                var meter = new Meter();
                meter.Show(label, value, color);
                column.AddChild(meter);
            }
            var traits = c.Traits.Where(_traits.ContainsKey).Select(t => _traits[t]).ToList();
            var line = Kit.Line(traits.Count == 0 ? "Без особых черт" : string.Join(", ", traits.Select(t => t.Name)), Kit.Body, UiTheme.TextSecondary);
            line.TooltipText = string.Join('\n', traits.Select(t => $"{t.Name}: {t.Description}"));
            column.AddChild(line);
            if (_entourage?.Find(c.Id) is { } known)
            {
                column.AddChild(Kit.Wrapped(_data.Entourage.Goal(known.Goal).Name, Kit.Body, known.Goal == "top" ? UiTheme.Critical : UiTheme.TextSecondary));
                foreach (var tie in EntourageText.TieLines(_entourage, c.Id))
                    column.AddChild(Kit.Wrapped(tie.Text, Kit.Note, tie.Friends ? UiTheme.Good : UiTheme.Critical));
            }
            column.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
            var appoint = Kit.Push("Назначить", () =>
            {
                if (_countryId != null)
                    Appointed?.Invoke(_countryId, post, index);
                ClosePicker();
            }, primary: true);
            appoint.SizeFlagsHorizontal = SizeFlags.Fill;
            column.AddChild(appoint);
            _pickerRow.AddChild(card);
        }
    }

    public static (string Label, double Value, Color Color)[] Qualities(CharacterSnapshot c) =>
    [
        ("Компетентность", c.Competence, UiTheme.Accent),
        ("Лояльность", c.Loyalty, UiTheme.Info),
        ("Честность", 100 - c.Corruption, UiTheme.Good),
    ];

    /// <summary>Партия персонажа («, Альянс «Опора»» или «, беспартийный»); пусто, если партий в стране нет.</summary>
    static string PartyText(CountrySnapshot country, CharacterSnapshot c) =>
        country.Politics is not { Parties.Count: > 0 } p ? ""
        : p.Party(c.Party) is { } party ? ", " + party.Name
        : c.Female ? ", беспартийная" : ", беспартийный";
}
