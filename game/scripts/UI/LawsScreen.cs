using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Government;
using Politeconomy.Sim.Laws;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Экран «Законы» — широкая панель снизу в три столбца: группы, законы группы, выбранный закон. У закона — варианты
/// в ряд, кто за и кто против, что изменится и прогноз голосования. Последняя строка групп — «В работе и решения»:
/// законопроекты и то, что с ними стало.
/// </summary>
public partial class LawsScreen : CardPanel
{
    /// <summary>Строка групп со списком законопроектов вместо законов.</summary>
    public const string Work = "work";
    /// <summary>Сдвиг отношения, при котором полоса доходит до края.</summary>
    const double MoodScale = 4;

    GameData _data = null!;
    Dictionary<string, PostRecord> _posts = null!;
    Label _title = null!;
    readonly Dictionary<string, (Button Button, Label Count)> _groups = new();
    ScrollContainer _listScroll = null!;
    VBoxContainer _list = null!;
    readonly Dictionary<string, Button> _rows = new();
    Label _lawTitle = null!;
    Label _lawMeta = null!;
    HBoxContainer _variants = null!;
    Label _lawText = null!;
    VBoxContainer _moods = null!;
    VBoxContainer _changes = null!;
    Label _verdict = null!;
    Button _propose = null!;
    Button _withdraw = null!;
    string? _countryId;
    EntourageSnapshot? _entourage;
    string _group = "";
    string _lawId = "";
    string? _variantId;
    CountrySnapshot? _shown;
    bool _shownPlayer;

    public event Action? Closed;
    public event Action<string>? ScreenRequested;
    public event Action<string, string, string>? Proposed;
    public event Action<string, string>? Withdrawn;

    public string? CountryId => _countryId;
    /// <summary>Открытая группа, выбранный закон и число строк в списке (для дымового теста).</summary>
    public (string Group, string Law, int Rows) State => (_group, _lawId, _list.GetChildCount());

    public void Setup(GameData data)
    {
        _data = data;
        _posts = data.Government.Posts.ToDictionary(p => p.Id);
        Hud.PlaceSheet(this, 700);
        MouseFilter = MouseFilterEnum.Stop;
        InitCard(padH: 32, padV: 22);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 18);
        Body.AddChild(column);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 28);
        column.AddChild(header);
        var tabs = TabRow.Section(data, "laws");
        tabs.Chosen += id => ScreenRequested?.Invoke(id);
        header.AddChild(tabs);
        _title = UiTheme.Text("", 18);
        _title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _title.ClipText = true;
        _title.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        header.AddChild(_title);
        var close = new IconButton("close") { TooltipText = "Закрыть (Esc)" };
        close.Pressed += () => Closed?.Invoke();
        header.AddChild(close);

        var split = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        split.AddThemeConstantOverride("separation", 14);
        column.AddChild(split);
        split.AddChild(BuildGroups());
        split.AddChild(new VSeparator());
        _listScroll = Scroll(298);
        _list = Column(3, _listScroll);
        split.AddChild(_listScroll);
        split.AddChild(new VSeparator());
        split.AddChild(BuildDetail());
        SelectLaw(data.Laws.Laws[0].Id);
    }

    static ScrollContainer Scroll(float width)
    {
        var scroll = Hud.SteadyScroll(width);
        scroll.SizeFlagsVertical = SizeFlags.ExpandFill;
        return scroll;
    }

    static VBoxContainer Column(int separation)
    {
        var box = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", separation);
        return box;
    }

    /// <summary>Столбец внутри прокрутки: справа — просвет до полосы.</summary>
    static VBoxContainer Column(int separation, ScrollContainer scroll)
    {
        var margin = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        margin.AddThemeConstantOverride("margin_right", 8);
        scroll.AddChild(margin);
        var column = Column(separation);
        margin.AddChild(column);
        return column;
    }

    Control BuildGroups()
    {
        var scroll = Scroll(300);
        var list = Column(3, scroll);
        foreach (var (id, name) in _data.Laws.Groups.Select(g => (g.Id, g.Name)).Append((Work, "В работе и решения")))
        {
            if (id == Work)
                list.AddChild(new HSeparator());
            var row = ListRow(padV: 6);
            var line = new HBoxContainer();
            row.Body.AddChild(line);
            var label = UiTheme.Text(name, 17);
            label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            line.AddChild(label);
            var count = UiTheme.Text(_data.Laws.Laws.Count(l => l.Group == id).ToString(), 15, UiTheme.Numbers, UiTheme.TextMuted);
            line.AddChild(count);
            row.PassMouse();
            row.Pressed += () => SelectGroup(id);
            list.AddChild(row);
            _groups[id] = (row, count);
        }
        return scroll;
    }

    Control BuildDetail()
    {
        var detail = Column(14);
        detail.SizeFlagsVertical = SizeFlags.ExpandFill;
        var scroll = Scroll(0);
        detail.AddChild(scroll);
        var column = Column(14, scroll);
        var titles = Column(2);
        column.AddChild(titles);
        _lawTitle = UiTheme.Text("", 27, UiTheme.SerifBold);
        titles.AddChild(_lawTitle);
        _lawMeta = Wrapped("", 15, UiTheme.TextMuted);
        titles.AddChild(_lawMeta);
        _variants = new HBoxContainer();
        _variants.AddThemeConstantOverride("separation", 10);
        column.AddChild(_variants);
        _lawText = Wrapped("", 17, UiTheme.TextPrimary);
        column.AddChild(_lawText);

        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", 40);
        column.AddChild(columns);
        columns.AddChild(Block("Кто за, кто против", 3, out _moods));
        columns.AddChild(Block("Что изменится", 2, out _changes));

        var bottom = new HBoxContainer();
        bottom.AddThemeConstantOverride("separation", 16);
        detail.AddChild(bottom);
        _verdict = Wrapped("", 17, UiTheme.TextPrimary);
        _verdict.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _verdict.VerticalAlignment = VerticalAlignment.Center;
        bottom.AddChild(_verdict);
        _withdraw = new Button { Text = "Отозвать", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 52) };
        _withdraw.AddThemeFontSizeOverride("font_size", 17);
        _withdraw.Pressed += () =>
        {
            if (_countryId != null)
                Withdrawn?.Invoke(_countryId, _lawId);
        };
        bottom.AddChild(_withdraw);
        _propose = new Button { Text = "Подготовить закон", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 52) };
        UiTheme.Primary(_propose, 12, 28, 8);
        _propose.AddThemeFontSizeOverride("font_size", 18);
        _propose.Pressed += () =>
        {
            if (_countryId != null && _variantId != null)
                Proposed?.Invoke(_countryId, _lawId, _variantId);
        };
        bottom.AddChild(_propose);
        return detail;
    }

    static VBoxContainer Block(string title, float ratio, out VBoxContainer content)
    {
        var block = Column(6);
        block.SizeFlagsStretchRatio = ratio;
        block.AddChild(UiTheme.Text(title, 18, UiTheme.SemiBold));
        content = Column(2);
        block.AddChild(content);
        return block;
    }

    /// <summary>Строка списка во всю ширину столбца: нажимается целиком, выбранная подсвечена.</summary>
    static CardButton ListRow(int padV)
    {
        var row = new CardButton { ToggleMode = true };
        row.Setup(padH: 14, padV: padV, radius: 10, flat: true);
        UiTheme.Row(row, 10);
        return row;
    }

    static Label Wrapped(string text, int size, Color color)
    {
        var label = UiTheme.Text(text, size, null, color);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }

    /// <summary>
    /// Перерисовать после щелчка: если убрать нажатую кнопку прямо в её обработчике, отпускание мыши дойдёт до карты
    /// и закроет экран.
    /// </summary>
    static void Later(Action action) => Callable.From(action).CallDeferred();

    static void Clear(Container box)
    {
        foreach (var child in box.GetChildren())
        {
            box.RemoveChild(child);
            child.QueueFree();
        }
    }

    public void ShowCountry(string countryId, WorldSnapshot snapshot)
    {
        if (_countryId != countryId)
            _variantId = null;
        _countryId = countryId;
        _shown = null;
        var appearing = !Visible;
        Visible = true;
        Refresh(snapshot);
        if (appearing)
            AnimateIn(new Vector2(0.5f, 1), 0.2f, 0.985f);
    }

    /// <summary>Открыть группу: в списке её законы (или законопроекты), выбран первый.</summary>
    public void SelectGroup(string group)
    {
        _group = group;
        if (group != Work)
        {
            _lawId = _data.Laws.Laws.First(l => l.Group == group).Id;
            _variantId = null;
        }
        else if (_shown?.Laws is { } laws && laws.Bills.Concat(laws.Finished.Reverse()).FirstOrDefault() is { } bill)
            (_lawId, _variantId) = (bill.Law, bill.Variant);
        _listScroll.ScrollVertical = 0;
        Render();
    }

    /// <summary>Открыть закон в его группе (и сразу нужный вариант): для ведомств, общества, подсказок и скриншотов.</summary>
    public void SelectLaw(string lawId, string? variant = null)
    {
        _group = _data.Law(lawId).Group;
        PickLaw(lawId, variant);
        if (_rows.TryGetValue(lawId, out var row))
            Callable.From(() =>
            {
                if (IsInstanceValid(row) && row.IsInsideTree())
                    _listScroll.EnsureControlVisible(row);
            }).CallDeferred();
    }

    void PickLaw(string lawId, string? variant = null)
    {
        _lawId = lawId;
        _variantId = variant;
        Render();
    }

    public void Refresh(WorldSnapshot snapshot)
    {
        if (_countryId == null || !snapshot.Countries.TryGetValue(_countryId, out var country))
            return;
        var player = snapshot.PlayerCountry == _countryId;
        _entourage = snapshot.Entourage;
        if (ReferenceEquals(country.Laws, _shown?.Laws) && ReferenceEquals(country.Government, _shown?.Government) && player == _shownPlayer)
            return;
        _shown = country;
        _shownPlayer = player;
        var count = Fmt.Plural(_data.Laws.Laws.Count, "закон", "закона", "законов");
        var parliament = country.Government?.Parliament;
        var seats = parliament is null or { Kind: "none" } ? "парламента нет, законы вводят указом"
            : player ? $"в парламенте у вас {parliament.Ruling} мест из {parliament.Seats}"
            : $"в парламенте у власти {parliament.Ruling} мест из {parliament.Seats}";
        _title.Text = player ? $"{count}, {seats}"
            : $"{_data.Countries.Countries.First(c => c.Id == _countryId).ShortName}: {count}, {seats}. Это не ваша страна, менять законы нельзя";
        _title.TooltipText = _title.Text;
        _title.MouseFilter = MouseFilterEnum.Stop;
        Render();
    }

    void Render()
    {
        foreach (var (id, (button, _)) in _groups)
            button.SetPressedNoSignal(id == _group);
        if (_shown is not { Laws: { } laws } country)
            return;
        _groups[Work].Count.Text = (laws.Bills.Count + laws.Finished.Count).ToString();
        RenderList(laws);
        RenderLaw(country, laws);
    }

    void RenderList(LawsSnapshot laws)
    {
        Clear(_list);
        _rows.Clear();
        if (_group != Work)
        {
            foreach (var law in _data.Laws.Laws.Where(l => l.Group == _group))
            {
                var changed = laws.Current[law.Id] != laws.Start[law.Id];
                var id = law.Id;
                AddRow(id, law.Name, LawText.RowNote(law, laws), LawText.InWork(law, laws) ? UiTheme.Accent : UiTheme.TextMuted,
                    changed ? "С начала игры закон изменён. Было: " + law.Variant(laws.Start[id]).Name.ToLowerInvariant() : "", id == _lawId, () => PickLaw(id));
            }
            return;
        }
        var bills = laws.Bills.Concat(laws.Finished.AsEnumerable().Reverse()).ToList();
        if (bills.Count == 0)
            _list.AddChild(Wrapped("Законопроектов пока нет. Выберите закон, его новый вариант и нажмите «Подготовить закон».", 16, UiTheme.TextMuted));
        foreach (var bill in bills)
        {
            var law = _data.Law(bill.Law);
            var color = bill.Stage switch { "passed" => UiTheme.Good, "rejected" => UiTheme.Critical, "drafting" => UiTheme.Accent, _ => UiTheme.TextMuted };
            AddRow(law.Id, law.Name, LawText.BillNote(law, bill), color, "", law.Id == _lawId && bill.Variant == _variantId, () => PickLaw(bill.Law, bill.Variant));
        }
    }

    void AddRow(string law, string name, string note, Color noteColor, string tooltip, bool selected, Action pick)
    {
        var row = ListRow(padV: 6);
        row.TooltipText = tooltip;
        var text = Column(0);
        row.Body.AddChild(text);
        var title = Wrapped(name, 17, UiTheme.TextPrimary);
        title.AddThemeFontOverride("font", UiTheme.Medium);
        text.AddChild(title);
        text.AddChild(Wrapped(note, 15, noteColor));
        row.PassMouse();
        row.SetPressedNoSignal(selected);
        row.Pressed += () => Later(pick);
        _list.AddChild(row);
        _rows.TryAdd(law, row);
    }

    void RenderLaw(CountrySnapshot country, LawsSnapshot laws)
    {
        var law = _data.Law(_lawId);
        var current = laws.Current[_lawId];
        var bill = laws.BillFor(_lawId);
        _variantId ??= bill?.Variant ?? current;
        var chosen = _variantId;
        var minister = country.Government?.Minister(law.Post);
        _lawTitle.Text = law.Name;
        _lawMeta.Text = $"Готовит {_posts[law.Post].Ministry.ToLowerInvariant()}." + (law.Constitutional ? " Конституционный закон: нужно две трети парламента." : "");
        _lawMeta.TooltipText = minister != null ? $"{minister.Name}, компетентность {Math.Round(minister.Competence)}. Чем она выше, тем быстрее готовят закон." : "";
        _lawMeta.MouseFilter = MouseFilterEnum.Stop;

        Clear(_variants);
        foreach (var v in law.Variants)
            _variants.AddChild(VariantCard(v, v.Id == chosen, v.Id == current ? "сейчас" : bill?.Variant == v.Id ? "готовится" : ""));
        _lawText.Text = law.Variant(chosen).Description;

        Clear(_moods);
        Clear(_changes);
        if (chosen == current)
        {
            _moods.AddChild(Wrapped("Закон действует сейчас. Выберите другой вариант, чтобы увидеть, кому он понравится.", 16, UiTheme.TextMuted));
            _changes.AddChild(Wrapped("Ничего.", 16, UiTheme.TextMuted));
        }
        else
        {
            var moods = LawText.AttitudeShifts(_data, law, current, chosen).Select((shift, k) => (Class: _data.Classes.Classes[k], Shift: shift))
                .Where(m => Math.Abs(m.Shift) > 1e-9).OrderByDescending(m => m.Shift).ToList();
            foreach (var (group, shift) in moods)
                _moods.AddChild(new MoodRow(group.Name, shift, MoodScale));
            if (moods.Count == 0)
                _moods.AddChild(Wrapped("Классы отнесутся равнодушно.", 16, UiTheme.TextMuted));
            if (PartiesText(country, law, current, chosen) is { Length: > 0 } parties)
                _moods.AddChild(Wrapped(parties, 15, UiTheme.TextMuted));
            _moods.AddChild(Wrapped(GroupsText(country.Politics?.Groups ?? [], law, current, chosen), 15, UiTheme.TextMuted));
            var lines = LawText.EffectLines(_data, law, current, chosen);
            foreach (var line in lines.DefaultIfEmpty("Сразу — ничего. Закон действует постепенно, как сказано в описании."))
                _changes.AddChild(Wrapped(line, 16, UiTheme.TextPrimary));
        }

        RenderVerdict(country, law, current, chosen, bill, minister);
        _propose.Visible = _shownPlayer;
        _propose.Disabled = bill != null || chosen == current;
        _propose.TooltipText = bill != null ? "По этому закону уже готовится проект" : chosen == current ? "Этот вариант уже действует" : "";
        _withdraw.Visible = _shownPlayer && bill != null;
    }

    void RenderVerdict(CountrySnapshot country, LawRecord law, string from, string to, BillSnapshot? bill, CharacterSnapshot? minister)
    {
        _verdict.TooltipText = "";
        _verdict.AddThemeColorOverride("font_color", UiTheme.TextPrimary);
        if (bill != null)
        {
            _verdict.Text = $"Готовится «{law.Variant(bill.Variant).Name.ToLowerInvariant()}», голосование {Fmt.Date(bill.Ready)}.";
            return;
        }
        if (from == to)
        {
            _verdict.Text = "";
            return;
        }
        var influence = country.Classes?.Select(c => c.Influence).ToArray() ?? [];
        var support = Legislation.Support(_data, law, from, to, influence);
        var vote = Forecast(country, law, from, to, support);
        var months = Legislation.DraftingMonths(_data.LawsBalance, law, minister?.Competence ?? 50, minister?.Traits.Contains("reformer") == true);
        // Друзья и соперники министра в правительстве ускоряют или тормозят работу.
        months = Math.Max(1, (int)Math.Round(months * DraftingFactor(law.Post)));
        _verdict.Text = LawText.Verdict(vote, months);
        if (vote is { Passed: false, Decree: false })
            _verdict.AddThemeColorOverride("font_color", UiTheme.Critical);
        _verdict.TooltipText = $"Одобрение в обществе: {Fmt.Value("percent", support * 100)}. Каждая фракция смотрит на своих избирателей, группы интересов сдвигают всех.";
        _verdict.MouseFilter = MouseFilterEnum.Stop;
    }

    /// <summary>Поправка к сроку подготовки закона от отношений министра с коллегами (только в своей стране).</summary>
    double DraftingFactor(string post) => _entourage is { } e && e.Country == _countryId ? e.Drafting.GetValueOrDefault(post, 1) : 1;

    /// <summary>Прогноз: каждая фракция смотрит на своих избирателей; блоки без партии — на общество в целом. Лоббисты сдвигают всех.</summary>
    VoteResult? Forecast(CountrySnapshot country, LawRecord law, string from, string to, double support)
    {
        if (country.Government?.Parliament is not { } p)
            return null;
        var lobby = InterestGroupsModel.Lobby(_data, (country.Politics?.Groups ?? []).Select(g => (g.Id, g.Influence)), law, from, to);
        var factions = p.Factions.Select(f => new FactionSupport(f.Party, f.Seats, f.Ruling,
            Math.Clamp((country.Politics?.Party(f.Party) is { } party ? Legislation.PartySupport(_data, law, from, to, party.Voters) : support) + lobby, 0, 1))).ToList();
        return ParliamentVote.Forecast(_data.GovernmentBalance.Parliament, p.Kind, p.Seats, p.Discipline, factions, law.Constitutional);
    }

    /// <summary>Какие партии за и какие против: каждая смотрит на своих избирателей.</summary>
    string PartiesText(CountrySnapshot country, LawRecord law, string from, string to)
    {
        var views = (country.Politics?.Parties ?? []).Where(p => p.Seats > 0)
            .Select(p => (p.Name, p.Seats, Support: Legislation.PartySupport(_data, law, from, to, p.Voters))).OrderByDescending(p => p.Seats).ToList();
        if (views.Count == 0)
            return "";
        var pro = views.Where(v => v.Support >= PartyProfile.For).Select(v => v.Name).ToList();
        var contra = views.Where(v => v.Support <= 1 - PartyProfile.For).Select(v => v.Name).ToList();
        if (pro.Count == 0 && contra.Count == 0)
            return "Партии колеблются: их избирателям закон почти безразличен.";
        return "Партии: " + string.Join("; ", new[] { pro.Count > 0 ? "за — " + string.Join(", ", pro) : "", contra.Count > 0 ? "против — " + string.Join(", ", contra) : "" }.Where(s => s.Length > 0)) + ".";
    }

    /// <summary>Какие группы интересов за, какие против (по силе отношения и влиянию).</summary>
    string GroupsText(IReadOnlyList<GroupSnapshot> groups, LawRecord law, string from, string to)
    {
        var stances = groups
            .Select(g => (Group: _data.InterestGroups.Groups.FirstOrDefault(r => r.Id == g.Id), g.Influence))
            .Where(x => x.Group != null)
            .Select(x => (x.Group!.Name, x.Influence, Stance: InterestGroupsModel.Stance(_data, x.Group, law, from, to)))
            .ToList();
        string Names(IEnumerable<(string Name, double Influence, double Stance)> list) =>
            string.Join(", ", list.OrderByDescending(x => x.Influence * Math.Abs(x.Stance)).Select(x => x.Name.ToLowerInvariant()));
        var pro = stances.Where(x => x.Stance >= 0.5).ToList();
        var contra = stances.Where(x => x.Stance <= -0.5).ToList();
        if (pro.Count == 0 && contra.Count == 0)
            return "Группам интересов закон безразличен.";
        var parts = new List<string>();
        if (pro.Count > 0)
            parts.Add("за — " + Names(pro));
        if (contra.Count > 0)
            parts.Add("против — " + Names(contra));
        return "Группы интересов: " + string.Join("; ", parts) + ".";
    }

    Control VariantCard(LawVariantRecord v, bool selected, string note)
    {
        var card = new CardButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, TooltipText = v.Description };
        card.Setup(padH: 10, padV: 8, radius: 12, flat: true);
        card.Floor = new Vector2(0, 74);
        foreach (var (state, bg) in new[] { ("normal", UiTheme.ButtonBg), ("hover", UiTheme.ButtonHover), ("pressed", UiTheme.ButtonHover) })
        {
            var box = UiTheme.Box(bg, selected ? UiTheme.Accent : null, 12, 0, 0);
            if (selected)
                box.SetBorderWidthAll(3);
            card.AddThemeStyleboxOverride(state, box);
        }
        var column = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        column.AddThemeConstantOverride("separation", 0);
        card.Body.AddChild(column);
        var name = Wrapped(v.Name, 17, UiTheme.TextPrimary);
        name.AddThemeFontOverride("font", UiTheme.SemiBold);
        name.HorizontalAlignment = HorizontalAlignment.Center;
        column.AddChild(name);
        if (note.Length > 0)
        {
            var label = UiTheme.Text(note, 15, null, UiTheme.TextMuted);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            column.AddChild(label);
        }
        card.PassMouse();
        var id = v.Id;
        card.Pressed += () =>
        {
            _variantId = id;
            Later(Render);
        };
        return card;
    }
}
