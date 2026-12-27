using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Diplomacy;
using Politeconomy.Sim.Economy.Systems;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Экран «Дипломатия» (страна игрока), пять вкладок. «Страны»: слева — все страны с отношениями или долей в нашей
/// торговле, справа — выбранная на страницах: отношения и действия, договоры, санкции, резолюции Совета Наций с прогнозом
/// голосования, война. «Блоки»: слева торговые и военные блоки, справа выбранный — вступить или выйти. «Совет Наций»: Совет безопасности,
/// санкции Совета, последние резолюции. «Валютный совет»: кредит и программа. «Войны»: идущие войны, перемирия и условия мира.
/// </summary>
public partial class DiplomacyScreen : SheetScreen
{
    static Color Good => UiTheme.Good;
    static readonly string[] Pages = ["countries", "blocs", "council", "fund", "wars"];

    GameData _data = null!;
    HBoxContainer _split = null!;
    ScrollContainer _wide = null!;
    VBoxContainer _wideContent = null!;
    LineEdit _search = null!;
    TabRow _sort = null!;
    ScrollContainer _listScroll = null!;
    VBoxContainer _list = null!;
    Label _name = null!;
    Label _relations = null!;
    TabRow _sections = null!;
    ScrollContainer _detailScroll = null!;
    VBoxContainer _detail = null!;
    /// <summary>Куда сейчас добавляются разделы и действия.</summary>
    VBoxContainer _target = null!;
    string? _bloc;
    string? _partner;
    string _tab = "countries";
    bool _byTrade;
    string? _shown;
    DiplomacySnapshot? _snapshot;
    IReadOnlyDictionary<string, CountrySnapshot> _world = new Dictionary<string, CountrySnapshot>();
    WarsSnapshot _wars = WarsSnapshot.Empty;
    Dictionary<string, string>? _regionNames;

    /// <summary>Условия мира, которые игрок собирает для каждого противника (до отправки).</summary>
    sealed class PeaceDraft
    {
        public readonly HashSet<string> Regions = new(StringComparer.Ordinal);
        public double Reparations;
        public bool Trade;
        public bool Neutrality;
    }

    readonly Dictionary<string, PeaceDraft> _drafts = new(StringComparer.Ordinal);

    /// <summary>
    /// Действие: цель (партнёр или блок) и что сделать: visit, aid, expel, propose:тип, cancel:тип, sanction:уровень,
    /// lift, resolution:вид, join, leave, loan.
    /// </summary>
    public event Action<string, string>? ActionChosen;

    public void Setup(GameData data)
    {
        _data = data;
        InitSheet(new TabRow([("countries", "Страны"), ("blocs", "Блоки"), ("council", data.Diplomacy.Council.Name), ("fund", data.Diplomacy.Fund.Name), ("wars", "Войны")], _tab));
        Tabs.Chosen += ShowTab;
        _split = Split();
        var left = Kit.Column(10);
        left.SizeFlagsHorizontal = SizeFlags.Fill;
        left.CustomMinimumSize = new Vector2(360, 0);
        _split.AddChild(left);
        _search = new LineEdit { PlaceholderText = "Найти страну", ClearButtonEnabled = true, CustomMinimumSize = new Vector2(0, 40) };
        _search.AddThemeFontSizeOverride("font_size", Kit.Body);
        _search.TextChanged += _ => Render();
        left.AddChild(_search);
        _sort = new TabRow([("relations", "По отношениям"), ("trade", "По торговле")], "relations", small: true);
        _sort.Chosen += id =>
        {
            _byTrade = id == "trade";
            _listScroll.ScrollVertical = 0;
            Render();
        };
        left.AddChild(_sort);
        _listScroll = Kit.Scroll(360, 1, out _list);
        left.AddChild(_listScroll);
        _split.AddChild(new VSeparator());

        var right = Kit.Column(12);
        _split.AddChild(right);
        var head = Kit.Row(16);
        right.AddChild(head);
        _name = Kit.Title("");
        head.AddChild(_name);
        _relations = Kit.Value("", null, 20);
        head.AddChild(_relations);
        _sections = new TabRow([("relations", "Отношения"), ("treaties", "Договоры"), ("sanctions", "Санкции"), ("council", "Резолюции"), ("war", "Война")], "relations", small: true);
        _sections.Chosen += id => ShowSection(id);
        right.AddChild(_sections);
        _detailScroll = Kit.Scroll(0, 14, out _detail);
        right.AddChild(_detailScroll);

        _wide = Kit.Scroll(0, 14, out _wideContent);
        _wide.Visible = false;
        Page.AddChild(_wide);
        _target = _detail;
    }

    /// <summary>Открыть страницу о стране: relations, treaties, sanctions, council, war.</summary>
    public void ShowSection(string section)
    {
        _sections.Active = section;
        _detailScroll.ScrollVertical = 0;
        Render();
    }

    /// <summary>Открыть экран; partner — страна, которую показать сразу (например, выбранная на карте).</summary>
    public void Open(WorldSnapshot snapshot, string? partner, string? tab = null)
    {
        if (partner != null && partner != snapshot.PlayerCountry)
            _partner = partner;
        if (tab != null && Pages.Contains(tab))
            _tab = tab;
        else if (partner != null)
            _tab = "countries";
        _shown = null;
        Appear(() => Refresh(snapshot));
    }

    void ShowTab(string tab)
    {
        _tab = tab;
        _listScroll.ScrollVertical = _wide.ScrollVertical = 0;
        Render();
    }

    public void Refresh(WorldSnapshot snapshot)
    {
        if (snapshot.Diplomacy is not { } diplomacy)
            return;
        // Перерисовываем, когда что-то изменилось: месяц, вкладка, выбранная страна, отношения, договоры и санкции
        // с любым партнёром, блоки, Совет Наций, Валютный совет.
        var selected = diplomacy.Partners.FirstOrDefault(p => p.Id == _partner);
        var state = new HashCode();
        foreach (var p in diplomacy.Partners)
        {
            state.Add(Math.Round(p.Relations, 1));
            state.Add(p.Treaties.Count);
            state.Add(p.CanVisit);
            state.Add(p.OurSanction);
            state.Add(p.TheirSanction);
        }
        foreach (var b in diplomacy.Blocs)
        {
            state.Add(b.Member);
            state.Add(b.Accepts);
            state.Add(b.Members.Count);
        }
        state.Add(diplomacy.Council.Resolutions.Count);
        state.Add(diplomacy.Council.Resolutions.FirstOrDefault()?.Date);
        state.Add(diplomacy.Council.NextProposal);
        state.Add(diplomacy.Council.Sanctioned.Count);
        state.Add(diplomacy.Fund.Program?.Status);
        state.Add(diplomacy.Fund.Offer.Accepts);
        foreach (var war in snapshot.Wars.Active)
        {
            state.Add(war.Id);
            state.Add(war.Offer);
            state.Add(war.News.Count > 0 ? war.News[0].Text : null);
            foreach (var (region, progress) in war.Front)
            {
                state.Add(region);
                state.Add(Math.Round(progress / 5));
            }
        }
        state.Add(snapshot.Wars.Ceasefires.Count);
        state.Add(snapshot.Wars.Treaties.Count);
        foreach (var p in snapshot.Wars.Peace)
        {
            state.Add(p.Partner);
            state.Add(Math.Round(p.Score));
            state.Add(p.Regions.Count);
            state.Add(p.Offer);
            state.Add(p.Willing);
        }
        var signature = $"{snapshot.Date:yyyy-MM}|{_tab}|{_partner}|{_byTrade}|{selected?.Relations:F2}|{string.Join(",", selected?.Treaties ?? [])}|{state.ToHashCode()}";
        if (signature == _shown)
            return;
        _shown = signature;
        _snapshot = diplomacy;
        _world = snapshot.Countries;
        _wars = snapshot.Wars;
        Render();
    }

    void Render()
    {
        if (_snapshot is not { } diplomacy)
            return;
        var friends = diplomacy.Partners.Count(p => p.Relations > 30);
        var enemies = diplomacy.Partners.Count(p => p.Relations < -30);
        var power = _world.GetValueOrDefault(diplomacy.Country)?.Stat("power_rank") is { } rank ? $", мы {rank.Value:0}-е в мире по мощи" : "";
        Info = $"Друзей {friends}, недругов {enemies}{power}";
        Tabs.Active = _tab;
        _split.Visible = _tab is "countries" or "blocs";
        _wide.Visible = !_split.Visible;
        _search.Visible = _sort.Visible = _sections.Visible = _tab == "countries";
        Kit.Clear(_split.Visible ? _detail : _wideContent);
        _target = _split.Visible ? _detail : _wideContent;
        switch (_tab)
        {
            case "countries":
                _partner ??= diplomacy.Partners.MaxBy(p => p.TradeShare)?.Id;
                _sort.Active = _byTrade ? "trade" : "relations";
                RenderList(diplomacy);
                RenderDetail(diplomacy);
                break;
            case "blocs":
                RenderBlocs(diplomacy);
                break;
            case "council":
                RenderCouncil(diplomacy);
                break;
            case "fund":
                RenderFund(diplomacy);
                break;
            case "wars":
                RenderWars(diplomacy);
                break;
        }
    }

    void RenderList(DiplomacySnapshot diplomacy)
    {
        Kit.Clear(_list);
        var query = _search.Text.Trim();
        var ordered = _byTrade ? diplomacy.Partners.OrderByDescending(p => p.TradeShare) : diplomacy.Partners.OrderByDescending(p => p.Relations);
        foreach (var p in ordered.Where(p => query.Length == 0 || CountryName(p.Id).Contains(query, StringComparison.OrdinalIgnoreCase)))
        {
            var id = p.Id;
            var sanctions = p.OurSanction != null || p.TheirSanction != null;
            var row = Kit.ListRow(CountryName(id), () =>
            {
                _partner = id;
                Render();
            }, id == _partner, _byTrade ? Fmt.Value("percent", p.TradeShare * 100) : Fmt.Signed(p.Relations, 0), _byTrade ? UiTheme.TextSecondary : Tone(p.Relations),
                color: sanctions ? UiTheme.Critical : null);
            row.TooltipText = CountryName(id) + (sanctions ? "\nМежду нами санкции" : "");
            _list.AddChild(CountryLink.Attach(row, id));
        }
        if (_list.GetChildCount() == 0)
            _list.AddChild(Kit.Wrapped("Никого не нашли.", Kit.Body, UiTheme.TextMuted));
    }

    void RenderDetail(DiplomacySnapshot diplomacy)
    {
        if (diplomacy.Partners.FirstOrDefault(p => p.Id == _partner) is not { } p)
            return;
        Kit.SetLine(_name, CountryName(p.Id));
        _relations.Text = $"{Fmt.Signed(p.Relations, 0)}, {_data.Interface.Dossier.RelationsLevel(p.Relations).Text}";
        _relations.AddThemeColorOverride("font_color", Tone(p.Relations));
        _sections.SetVisible("war", p.War != null);
        if (!_sections.Has(_sections.Active))
            _sections.Active = "relations";
        switch (_sections.Active)
        {
            case "relations":
                RenderRelations(diplomacy, p);
                break;
            case "treaties":
                foreach (var t in _data.Diplomacy.Treaties.OrderByDescending(t => p.Treaties.Contains(t.Id)))
                    if (p.Treaties.Contains(t.Id))
                        Action(t.Name + ": действует", t.Description, "Расторгнуть", null, "cancel:" + t.Id, active: true);
                    else
                    {
                        var (accepts, reason) = p.Offers.TryGetValue(t.Id, out var offer) ? offer : (false, "Не согласятся.");
                        Action(t.Name, t.Description, accepts ? "Предложить" : null, reason, "propose:" + t.Id);
                    }
                break;
            case "sanctions":
                RenderSanctions(p);
                break;
            case "council":
                RenderResolutions(diplomacy, p);
                break;
            case "war":
                RenderWarOption(diplomacy, p);
                break;
        }
    }

    /// <summary>Главное о стране, что можно сделать сейчас и из чего сложились отношения.</summary>
    void RenderRelations(DiplomacySnapshot diplomacy, PartnerSnapshot p)
    {
        var partner = _world.GetValueOrDefault(p.Id);
        var facts = Kit.Row(28);
        _detail.AddChild(facts);
        facts.AddChild(Kit.Fact("Доля в нашей торговле", Fmt.Value("percent", p.TradeShare * 100)));
        if (partner?.Stat("power_rank") is { } rank)
            facts.AddChild(Kit.Fact("Мощь", $"{rank.Value:0}-е место", "в мире"));
        facts.AddChild(Kit.Fact("Договоров с нами", p.Treaties.Count.ToString()));
        var common = _data.Diplomacy.Blocs.Where(b => partner?.Blocs?.Contains(b.Id) == true
                                                       && _world.GetValueOrDefault(diplomacy.Country)?.Blocs?.Contains(b.Id) == true).Select(b => b.Name).ToList();
        if (common.Count > 0)
            facts.AddChild(Kit.Fact("Вместе в блоках", string.Join(", ", common)));
        _detail.AddChild(new HSeparator());

        var columns = Kit.Row(44);
        _detail.AddChild(columns);
        var actions = Kit.Column(14, 3);
        columns.AddChild(actions);
        actions.AddChild(Kit.Heading("Что можно сделать"));
        _target = actions;
        var b = _data.DiplomacyBalance;
        Action("Визит главы", $"Отношения +{b.VisitRelations:0}. Не чаще раза в {b.VisitMonths} месяцев; визит к недругу критикуют дома.",
            p.CanVisit ? "Поехать" : null, "Вы недавно там были", "visit");
        Action("Помощь", $"Подарить {Fmt.Number(b.AidShare, 2)}% нашего ВВП: чем заметнее это для них, тем теплее отношения.", "Помочь", null, "aid");
        Action("Выслать дипломатов", $"Сигнал недовольства: отношения −{b.ExpelRelations:0}.", "Выслать", null, "expel", critical: true);
        _target = _detail;

        var factors = Kit.Column(4, 2);
        columns.AddChild(factors);
        factors.AddChild(Kit.Heading("Из чего отношения"));
        foreach (var f in p.Factors)
            factors.AddChild(new MoodRow(f.Label, f.Value, 40, "События забываются за несколько лет, остальное держится, пока не изменится причина.", 190));
        if (p.Factors.Count == 0)
            factors.AddChild(Kit.Wrapped("Нас почти ничего не связывает.", Kit.Body, UiTheme.TextMuted));
    }

    void RenderSanctions(PartnerSnapshot p)
    {
        var b = _data.DiplomacyBalance;
        var ours = p.OurSanction is { } our ? $"Наши санкции: {DiplomacyModel.SanctionName(our)}." : "Наших санкций нет.";
        var theirs = p.TheirSanction is { } their ? $" Их санкции против нас: {DiplomacyModel.SanctionName(their)}." : " Их санкций против нас нет.";
        _detail.AddChild(Kit.Wrapped(ours + theirs, 17, p.TheirSanction != null ? UiTheme.Critical : null));
        if (p.OurSanction != null)
            Action("Снять санкции", "Торговля восстановится; ответные санкции они снимут.", "Снять", null, "lift", active: true);
        if (p.OurSanction != "partial")
            Action("Частичные санкции", $"Торговля между нами × {Fmt.Number(1 - b.SanctionPartial, 1)}, им дороже занимать, отношения −{b.SanctionRelations / 2:0}. " +
                                        "Скорее всего, они ответят тем же.", "Ввести", null, "sanction:partial");
        if (p.OurSanction != "full")
            Action("Жёсткие санкции", $"Торговля между нами × {Fmt.Number(1 - b.SanctionFull, 1)}, им труднее занимать и расти, отношения −{b.SanctionRelations:0}.",
                "Ввести", null, "sanction:full", critical: true);
    }

    void RenderResolutions(DiplomacySnapshot diplomacy, PartnerSnapshot p)
    {
        foreach (var r in _data.Diplomacy.Council.Resolutions)
        {
            var (allowed, why) = p.Resolutions?.GetValueOrDefault(r.Id) ?? (false, "Нельзя.");
            var text = r.Description;
            if (allowed)
            {
                var vote = CouncilVoting.Count(diplomacy.Council.Votes, _data.DiplomacyBalance, r, diplomacy.Country, p.Id);
                text += $" {(vote.Passed ? "Скорее всего, пройдёт" : "Скорее всего, не пройдёт")}: за {vote.Yes}, против {vote.No}, воздержатся {vote.Abstain}" +
                        (vote.Vetoes.Count > 0 ? $"; вето — {string.Join(", ", vote.Vetoes.Select(CountryName))}" : "") +
                        $". Голосует {(r.Chamber == "security" ? "Совет безопасности" : "Общее собрание")}.";
            }
            Action(r.Name, text, allowed ? "Вынести" : null, why, "resolution:" + r.Id);
        }
    }

    void RenderBlocs(DiplomacySnapshot diplomacy)
    {
        var b = _data.DiplomacyBalance;
        var blocs = _data.Diplomacy.Blocs.Select(x => (Record: x, State: diplomacy.Blocs.FirstOrDefault(s => s.Id == x.Id))).Where(x => x.State != null).ToList();
        if (blocs.Count == 0)
            return;
        if (blocs.All(x => x.Record.Id != _bloc))
            _bloc = (blocs.Any(x => x.State!.Member) ? blocs.First(x => x.State!.Member) : blocs[0]).Record.Id;
        Kit.Clear(_list);
        foreach (var military in new[] { true, false })
        {
            if (_list.GetChildCount() > 0)
                _list.AddChild(new HSeparator());
            var caption = Kit.Row(0);
            caption.AddChild(new Control { CustomMinimumSize = new Vector2(12, 0) });
            caption.AddChild(Kit.Line(military ? "Военные" : "Торговые", Kit.Note, UiTheme.TextMuted));
            _list.AddChild(caption);
            foreach (var (record, state) in blocs.Where(x => x.Record.Military == military))
                _list.AddChild(Kit.ListRow(record.Name, () =>
                {
                    _bloc = record.Id;
                    _detailScroll.ScrollVertical = 0;
                    Render();
                }, record.Id == _bloc, state!.Member ? "мы в блоке" : "", Good, record.Color));
        }

        var (bloc, chosen) = blocs.First(x => x.Record.Id == _bloc);
        Kit.SetLine(_name, bloc.Name);
        _relations.Text = Fmt.Plural(chosen!.Members.Count, "страна", "страны", "стран");
        _relations.AddThemeColorOverride("font_color", UiTheme.TextSecondary);
        _detail.AddChild(Kit.Wrapped(bloc.Description, 17));
        if (chosen.Member)
            Action("Мы в блоке", $"Выход испортит отношения с каждым членом на {b.LeaveRelations:0}.", "Выйти", null, "leave", critical: true, active: true, target: bloc.Id);
        else
            Action(chosen.Accepts ? "Нас готовы принять" : "Нас не примут", chosen.Reason, chosen.Accepts ? "Вступить" : null, null, "join", target: bloc.Id);
        Section("Члены");
        _detail.AddChild(Countries(chosen.Members));
        _detail.AddChild(Kit.Muted((bloc.Military ? "Члены военного блока защищают друг друга, соперничающие блоки враждуют. " : "Члены торгового блока торгуют друг с другом свободнее. ") +
                                   $"Чтобы вступить, нужны отношения с членами не ниже +{(bloc.Military ? b.JoinMilitaryRelations : b.JoinRelations):0} и никаких санкций."));
    }

    void RenderCouncil(DiplomacySnapshot diplomacy)
    {
        var council = diplomacy.Council;
        var me = diplomacy.Country;
        var status = council.Permanent.Contains(me) ? "Мы — постоянный член Совета безопасности с правом вето"
            : council.Seats.FirstOrDefault(s => s.Country == me) is { } seat ? $"Мы — член Совета безопасности до конца {seat.Until} года"
            : "Мы голосуем в Общем собрании, в Совете безопасности нас нет";
        _wideContent.AddChild(Kit.ActionRow(status, council.NextProposal is { } next
            ? $"Следующую резолюцию можно вынести с {Fmt.Date(next)}."
            : "Чтобы вынести резолюцию, выберите страну на вкладке «Страны» и откройте «Резолюции»: там есть прогноз голосования.", Kit.Push("К странам", () =>
            {
                _sections.Active = "council";
                ShowTab("countries");
            }, 140)));
        _wideContent.AddChild(new HSeparator());
        var columns = Kit.Row(44);
        _wideContent.AddChild(columns);
        var left = Kit.Column(10, 2);
        var right = Kit.Column(10, 3);
        columns.AddChild(left);
        columns.AddChild(right);
        _target = left;
        Section("Совет безопасности");
        left.AddChild(Kit.Muted("С правом вето"));
        left.AddChild(Countries(council.Permanent));
        left.AddChild(Kit.Muted("Выборные"));
        left.AddChild(CountryLink.Row(council.Seats.OrderBy(s => s.Until).Select(s => (s.Country, $"{CountryName(s.Country)}, до {s.Until}"))));
        left.AddChild(Kit.Muted($"Вводит и снимает санкции: нужно {_data.DiplomacyBalance.SecurityVotes} голосов из 15 и ни одного вето. Общее собрание осуждает и помогает простым большинством."));
        Section("Под санкциями Совета");
        left.AddChild(Countries(council.Sanctioned));
        _target = right;
        Section("Последние резолюции");
        if (council.Resolutions.Count == 0)
            right.AddChild(Kit.Wrapped("Резолюций ещё не было.", Kit.Body, UiTheme.TextMuted));
        foreach (var r in council.Resolutions)
        {
            var record = _data.Diplomacy.Council.Resolution(r.Type);
            var result = r.Passed ? "принята" : r.Vetoes.Count > 0 ? $"вето: {string.Join(", ", r.Vetoes.Select(CountryName))}" : "не принята";
            right.AddChild(CountryLink.Attach(Kit.ActionRow($"{record?.Name}: {CountryName(r.Target)}", $"{Fmt.Date(r.Date)}, предложила страна {Fmt.Quote(CountryName(r.Proposer))}. За {r.Yes}, против {r.No}, воздержались {r.Abstain}.",
                Kit.Value(result, r.Passed ? Good : UiTheme.TextSecondary)), r.Target));
        }
    }

    /// <summary>Раздел «Война» у партнёра: идущая война (перемирие) или объявление войны с прогнозом сил и последствиями.</summary>
    void RenderWarOption(DiplomacySnapshot diplomacy, PartnerSnapshot p)
    {
        if (p.War is not { } w)
            return;
        var wb = _data.WarBalance;
        if (w.WarId is { } id && _wars.Active.FirstOrDefault(x => x.Id == id) is { } war)
        {
            var offered = war.Offer == p.Id;
            var ours = war.Side(diplomacy.Country) == 1 ? war.AttackerExhaustion : war.DefenderExhaustion;
            var theirs = war.Side(diplomacy.Country) == 1 ? war.DefenderExhaustion : war.AttackerExhaustion;
            _detail.AddChild(Kit.Wrapped($"Мы воюем со страной {Fmt.Quote(CountryName(p.Id))} с {Fmt.Date(war.Start)}. Усталость: наша {Fmt.Number(ours, 0)}, их {Fmt.Number(theirs, 0)}. " +
                                     "Подробности — на вкладке «Войны».", Kit.Body, UiTheme.Critical));
            Action(offered ? "Принять перемирие" : "Предложить перемирие",
                offered ? "Они предлагают прекратить огонь по линии фронта: занятые регионы останутся у тех, кто их держит."
                        : $"Прекратить огонь по линии фронта. Они согласятся, если устали (усталость выше {wb.AcceptExhaustion:0}) или заметно слабее нас, или если уже взяли то, за что воевали.",
                offered ? "Принять" : "Предложить", null, "ceasefire:" + id, active: offered);
            return;
        }
        var ratio = w.Theirs > 0 ? w.Ours / w.Theirs : 99;
        var facts = Kit.Row(28);
        _detail.AddChild(facts);
        facts.AddChild(Kit.Fact("Соотношение сил", $"{Fmt.Number(ratio, 1)} : 1", ratio >= 2 ? "перевес у нас" : "перевеса нет: фронт встанет", ratio >= 2 ? Good : UiTheme.Critical,
            "Чтобы продвигаться, нужен перевес примерно 2 : 1."));
        facts.AddChild(Kit.Fact("За них вступятся", w.Defenders.Count > 1 ? string.Join(", ", w.Defenders.Skip(1).Select(CountryName)) : "никто"));
        facts.AddChild(Kit.Fact("Спорные регионы", w.Claims.Count > 0 ? string.Join(", ", w.Claims) : "нет"));
        if (w.Nuclear)
            facts.AddChild(Kit.Fact("Ядерное оружие", "есть", color: UiTheme.Critical));
        if (w.Ceasefire is { } since)
            _detail.AddChild(Kit.Wrapped($"С {Fmt.Date(since)} действует перемирие, нападение его нарушит.", Kit.Body, UiTheme.Critical));
        _detail.AddChild(new HSeparator());
        Action("Объявить войну", w.CanDeclare
            ? $"Отношения со всеми −{wb.Aggression:0} (при споре за регионы — вдвое меньше), расходы на оборону +{Fmt.Number(wb.WarSpending, 0)}% ВВП, потери и разрушения. " +
              "Сначала народ сплотится, потом устанет."
            : w.Reason, w.CanDeclare ? "Объявить" : null, null, "declare", critical: true);
    }

    /// <summary>Вкладка «Войны»: идущие войны (наши — первыми) с фронтом, потерями и новостями; перемирия; законченные войны.</summary>
    void RenderWars(DiplomacySnapshot diplomacy)
    {
        _regionNames ??= _data.Regions.Regions.ToDictionary(r => r.Id, r => r.Name, StringComparer.Ordinal);
        var me = diplomacy.Country;
        Section("Идут сейчас");
        if (_wars.Active.Count == 0)
            _wideContent.AddChild(Kit.Wrapped("Войн нет.", Kit.Body, UiTheme.TextMuted));
        foreach (var war in _wars.Active.OrderBy(x => x.Side(me) == 0 ? 1 : 0).ThenBy(x => x.Start))
        {
            var title = $"{string.Join(", ", war.Attackers.Select(CountryName))} против {string.Join(", ", war.Defenders.Select(CountryName))}";
            _wideContent.AddChild(Kit.Wrapped(title, 17, war.Side(me) != 0 ? UiTheme.Critical : null, UiTheme.SemiBold));
            _wideContent.AddChild(Countries(war.Attackers.Concat(war.Defenders)));
            var front = war.Front.OrderByDescending(kv => kv.Value).Take(6)
                .Select(kv => $"{_regionNames.GetValueOrDefault(kv.Key, kv.Key)} — {Fmt.Number(kv.Value, 0)}%").ToList();
            _wideContent.AddChild(Kit.Wrapped($"С {Fmt.Date(war.Start)}. Силы {Fmt.Number(war.AttackerStrength / Math.Max(1e-9, war.DefenderStrength), 1)} : 1. " +
                                          $"Усталость: {Fmt.Number(war.AttackerExhaustion, 0)} и {Fmt.Number(war.DefenderExhaustion, 0)}; " +
                                          $"погибли солдаты: {Fmt.People(war.AttackerLosses)} и {Fmt.People(war.DefenderLosses)}" +
                                          (Fmt.People(war.DefenderLosses).EndsWith('.') ? "" : ".") +
                                          (war.Goal.Count > 0 ? $" Цель нападения: {string.Join(", ", war.Goal.Select(r => _regionNames.GetValueOrDefault(r, r)))}." : "") +
                                          (front.Count > 0 ? $" Наступление: {string.Join("; ", front)}." : " Фронт стоит."), Kit.Body, UiTheme.TextSecondary));
            foreach (var n in war.News.Take(4))
                _wideContent.AddChild(Kit.Wrapped($"{Fmt.Date(n.Date)} · {n.Text}", Kit.Body, UiTheme.TextMuted));
            if (war.Side(me) != 0)
            {
                var offered = war.Offer != null && war.Offer != me;
                Action(offered ? "Принять перемирие" : "Предложить перемирие",
                    offered ? $"{CountryName(war.Offer!)} предлагает прекратить огонь по линии фронта." : "Прекратить огонь по линии фронта, если противник согласится.",
                    offered ? "Принять" : "Предложить", null, "ceasefire:" + war.Id, active: offered, target: me);
            }
        }
        foreach (var peace in _wars.Peace)
            RenderPeace(peace);
        Section("Перемирия");
        _wideContent.AddChild(Kit.Wrapped(_wars.Ceasefires.Count == 0 ? "Перемирий нет."
            : string.Join("; ", _wars.Ceasefires.Select(c => $"{CountryName(c.A)} и {CountryName(c.B)} — с {Fmt.Date(c.Since)}" +
                                                         (c.Capitulated is { } k ? $" (капитулировала {CountryName(k)})" : ""))) +
              ". Линия соприкосновения заморожена; война может возобновиться, пока не подписан мир.", Kit.Body, UiTheme.TextPrimary));
        if (_wars.Treaties.Count > 0)
        {
            Section("Мирные договоры");
            foreach (var t in _wars.Treaties)
                _wideContent.AddChild(Kit.Wrapped($"{Fmt.Date(t.Date)} · {t.Text}. Мир до {Fmt.Date(t.Until)}" +
                                              (t.ReparationsUntil is { } until ? $"; репарации до {Fmt.Date(until)}, выплачено {Fmt.MoneyBig(t.Paid)}" : "") + ".",
                    Kit.Body, UiTheme.TextSecondary));
        }
        if (_wars.History.Count > 0)
        {
            Section("Законченные войны");
            foreach (var h in _wars.History)
                _wideContent.AddChild(Kit.Wrapped($"{Fmt.MonthYear(h.Start)} — {Fmt.MonthYear(h.End)} · {CountryName(h.Attacker)} против {CountryName(h.Defender)}: {h.Result}", Kit.Body, UiTheme.TextSecondary));
        }
    }

    /// <summary>
    /// Мир с противником: счёт войны, предложение противника (подписать или отклонить), условия, которые мы требуем
    /// (если ведём по счёту) или уступаем, их цена и прогноз согласия, кнопка «Предложить мир».
    /// </summary>
    void RenderPeace(PeaceOption peace)
    {
        var name = CountryName(peace.Partner);
        Section($"Мир со страной {Fmt.Quote(name)}");
        _wideContent.AddChild(Kit.Wrapped(char.ToUpperInvariant(peace.Why[0]) + peace.Why[1..] + ". " +
                                      (peace.Winner
                                          ? "Мы ведём по счёту и ставим условия; без условий — белый мир: каждый возвращает занятое."
                                          : "Противник ведёт по счёту: мир возможен на его условиях или если мы уступим сами."), Kit.Body, UiTheme.TextSecondary));
        if (peace.Offer is { } offer)
        {
            Action($"{name} предлагает мир", offer + ".", "Подписать", null, "peace_accept", active: true, target: peace.Partner);
            Action("Отклонить предложение", "Война или перемирие продолжатся; предложение и так перестанет действовать через три месяца.", "Отклонить", null,
                "peace_reject", target: peace.Partner);
        }
        if (!_drafts.TryGetValue(peace.Partner, out var draft))
            _drafts[peace.Partner] = draft = new PeaceDraft();
        draft.Regions.IntersectWith(peace.Regions.Select(r => r.Id));
        _wideContent.AddChild(UiTheme.Text(peace.Winner ? "Мы требуем" : "Мы уступаем", 17, UiTheme.SemiBold, UiTheme.TextPrimary));
        void Toggle(string text, bool on, Action<bool> set)
        {
            var box = new CheckBox { Text = text, ButtonPressed = on, FocusMode = FocusModeEnum.None };
            box.AddThemeFontSizeOverride("font_size", 17);
            box.Toggled += value =>
            {
                set(value);
                Kit.Later(Render);
            };
            _wideContent.AddChild(box);
        }
        if (peace.Regions.Count == 0)
            _wideContent.AddChild(Kit.Wrapped(peace.Winner ? "Их регионов, которые мы держим, нет (столицу передать нельзя)." : "Наших регионов, которые держит противник, нет.",
                Kit.Body, UiTheme.TextMuted));
        foreach (var r in peace.Regions)
            Toggle($"{r.Name} — {Fmt.Number(r.Cost, 1)}" + (r.Claimed ? " (спорный)" : ""), draft.Regions.Contains(r.Id),
                on => { if (on) draft.Regions.Add(r.Id); else draft.Regions.Remove(r.Id); });
        var levels = new HBoxContainer();
        levels.AddThemeConstantOverride("separation", 6);
        levels.AddChild(UiTheme.Text("Репарации, % ВВП в год:", 17, null, UiTheme.TextSecondary));
        foreach (var level in new[] { 0.0 }.Concat(peace.ReparationLevels))
        {
            var button = new Button { Text = level == 0 ? "нет" : Fmt.Number(level, 1), FocusMode = FocusModeEnum.None, ToggleMode = true, ButtonPressed = draft.Reparations == level };
            button.AddThemeFontSizeOverride("font_size", 16);
            button.Pressed += () =>
            {
                draft.Reparations = level;
                Kit.Later(Render);
            };
            levels.AddChild(button);
        }
        _wideContent.AddChild(levels);
        Toggle($"Торговые уступки: снять санкции, свободная торговля — {Fmt.Number(peace.TradeCost, 0)}", draft.Trade, on => draft.Trade = on);
        Toggle($"Нейтралитет: выйти из военных блоков и союзов на {_data.PeaceBalance.PeaceYears} лет — {Fmt.Number(peace.NeutralityCost, 0)}", draft.Neutrality, on => draft.Neutrality = on);
        var cost = peace.Regions.Where(r => draft.Regions.Contains(r.Id)).Sum(r => r.Cost) + draft.Reparations * peace.ReparationUnit
                   + (draft.Trade ? peace.TradeCost : 0) + (draft.Neutrality ? peace.NeutralityCost : 0);
        var white = cost <= 0;
        string forecast;
        bool agree;
        if (peace.Winner)
        {
            agree = white || (peace.Willing && cost <= peace.Limit);
            forecast = white ? "белый мир они примут"
                : !peace.Willing ? $"не согласятся: {name} ещё не устала от войны"
                : agree ? $"согласятся: они готовы уступить до {Fmt.Number(peace.Limit, 0)}"
                : $"не согласятся: они готовы уступить не больше чем на {Fmt.Number(peace.Limit, 0)}";
        }
        else
        {
            agree = cost >= peace.Need - 1e-9;
            forecast = agree ? $"согласятся: им нужно не меньше {Fmt.Number(Math.Max(0, peace.Need), 0)}" : $"не согласятся: им нужно не меньше {Fmt.Number(peace.Need, 0)}";
        }
        var payload = string.Join(",", draft.Regions.Order(StringComparer.Ordinal)) + ";" + draft.Reparations.ToString(System.Globalization.CultureInfo.InvariantCulture)
                      + ";" + (draft.Trade ? 1 : 0) + ";" + (draft.Neutrality ? 1 : 0);
        Action(white ? "Предложить белый мир" : "Предложить мир",
            $"Цена условий — {Fmt.Number(cost, 1)}; прогноз: {forecast}. Регионы из договора переходят насовсем вместе с жителями и хозяйством; " +
            $"остальное занятое возвращается; войны между нами не будет {_data.PeaceBalance.PeaceYears} лет.",
            "Предложить", null, "peace:" + payload, active: agree, target: peace.Partner);
    }

    void RenderFund(DiplomacySnapshot diplomacy)
    {
        var fund = diplomacy.Fund;
        var b = _data.DiplomacyBalance;
        var facts = Kit.Row(28);
        _wideContent.AddChild(facts);
        facts.AddChild(Kit.Fact("Наш рейтинг", RatingSystem.Letter(fund.Rating), "кредит дают при BB+ и ниже"));
        facts.AddChild(Kit.Fact("Дефицит бюджета", Fmt.Number(fund.Deficit, 1) + "% ВВП", $"условие: не больше {Fmt.Number(b.FundDeficit, 0)}%"));
        if (fund.Program is { } p)
        {
            Section("Программа");
            var text = p.Status switch
            {
                "active" => $"Идёт с {Fmt.Date(p.Since)} по {Fmt.Date(p.Until)}: кредит {Fmt.Number(p.Amount * 100, 1)}% ВВП под {Fmt.Number(p.Rate * 100, 1)}%, " +
                            $"премия за риск ниже на {Fmt.Number(b.FundSpread, 1)} п. п. С {Fmt.Date(p.Deadline)} дефицит должен быть не больше {Fmt.Number(b.FundDeficit, 0)}% ВВП " +
                            $"(сейчас {Fmt.Number(fund.Deficit, 1)}%).",
                "done" => $"Программа {Fmt.Date(p.Since)} — {Fmt.Date(p.Until)} выполнена.",
                _ => $"Программу прекратили за нарушение условий; занимать дороже на {Fmt.Number(b.FundPenalty, 1)} п. п." +
                     (p.PenaltyUntil is { } until ? $" до {Fmt.Date(until)}." : "."),
            };
            _wideContent.AddChild(Kit.Wrapped(text, Kit.Body, p.Status == "failed" ? UiTheme.Critical : p.Status == "active" ? Good : UiTheme.TextPrimary));
        }
        Section("Кредит");
        Action("Попросить кредит", fund.Offer.Reason, fund.Offer.Accepts ? "Попросить" : null, fund.Offer.Accepts ? null : "Не дадут.", "loan",
            target: diplomacy.Country);
        _wideContent.AddChild(Kit.Muted($"Фонд даёт дешёвые деньги тем, кому рынок даёт их дорого. Взамен через {b.FundTargetYears} года и до конца программы дефицит должен быть " +
                                        $"не больше {Fmt.Number(b.FundDeficit, 0)}% ВВП, национализация запрещена. Члены голосуют весом своих экономик."));
    }

    void Section(string text)
    {
        if (_target.GetChildCount() > 0)
            _target.AddChild(new HSeparator());
        _target.AddChild(Kit.Heading(text));
    }

    /// <summary>Строка действия; если его нет (button — null), справа тихо написано, почему.</summary>
    void Action(string title, string text, string? button, string? disabled, string action, bool critical = false, bool active = false, string? target = null)
    {
        Control? right = button == null ? null : Kit.Push(button, () =>
        {
            if ((target ?? _partner) is { } who)
                ActionChosen?.Invoke(who, action);
        }, 140, critical: critical);
        // Действие, которое сейчас недоступно, — без кнопки, серым; почему нельзя — под описанием.
        var blocked = button == null && disabled != null;
        var row = Kit.ActionRow(title, text, right, active ? Good : blocked ? UiTheme.TextSecondary : null);
        if (blocked && disabled != text)
            row.GetChild(0).AddChild(Kit.Wrapped(disabled!, Kit.Note, UiTheme.TextSecondary, UiTheme.Medium));
        _target.AddChild(row);
    }

    /// <summary>Страны, по которым можно щёлкнуть; пусто — «Никого».</summary>
    Control Countries(IEnumerable<string> ids) => ids.ToList() is { Count: > 0 } list ? CountryLink.Row(list.Select(id => (id, CountryName(id)))) : Kit.Wrapped("Никого.", Kit.Body, UiTheme.TextSecondary);

    string CountryName(string id) => _data.Countries.Countries.FirstOrDefault(c => c.Id == id)?.Name ?? id;

    static Color Tone(double value) => value >= 15 ? Good : value <= -15 ? UiTheme.Critical : UiTheme.TextPrimary;
}
