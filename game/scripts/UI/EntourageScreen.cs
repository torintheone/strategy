using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Entourage;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Экран «Окружение» (часть 15.1): слева карта отношений, справа — выбранный человек: чего хочет, с кем дружит, что будет, если его
/// уволить, и что с ним можно сделать. Работает только в своей стране.
/// </summary>
public partial class EntourageScreen : SheetScreen
{
    GameData _data = null!;
    EntourageWeb _web = null!;
    VBoxContainer _detail = null!;
    ScrollContainer _scroll = null!;
    HBoxContainer _split = null!;
    Label _nobody = null!;
    WorldSnapshot? _snapshot;
    int? _person;
    bool _swapping;
    string? _shown;

    public event Action<int>? PraiseChosen;
    public event Action<int, int>? ReconcileChosen;
    public event Action<string, string>? SwapChosen;
    public event Action<int>? PeaceChosen;
    public event Action<int>? RecallChosen;
    /// <summary>Открыть выбор замены министру: пост.</summary>
    public event Action<string>? ReplaceRequested;
    public event Action<string>? PartyRequested;
    public event Action<string>? RegionRequested;

    // Преемник и интриги (часть 15.2).
    public event Action<int>? HeirChosen;
    public event Action? HeirCancelled;
    public event Action? HeirTasked;
    public event Action? HandOverChosen;
    /// <summary>Открыть окно интриги: её номер.</summary>
    public event Action<int>? IntrigueRequested;

    public string? CountryId => _snapshot?.PlayerCountry;
    public int? Person => _person;
    /// <summary>Сколько людей на карте (для дымового теста).</summary>
    public int Shown => _web.Count;

    public void Setup(GameData data)
    {
        _data = data;
        InitSheet(data, "entourage");
        _nobody = Kit.Wrapped("Отношения видны только в вашей стране. Начните игру за страну, и здесь появятся ваши люди.", 17, UiTheme.TextSecondary);
        Page.AddChild(_nobody);
        _split = Split();
        var left = Kit.Column(6);
        left.SizeFlagsVertical = SizeFlags.ExpandFill;
        _split.AddChild(left);
        _web = new EntourageWeb();
        _web.Chosen += Select;
        left.AddChild(_web);
        var legend = Kit.Row(26);
        legend.Alignment = BoxContainer.AlignmentMode.Center;
        foreach (var (text, color) in new[] { ("дружат", UiTheme.Good), ("враждуют", UiTheme.Critical), ("метит на ваше место", UiTheme.Accent), ("преемник", UiTheme.Info) })
        {
            var item = new HBoxContainer();
            item.AddThemeConstantOverride("separation", 8);
            item.AddChild(new ColorRect { Color = color, CustomMinimumSize = text is not ("дружат" or "враждуют") ? new Vector2(14, 14) : new Vector2(26, 3), SizeFlagsVertical = SizeFlags.ShrinkCenter });
            item.AddChild(UiTheme.Text(text, Kit.Note, null, UiTheme.TextSecondary));
            legend.AddChild(item);
        }
        left.AddChild(legend);
        _split.AddChild(new VSeparator());
        _scroll = Kit.Scroll(450, 10, out _detail);
        _split.AddChild(_scroll);
    }

    public void Open(WorldSnapshot snapshot)
    {
        _shown = null;
        _swapping = false;
        Appear(() => Refresh(snapshot));
    }

    public void Select(int person)
    {
        _person = person;
        _swapping = false;
        _scroll.ScrollVertical = 0;
        Render();
    }

    /// <summary>Никто не выбран: справа — общая картина.</summary>
    public void ClearChoice()
    {
        _person = null;
        _swapping = false;
        Render();
    }

    /// <summary>Показать, с кем выбранного министра можно поменять постами.</summary>
    public void ChooseSwap()
    {
        _swapping = true;
        _scroll.ScrollVertical = 0;
        Render();
    }

    public void Refresh(WorldSnapshot snapshot)
    {
        _snapshot = snapshot;
        // Отношения меняются раз в месяц и от решений игрока; решение видно по составу, связям и запретам.
        if (Signature(snapshot) != _shown)
            Render();
    }

    static string Signature(WorldSnapshot s) => s.Entourage is not { } e ? $"{s.PlayerCountry}" : $"{s.Date:yyyy-MM}|{e.WhyNoSwap}|{e.Heir}|" +
        string.Join('|', e.Intrigues.Select(x => $"{x.Id}{x.Stage}{x.Strength:F0}{x.Proof:F0}{x.Options.Count}{string.Join(',', x.Known)}")) +
        string.Join('|', e.Ties.Select(t => $"{t.A}{t.B}{t.WhyNoReconcile}")) + string.Join('|', e.People.Select(p => $"{p.Person.Id}{p.Place}{p.Person.Loyalty:F0}{p.Grudge:F0}{p.WhyNoPraise}{p.WhyNoPeace}"));

    void Render()
    {
        if (_snapshot is not { } snapshot)
            return;
        _shown = Signature(snapshot);
        var all = snapshot.Entourage;
        (_split.Visible, _nobody.Visible) = (all != null, all == null);
        if (all == null)
        {
            Info = "";
            _nobody.Text = snapshot.PlayerCountry == null
                ? "Отношения видны только в вашей стране. Начните игру за страну, и здесь появятся ваши люди."
                : "Окружение соберётся в начале следующего месяца.";
            return;
        }
        var country = snapshot.Countries[all.Country];
        Info = EntourageText.Team(all.Team);
        if (_person is { } id && all.Find(id) is null or { Kind: "candidate" })
            (_person, _swapping) = (null, false);
        _web.Show(_data, country, all, _person);
        Kit.Clear(_detail);
        if (_person is { } chosen && all.Find(chosen) is { } person)
        {
            if (_swapping && person.Kind == "minister")
                RenderSwap(all, person);
            else
                RenderPerson(country, all, person);
        }
        else
            RenderOverview(country, all);
    }

    // --- Никто не выбран

    void RenderOverview(CountrySnapshot country, EntourageSnapshot all)
    {
        _detail.AddChild(Kit.Title("Ваши люди"));
        _detail.AddChild(Kit.Wrapped("Щёлкните по портрету, чтобы увидеть друзей, соперников и цели человека.", Kit.Body, UiTheme.TextSecondary));
        RenderIntrigues(all);
        RenderHeir(country, all);
        void Group(string title, string note, IEnumerable<AssociateSnapshot> people)
        {
            var list = people.ToList();
            if (list.Count == 0)
                return;
            _detail.AddChild(new HSeparator());
            _detail.AddChild(Kit.Heading(title));
            _detail.AddChild(Kit.Muted(note));
            foreach (var a in list)
                _detail.AddChild(PersonRow(country, a, EntourageText.Role(_data, a, country.Politics)));
        }
        Group("Ушли в оппозицию", "Помнят обиду и ругают вас. С ними можно помириться.", all.People.Where(p => p.Former != null));
        Group("Метят на ваше место", "Известны и честолюбивы. Уволить такого — нажить врага.", all.People.Where(p => p.Goal == "top" && p.Former == null && p.Kind != "candidate"));
        Group("Могут уйти сами", "Лояльность низкая. Похвалите их или замените.", all.People.Where(p => p.Kind == "minister" && p.Person.Loyalty < 35));
        var ministers = all.People.Where(p => p.Kind == "minister").Select(p => p.Person.Id).ToHashSet();
        var feuds = all.Ties.Where(t => !t.Friends && ministers.Contains(t.A) && ministers.Contains(t.B)).ToList();
        _detail.AddChild(new HSeparator());
        _detail.AddChild(Kit.Heading("Ссоры в правительстве"));
        _detail.AddChild(Kit.Muted(feuds.Count == 0 ? "Министры ладят друг с другом." : "Из-за ссор министры дольше готовят законы, а одобрение падает."));
        foreach (var tie in feuds)
            _detail.AddChild(Kit.ActionRow($"{Surname(all, tie.A)} и {Surname(all, tie.B)}", tie.Text, ReconcileButton(tie)));
    }

    /// <summary>Идущие интриги: одной строкой каждая, подробности и решения — в окне.</summary>
    void RenderIntrigues(EntourageSnapshot all)
    {
        if (all.Intrigues.Count == 0)
            return;
        _detail.AddChild(new HSeparator());
        _detail.AddChild(Kit.Heading("Интриги"));
        foreach (var x in all.Intrigues)
        {
            var id = x.Id;
            var plot = x.Kind == Intrigue.Plot;
            var note = plot ? x.Known.Count == 0 ? "Имена пока неизвестны" : $"Главный — {Surname(all, x.Known[0])}" : $"Решить до {Fmt.Date(x.Deadline!.Value)}";
            _detail.AddChild(Kit.ActionRow(_data.Entourage.Intrigue(x.Kind).Name, note, Kit.Push("Что делать", () => IntrigueRequested?.Invoke(id)), plot ? UiTheme.Critical : null));
            if (!plot)
                continue;
            foreach (var (label, value, color) in new[] { ("Сила заговора", x.Strength, UiTheme.Critical), ("Улики", x.Proof, UiTheme.Info) })
            {
                var meter = new Meter();
                meter.Show(label, value, color);
                _detail.AddChild(meter);
            }
        }
    }

    /// <summary>Преемник: кто он, насколько готов и что с ним можно сделать.</summary>
    void RenderHeir(CountrySnapshot country, EntourageSnapshot all)
    {
        _detail.AddChild(new HSeparator());
        _detail.AddChild(Kit.Heading("Преемник"));
        if (all.LastTerm is { } election)
            _detail.AddChild(Kit.Wrapped($"Это ваш последний срок: на выборах {Fmt.Date(election)} вас сменит преемник.", Kit.Body, UiTheme.Accent));
        if (all.Heir is not { } heir || all.Find(heir.Person) is not { } a)
        {
            _detail.AddChild(Kit.Muted("Никто не выбран. Если ваши сроки кончатся, партия выдвинет незнакомого человека. Откройте министра или губернатора и сделайте его преемником."));
            return;
        }
        _detail.AddChild(PersonRow(country, a, EntourageText.Role(_data, a, country.Politics)));
        HeirDetails(heir);
    }

    void HeirDetails(HeirSnapshot heir)
    {
        var b = _data.IntriguesBalance;
        var ready = new Meter();
        ready.Show("Готовность", heir.Ready, UiTheme.Good);
        _detail.AddChild(ready);
        _detail.AddChild(Kit.Muted($"Сейчас {EntourageText.Ready(heir.Ready)}. Если возглавит страну, начнёт с популярностью {Fmt.Number(heir.StartPopularity, 0)}."));
        if (heir.Rushing)
            _detail.AddChild(Kit.Wrapped("Популярнее вас и не хочет долго ждать. Может возглавить заговор.", Kit.Body, UiTheme.Critical));
        Action("Поручить важное дело", $"Справится с вероятностью {EntourageText.Percent(heir.TaskChance)}: готовность {Fmt.Signed(b.TaskReady, 0)}, популярность {Fmt.Signed(b.TaskPopularity, 0)}. "
            + $"Не справится: популярность {Fmt.Signed(b.TaskFailPopularity, 0)}, ваша {Fmt.Signed(b.TaskFailLeader, 0)}", "Поручить", heir.WhyNoTask, () => HeirTasked?.Invoke());
        Action("Передать власть", "Вы уходите, игра продолжается за преемника. Министры остаются", "Передать", heir.WhyNoHandOver, () => HandOverChosen?.Invoke());
        Action("Передумать", $"Лояльность {Fmt.Signed(b.HeirDropped, 0)}, и появится ещё один претендент на ваше место", "Отменить", heir.WhyNoCancel, () => HeirCancelled?.Invoke());
    }

    void Action(string title, string text, string button, string? why, Action pressed)
    {
        var push = Kit.Push(button, pressed, 130);
        push.Disabled = why != null;
        push.TooltipText = why ?? "";
        _detail.AddChild(Kit.ActionRow(title, why ?? text, push));
    }

    string Surname(EntourageSnapshot all, int id) => EntourageText.Surname(_data, all.Country, all.Find(id)!.Person.Name);

    /// <summary>Человек строкой: портрет, имя и пояснение; щелчок выбирает его.</summary>
    CardButton PersonRow(CountrySnapshot country, AssociateSnapshot a, string note, Color? color = null)
    {
        var id = a.Person.Id;
        var row = Kit.ListRow(() => Select(id), false);
        var line = Kit.Row(12);
        row.Body.AddChild(line);
        var portrait = new Portrait { CustomMinimumSize = new Vector2(36, 46), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        portrait.Show(country.Id, country.System, a.Kind == "minister" ? a.Place : "", a.Person);
        line.AddChild(portrait);
        var text = Kit.Column(0);
        text.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        line.AddChild(text);
        text.AddChild(Kit.Line(a.Person.Name, 17, null, UiTheme.Medium));
        text.AddChild(Kit.Line(note, Kit.Note, color ?? UiTheme.TextMuted));
        row.TooltipText = $"{a.Person.Name}: {note}";
        row.PassMouse();
        return row;
    }

    Button ReconcileButton(TieSnapshot tie)
    {
        var button = Kit.Push($"Помирить: {Fmt.Value("percent", tie.Chance * 100)}", () => ReconcileChosen?.Invoke(tie.A, tie.B));
        button.Disabled = tie.WhyNoReconcile != null;
        button.TooltipText = tie.WhyNoReconcile ?? "Шанс зависит от того, как верен вам менее лояльный. Не выйдет — оба будут недовольны.";
        return button;
    }

    // --- Выбранный человек

    void RenderPerson(CountrySnapshot country, EntourageSnapshot all, AssociateSnapshot a)
    {
        var p = a.Person;
        _detail.AddChild(Back("← Все люди", ClearChoice));
        var top = Kit.Row(18);
        _detail.AddChild(top);
        var portrait = new Portrait { CustomMinimumSize = new Vector2(96, 124) };
        portrait.Show(country.Id, country.System, a.Kind == "minister" ? a.Place : "", p);
        top.AddChild(portrait);
        var head = Kit.Column(4);
        head.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        top.AddChild(head);
        head.AddChild(Kit.Wrapped(p.Name, 24, null, UiTheme.SerifBold));
        head.AddChild(Kit.Wrapped(EntourageText.Role(_data, a, country.Politics), Kit.Body, UiTheme.Accent));
        head.AddChild(Kit.Muted(Fmt.Age(p.Age)));
        if (country.Politics?.Party(p.Party) is { } party && a.Kind != "party")
            _detail.AddChild(PartyBadge.Link(party, () => PartyRequested?.Invoke(party.Id)));

        var goal = _data.Entourage.Goal(a.Goal);
        _detail.AddChild(a.Former != null
            ? Kit.ActionRow("Ушёл в оппозицию".Replace("Ушёл", p.Female ? "Ушла" : "Ушёл"), $"Не может простить отставку: {EntourageText.Grudge(a.Grudge)}.", null, UiTheme.Critical)
            : Kit.ActionRow(goal.Name, EntourageText.Goal(_data, a), null, a.Goal == "top" ? UiTheme.Critical : null));

        var meters = new List<(string, double, Color)>();
        if (a.Former != null)
            meters.Add(("Обида", a.Grudge, UiTheme.Critical));
        else if (a.Kind is "minister" or "governor")
            meters.Add(("Лояльность", p.Loyalty, UiTheme.Info));
        meters.Add(("Амбиции", a.Ambition, UiTheme.Accent));
        meters.Add(("Популярность", p.Popularity, UiTheme.Good));
        meters.Add(("Компетентность", p.Competence, UiTheme.Accent));
        foreach (var (label, value, color) in meters)
        {
            var meter = new Meter();
            meter.Show(label, value, color);
            _detail.AddChild(meter);
        }

        RenderActions(country, all, a);

        var ties = all.TiesOf(p.Id).Where(x => x.Other.Kind != "candidate").OrderByDescending(x => x.Tie.Friends).ToList();
        _detail.AddChild(new HSeparator());
        _detail.AddChild(Kit.Heading(ties.Count == 0 ? "Ни друзей, ни соперников" : "Отношения"));
        foreach (var (other, tie) in ties)
        {
            var line = Kit.Row(8);
            line.AddChild(PersonRow(country, other, (tie.Friends ? "друг: " : "соперник: ") + tie.Text, tie.Friends ? UiTheme.Good : UiTheme.Critical));
            if (!tie.Friends && a.Kind is ("minister" or "governor") && other.Kind is ("minister" or "governor"))
                line.AddChild(ReconcileButton(tie));
            _detail.AddChild(line);
        }
    }

    void RenderActions(CountrySnapshot country, EntourageSnapshot all, AssociateSnapshot a)
    {
        var id = a.Person.Id;
        var b = _data.EntourageBalance;
        if (a.Former != null)
        {
            _detail.AddChild(new HSeparator());
            Action("Помириться", $"Обида {Fmt.Signed(-b.PeaceGrudge, 0)}, ваша популярность {Fmt.Signed(-b.PeacePopularity, 0)}", "Встретиться", a.WhyNoPeace, () => PeaceChosen?.Invoke(id));
            Action("Вернуть в правительство", "Займёт прежний пост, нынешний министр уйдёт", "Вернуть", a.WhyNoRecall, () => RecallChosen?.Invoke(id));
            return;
        }
        if (a.Kind is "minister" or "governor")
        {
            _detail.AddChild(new HSeparator());
            foreach (var x in all.Intrigues.Where(x => x.Known.Contains(id)))
            {
                var intrigue = x.Id;
                Action(x.Kind == Intrigue.Plot ? "Участвует в заговоре против вас" : _data.Entourage.Intrigue(x.Kind).Name, EntourageText.Plotter(x, id), "Что делать", null, () => IntrigueRequested?.Invoke(intrigue));
            }
            if (all.Heir is { } heir && heir.Person == id)
            {
                _detail.AddChild(Kit.Heading("Ваш преемник"));
                HeirDetails(heir);
            }
            else
                Action("Сделать преемником", $"Лояльность {Fmt.Signed(_data.IntriguesBalance.HeirLoyalty, 0)}. Те, кто метит на ваше место, обидятся: {Fmt.Signed(_data.IntriguesBalance.HeirEnvy, 0)}",
                    "Выбрать", a.WhyNoHeir, () => HeirChosen?.Invoke(id));
        }
        if (a.Kind == "governor")
        {
            var open = Kit.Push("Открыть регион", () => RegionRequested?.Invoke(a.Place));
            open.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            _detail.AddChild(open);
            return;
        }
        if (a.Kind == "party")
        {
            var open = Kit.Push("Открыть партию", () => PartyRequested?.Invoke(a.Place));
            open.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            _detail.AddChild(open);
            return;
        }
        _detail.AddChild(new HSeparator());
        var post = a.Place;
        Action("Похвалить при всех", $"Лояльность {Fmt.Signed(b.PraiseLoyalty, 0)}, популярность {Fmt.Signed(b.PraisePopularity, 0)}, соперники обидятся", "Похвалить", a.WhyNoPraise, () => PraiseChosen?.Invoke(id));
        Action("Перевести на другой пост", "Поменять местами с другим министром", "Выбрать", all.WhyNoSwap, ChooseSwap);
        Action("Уволить", EntourageText.IfFired(_data, all, a, country.Politics), "Заменить", null, () => ReplaceRequested?.Invoke(post));
    }

    static Button Back(string text, Action pressed)
    {
        var back = Kit.Push(text, pressed);
        back.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        return back;
    }

    // --- Перестановка

    void RenderSwap(EntourageSnapshot all, AssociateSnapshot a)
    {
        _detail.AddChild(Back("← Назад", () => Select(a.Person.Id)));
        _detail.AddChild(Kit.Title("С кем поменять местами"));
        _detail.AddChild(Kit.Wrapped($"{a.Person.Name}, {EntourageText.Role(_data, a, null).ToLowerInvariant()}. Рядом с каждым постом — как изменится лояльность обоих.", Kit.Body, UiTheme.TextSecondary));
        foreach (var other in all.People.Where(p => p.Kind == "minister" && p.Person.Id != a.Person.Id)
                     .OrderByDescending(p => EntourageActions.SwapLoyalty(_data, a.GoalPost, a.Place, p.Place)))
        {
            var mine = EntourageActions.SwapLoyalty(_data, a.GoalPost, a.Place, other.Place);
            var theirs = EntourageActions.SwapLoyalty(_data, other.GoalPost, other.Place, a.Place);
            var (from, to) = (a.Place, other.Place);
            var push = Kit.Push("Поменять", () =>
            {
                _swapping = false;
                SwapChosen?.Invoke(from, to);
            });
            _detail.AddChild(Kit.ActionRow(_data.Government.Posts.First(p => p.Id == to).Name,
                $"{Surname(all, a.Person.Id)} {Fmt.Signed(mine, 0)}, {Surname(all, other.Person.Id)} {Fmt.Signed(theirs, 0)}", push,
                mine > 0 ? UiTheme.Good : null));
        }
    }
}
