using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Экран «Партии и выборы»: слева список — обзор, штаб кампании (в стране игрока перед выборами), партии у власти и
/// в оппозиции, взгляды людей; справа — выбранное. Обзор: парламент, опросы по месяцам и ближайшие выборы.
/// </summary>
public partial class PoliticsScreen : SheetScreen
{
    public const string Overview = "overview";
    public const string CampaignPage = "campaign";
    public const string Views = "views";

    static readonly Dictionary<string, string> ElectoralNames = new()
    {
        ["majoritarian"] = "Мажоритарная система: побеждает первый в округе",
        ["proportional"] = "Пропорциональная система",
        ["mixed"] = "Смешанная система: половина мест по округам, половина по спискам",
        ["none"] = "Выборов нет",
    };

    GameData _data = null!;
    HBoxContainer _split = null!;
    Label _empty = null!;
    VBoxContainer _list = null!;
    VBoxContainer _page = null!;
    ScrollContainer _pageScroll = null!;
    ScrollContainer _campaignScroll = null!;
    string? _countryId;
    /// <summary>Что открыто справа: overview, campaign, views или id партии.</summary>
    string _open = Overview;
    bool _focusCampaign;
    bool _player;
    CountrySnapshot? _country;
    PoliticsSnapshot? _shown;
    GovernmentSnapshot? _shownGovernment;

    public event Action<string>? ResultsRequested;
    public event Action<string>? TalksRequested;
    public event Action<string>? EarlyElectionRequested;

    /// <summary>Штаб кампании: его события (поездки, агитация, обещания, дебаты, фальсификации) подписываются снаружи.</summary>
    public CampaignPanel Campaign { get; private set; } = null!;

    public string? CountryId => _countryId;

    public void Setup(GameData data)
    {
        _data = data;
        InitSheet(data, "politics");
        _empty = Kit.Wrapped("В стране нет легальных партий и выборов: власть не зависит от голосования. Недовольство классов здесь выливается не в опросы, а в протесты.", 18);
        Page.AddChild(_empty);
        _split = Split();
        _split.AddChild(Kit.Scroll(330, 1, out _list));
        _split.AddChild(new VSeparator());
        _pageScroll = Kit.Scroll(0, 14, out _page);
        _split.AddChild(_pageScroll);
        _campaignScroll = Kit.Scroll(0, 0, out var campaign);
        _split.AddChild(_campaignScroll);
        Campaign = new CampaignPanel();
        Campaign.Setup(data);
        campaign.AddChild(Campaign);
    }

    public void ShowCountry(string countryId, WorldSnapshot snapshot)
    {
        if (countryId != _countryId)
            _open = Overview;
        _countryId = countryId;
        _shown = null;
        Appear(() => Refresh(snapshot));
    }

    public void Refresh(WorldSnapshot snapshot)
    {
        if (_countryId == null || !snapshot.Countries.TryGetValue(_countryId, out var country))
            return;
        var player = snapshot.PlayerCountry == _countryId;
        if (_shown != null && player == _player && ReferenceEquals(country.Politics, _shown) && ReferenceEquals(country.Government, _shownGovernment))
            return;
        (_country, _shown, _shownGovernment, _player) = (country, country.Politics, country.Government, player);
        var name = _data.Countries.Countries.First(c => c.Id == _countryId).ShortName;
        var foreign = player ? "" : name + ". Это не ваша страна, можно только смотреть";
        var parties = country.Politics is { Parties.Count: > 0 };
        _empty.Visible = !parties;
        _split.Visible = parties;
        if (country.Politics is not { } p || !parties)
        {
            Info = foreign;
            return;
        }
        var electoral = ElectoralNames.GetValueOrDefault(p.Electoral, p.Electoral);
        if (p.Electoral is "proportional" or "mixed")
            electoral += $", барьер {Fmt.Number(p.Threshold, p.Threshold == Math.Round(p.Threshold) ? 0 : 1)}%";
        if (country.Regime != Sim.Model.Regime.Democracy)
            electoral += ", выборы проходят с перекосом в пользу власти";
        Info = player ? electoral : foreign;
        var campaign = player && p.Campaign != null;
        if (player && p.Campaign is { } c)
            Campaign.Show(country.Id, p, c);
        if (_focusCampaign && campaign)
        {
            _focusCampaign = false;
            _open = CampaignPage;
        }
        if ((_open == CampaignPage && !campaign) || (_open is not (Overview or CampaignPage or Views) && p.Party(_open) == null))
            _open = Overview;
        Render();
    }

    /// <summary>Открыть штаб кампании — сейчас или, если его ещё нет, как только он появится.</summary>
    public void FocusCampaign()
    {
        if (Visible && _player && _shown?.Campaign != null)
            Open(CampaignPage);
        else
            _focusCampaign = true;
    }

    /// <summary>Открыть страницу: overview, campaign, views или партию по id.</summary>
    public void Open(string page)
    {
        _open = page;
        _pageScroll.ScrollVertical = 0;
        Render();
    }

    void Render()
    {
        if (_country is not { Politics: { Parties.Count: > 0 } p } country)
            return;
        RenderList(p);
        _campaignScroll.Visible = _open == CampaignPage;
        _pageScroll.Visible = _open != CampaignPage;
        Kit.Clear(_page);
        if (_open == Overview)
            RenderOverview(country, p);
        else if (_open == Views)
            RenderViews(p);
        else if (p.Party(_open) is { } party)
            RenderParty(country, p, party);
    }

    void RenderList(PoliticsSnapshot p)
    {
        Kit.Clear(_list);
        void Item(string id, string name, string right = "", string? dot = null, Color? color = null) =>
            _list.AddChild(Kit.ListRow(name, () => Open(id), _open == id, right, dot: dot, color: color));
        Item(Overview, "Парламент и опросы");
        if (_player && p.Campaign != null)
            Item(CampaignPage, "Предвыборная кампания", color: UiTheme.Accent);
        Item(Views, "Взгляды людей");
        foreach (var ruling in new[] { true, false })
        {
            var parties = p.Parties.Where(x => x.Ruling == ruling).OrderByDescending(Published).ToList();
            if (parties.Count == 0)
                continue;
            _list.AddChild(new HSeparator());
            var caption = Kit.Row(0);
            caption.AddChild(new Control { CustomMinimumSize = new Vector2(12, 0) });
            caption.AddChild(Kit.Line(ruling ? "У власти" : "В оппозиции", Kit.Note, UiTheme.TextMuted));
            caption.AddChild(Kit.Value("в опросах", UiTheme.TextMuted, Kit.Note));
            caption.AddChild(new Control { CustomMinimumSize = new Vector2(12, 0) });
            _list.AddChild(caption);
            foreach (var party in parties)
                Item(party.Id, party.Name, Fmt.Value("percent", Published(party) * 100), party.Color);
        }
    }

    void RenderOverview(CountrySnapshot country, PoliticsSnapshot p)
    {
        var top = Kit.Row(36);
        _page.AddChild(top);
        var left = Kit.Column(10, 2);
        top.AddChild(left);
        if (country.Government?.Parliament is { Seats: > 0 } parliament)
        {
            left.AddChild(Kit.Heading($"{parliament.Name}, {Fmt.Plural(parliament.Seats, "место", "места", "мест")}"));
            var chart = new ParliamentChart { CustomMinimumSize = new Vector2(320, 190) };
            chart.Show(parliament, p);
            left.AddChild(chart);
            var majority = parliament.Ruling * 2 > parliament.Seats;
            left.AddChild(Kit.Wrapped($"У власти {Fmt.Number(parliament.Ruling, 0)} мест. " + (majority
                ? "Это большинство."
                : "Большинства нет: законы пройдут, только если их поддержит часть оппозиции."), 17));
        }
        else
            left.AddChild(Kit.Heading("Парламента нет"));

        var right = Kit.Column(10, 3);
        top.AddChild(right);
        var header = Kit.Row();
        right.AddChild(header);
        var caption = Kit.Heading("Опросы по месяцам");
        caption.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        header.AddChild(caption);
        if (country.Stat("ruling_poll_pct") is { } rating && double.IsFinite(rating.Value))
            header.AddChild(Kit.Hint(Kit.Value($"за власть {Fmt.Value("percent", rating.Value)}", UiTheme.TextSecondary, 17), _data.Indicator("ruling_poll_pct").Description));
        var polls = new PollChart { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 280) };
        polls.Show(p.Polls.Select(x => Fmt.MonthYear(x.Date)).ToList(), p.Parties
            .Select(party => new PollChart.Series(party.Short, UiTheme.Hex(party.Color),
                p.Polls.Select(x => x.Shares.TryGetValue(party.Id, out var v) ? v : double.NaN).ToList())).ToList());
        right.AddChild(polls);
        _page.AddChild(new HSeparator());
        RenderElections(country, p);
    }

    void RenderElections(CountrySnapshot country, PoliticsSnapshot p)
    {
        var row = Kit.Row(24);
        _page.AddChild(row);
        var text = Kit.Column(6);
        row.AddChild(text);
        text.AddChild(Kit.Heading("Выборы"));
        if (p.NextElection is { } parliament)
            text.AddChild(Kit.Wrapped($"Парламент — {Fmt.Date(parliament)}.", 17));
        if (p.NextPresident is { } president)
            text.AddChild(Kit.Hint(Kit.Wrapped($"Президент — {Fmt.Date(president)}.", 17),
                p.TwoRounds ? "Если никто не наберёт больше половины, будет второй тур." : "Выборы в один тур."));
        if (p.LastElection is { } last && p.Party(last.Winner) is { } winner)
            text.AddChild(Kit.Muted(last.Kind == "president"
                ? $"Прошлые, {Fmt.Date(last.Date)}: президентом избран {last.Candidates.GetValueOrDefault(winner.Id, "")} ({winner.Short})."
                : $"Прошлые, {Fmt.Date(last.Date)}: больше всех мест у партии {winner.Short}, явка {Fmt.Value("percent", last.Turnout * 100)}."));
        foreach (var pledge in p.Pledges ?? [])
        {
            var law = _data.Law(pledge.Law);
            var title = $"«{law.Name}: {law.Variant(pledge.Variant).Name.ToLowerInvariant()}»";
            text.AddChild(Kit.Wrapped(pledge.Deadline is { } deadline
                ? $"Обещано избирателям: {title} до {Fmt.Date(deadline)}, иначе партия и глава потеряют доверие."
                : $"Обещано в кампании: {title}. Если победите, закон нужно будет принять за два года.", Kit.Body, UiTheme.Accent));
        }
        foreach (var promise in p.Promises ?? [])
        {
            var law = _data.Law(promise.Law);
            text.AddChild(Kit.Wrapped($"Обещано партии {p.Party(promise.Party)?.Short}: «{law.Name}: {law.Variant(promise.Variant).Name.ToLowerInvariant()}» до {Fmt.Date(promise.Deadline)}, " +
                                      "иначе она выйдет из коалиции.", Kit.Body, UiTheme.Accent));
        }
        if (p.Scandal > 0.05)
            text.AddChild(Kit.Wrapped("Скандал с фальсификациями: правящие партии теряют голоса. Со временем это забудется.", Kit.Body, UiTheme.Critical));
        var buttons = Kit.Column(8);
        buttons.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        row.AddChild(buttons);
        var id = country.Id;
        if (_player && p.Talks != null)
            buttons.AddChild(Kit.Push("Переговоры о коалиции", () => TalksRequested?.Invoke(id), 260, primary: true));
        if (p.LastElection != null)
            buttons.AddChild(Kit.Push("Итоги последних выборов", () => ResultsRequested?.Invoke(id), 260));
        if (_player && p.CanCallEarlyElection)
        {
            var early = Kit.Push("Досрочные выборы", () => EarlyElectionRequested?.Invoke(id), 260);
            early.TooltipText = "Распустить парламент: выборы пройдут через два месяца";
            buttons.AddChild(early);
        }
    }

    void RenderParty(CountrySnapshot country, PoliticsSnapshot p, PartySnapshot party)
    {
        var titles = Kit.Column(2);
        _page.AddChild(titles);
        titles.AddChild(Kit.Title(party.Name));
        var status = party.Head ? "партия главы" : party.Ruling ? "в правящей коалиции" : party.Loyal ? "лояльная оппозиция" : "оппозиция";
        titles.AddChild(Kit.Muted($"{_data.Family(party.Family).Name}, {status}{(party.Power ? ", партия власти" : "")}. Основана в {party.Founded} году."));

        var top = Kit.Row(36);
        _page.AddChild(top);
        if ((party.Leader ?? country.Government?.Leader) is { } leader)
        {
            var row = Kit.Row(16);
            row.SizeFlagsStretchRatio = 2;
            var portrait = new Portrait { CustomMinimumSize = new Vector2(84, 108) };
            portrait.Show(country.Id, country.System, leader.Id == country.Government?.Leader.Id ? null : "", leader);
            row.AddChild(portrait);
            var text = Kit.Column(2);
            text.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            text.AddChild(Kit.Wrapped(leader.Name, 19, null, UiTheme.SemiBold));
            text.AddChild(Kit.Muted((party.Head ? "Лидер партии и глава власти" : "Лидер партии") + ", " + Fmt.Age(leader.Age)));
            text.AddChild(Kit.Muted($"Популярность {Fmt.Number(leader.Popularity, 0)}"));
            row.AddChild(text);
            top.AddChild(row);
        }
        top.AddChild(Kit.Fact("В опросах", Fmt.Value("percent", Published(party) * 100), tooltip: "Доля среди тех, кто уже решил, за кого голосовать"));
        top.AddChild(Kit.Fact("Мест в парламенте", Fmt.Number(party.Seats, 0)));

        var columns = Kit.Row(44);
        _page.AddChild(columns);
        var views = Kit.Column(8, 3);
        columns.AddChild(views);
        views.AddChild(Kit.Heading("Взгляды"));
        var mean = Mean(p);
        for (var a = 0; a < _data.Parties.Axes.Count; a++)
        {
            var scale = new AxisScale { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            scale.Show(_data.Parties.Axes[a], party.Position[a], UiTheme.Hex(party.Color), mean[a]);
            views.AddChild(scale);
        }
        views.AddChild(Kit.Muted("Бледная точка — средние взгляды страны. Чем ближе к ней партия, тем больше у неё возможных избирателей."));
        var voters = Kit.Column(6, 3);
        columns.AddChild(voters);
        voters.AddChild(Kit.Heading("Из кого её избиратели, %"));
        var classes = _data.Classes.Classes;
        foreach (var k in Enumerable.Range(0, Math.Min(classes.Count, party.Voters.Count)).OrderByDescending(k => party.Voters[k]).Take(5))
        {
            var meter = new Meter();
            meter.Show(classes[k].ShortName ?? classes[k].Name, party.Voters[k] * 100, UiTheme.Hex(classes[k].Color));
            voters.AddChild(meter);
        }
    }

    void RenderViews(PoliticsSnapshot p)
    {
        var classes = _data.Classes.Classes;
        var mean = Mean(p);
        _page.AddChild(Kit.Title("Взгляды людей"));
        _page.AddChild(Kit.Wrapped("Бледная точка — средние взгляды страны. Кризис сдвигает людей к перераспределению, порядку и суверенитету.", Kit.Body, UiTheme.TextSecondary));
        var table = Kit.Column(10);
        _page.AddChild(table);
        const float first = 210, last = 170;
        var header = Kit.Row(18);
        header.AddChild(new Control { CustomMinimumSize = new Vector2(first, 0) });
        foreach (var axis in _data.Parties.Axes)
        {
            var ends = Kit.Row(4);
            ends.AddChild(Kit.Line(axis.Low, Kit.Note, UiTheme.TextMuted));
            var high = Kit.Line(axis.High, Kit.Note, UiTheme.TextMuted);
            high.HorizontalAlignment = HorizontalAlignment.Right;
            ends.AddChild(high);
            header.AddChild(ends);
        }
        var votes = Kit.Line("Чаще голосуют за", Kit.Note, UiTheme.TextMuted);
        votes.SizeFlagsHorizontal = SizeFlags.Fill;
        votes.CustomMinimumSize = new Vector2(last, 0);
        header.AddChild(votes);
        table.AddChild(header);
        for (var k = 0; k < classes.Count && k < p.Views.Count; k++)
        {
            var row = Kit.Row(18);
            table.AddChild(row);
            var name = Kit.Line(classes[k].ShortName ?? classes[k].Name, 17);
            name.TooltipText = classes[k].Name;
            name.SizeFlagsHorizontal = SizeFlags.Fill;
            name.CustomMinimumSize = new Vector2(first, 0);
            row.AddChild(name);
            for (var a = 0; a < _data.Parties.Axes.Count; a++)
            {
                var scale = new AxisScale(bare: true) { SizeFlagsHorizontal = SizeFlags.ExpandFill };
                scale.Show(_data.Parties.Axes[a], p.Views[k][a], UiTheme.Hex(classes[k].Color), mean[a]);
                row.AddChild(scale);
            }
            // За кого класс голосует чаще: доля партии в опросе × доля класса среди её избирателей.
            var best = p.Parties.OrderByDescending(x => x.Poll * (k < x.Voters.Count ? x.Voters[k] : 0)).First();
            var total = p.Parties.Sum(x => x.Poll * (k < x.Voters.Count ? x.Voters[k] : 0));
            var share = total > 0 ? best.Poll * best.Voters[k] / total * 100 : 0;
            var vote = new HBoxContainer { CustomMinimumSize = new Vector2(last, 0) };
            vote.AddThemeConstantOverride("separation", 8);
            vote.AddChild(Kit.Dot(best.Color));
            var text = Kit.Line($"{best.Short} {Fmt.Number(share, 0)}%", Kit.Body);
            text.TooltipText = $"{classes[k].Name}: чаще всего голосуют за «{best.Name}»";
            vote.AddChild(text);
            row.AddChild(vote);
        }
    }

    /// <summary>Доля партии в последнем опубликованном опросе (как на графике), иначе — расчётная.</summary>
    double Published(PartySnapshot party) =>
        _shown?.Polls.LastOrDefault()?.Shares.TryGetValue(party.Id, out var v) == true ? v : party.Poll;

    /// <summary>Средние взгляды взрослых: классы взвешены их долей среди избирателей (по опросам).</summary>
    static double[] Mean(PoliticsSnapshot p)
    {
        var mean = new double[3];
        var weights = Enumerable.Range(0, p.Views.Count).Select(k => p.Parties.Sum(x => x.Poll * (k < x.Voters.Count ? x.Voters[k] : 0))).ToArray();
        var total = weights.Sum();
        if (total <= 0)
            return mean;
        for (var k = 0; k < p.Views.Count; k++)
            for (var a = 0; a < 3; a++)
                mean[a] += p.Views[k][a] * weights[k] / total;
        return mean;
    }
}
