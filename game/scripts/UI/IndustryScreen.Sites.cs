using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Infrastructure;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Страница «Стройки» экрана «Отрасли»: заводы, шахты и электростанции — что строится, что уже построено и новая стройка: область,
/// объект, размер, что он даст, чего потребует и хватит ли этого. Способ оплаты спрашивает окно <see cref="ProjectDialog"/>.
/// </summary>
public partial class IndustryScreen
{
    public const string Sites = "sites";
    static readonly string[] SizeNames = ["Малый", "Обычный", "Большой"];

    string? _siteRegion;
    string? _siteId;
    int _siteSize = 1;
    bool _siteList;
    OptionButton? _regionChoice;

    /// <summary>Страна, объект, область, размер: игрок готов выбрать, как платить.</summary>
    public event Action<string, string, string, int>? SiteRequested;
    /// <summary>Показать область на карте.</summary>
    public event Action<string>? RegionRequested;

    /// <summary>Открыть «Стройки»: сразу с областью (щелчок по карте) или с объектом (кнопка ведомства).</summary>
    public void OpenSites(string? region = null, string? site = null)
    {
        (_siteRegion, _siteId) = (region ?? _siteRegion, site ?? _siteId);
        _siteList = false;
        Open(Sites);
    }

    /// <summary>Вкладка страницы: новая стройка или список идущих и готовых.</summary>
    public void ShowSiteList(bool list)
    {
        _siteList = list;
        _pageScroll.ScrollVertical = 0;
        Render();
    }

    public void ChooseSite(string site, int size)
    {
        (_siteId, _siteSize) = (site, size);
        Render();
    }

    IReadOnlyList<ProjectSnapshot> Placed => _country?.Infrastructure?.Projects.Where(p => p.Region != null).ToList() ?? [];

    void RenderSites()
    {
        var running = Placed.Where(p => !p.Done).OrderBy(p => p.Ends).ToList();
        var done = Placed.Where(p => p.Done).OrderByDescending(p => p.Ends).ToList();
        _page.AddChild(Kit.Title("Стройки"));
        if (_player)
        {
            var tabs = new TabRow([("new", "Построить новое"), ("list", $"Идут и построены ({Placed.Count})")], _siteList ? "list" : "new", small: true);
            tabs.Chosen += tab => ShowSiteList(tab == "list");
            _page.AddChild(tabs);
            if (!_siteList)
            {
                RenderNewSite();
                return;
            }
        }
        var facts = Kit.Row(28);
        _page.AddChild(facts);
        facts.AddChild(Kit.Fact("Идёт строек", Fmt.Number(running.Count, 0), $"из {_data.InfrastructureBalance.SiteLimit} возможных"));
        facts.AddChild(Kit.Fact("Построено", Fmt.Number(done.Count, 0), done.Count > 0 ? $"{People(done.Sum(p => p.Jobs))} рабочих мест" : ""));
        if (_country!.Energy is { Need: > 0 } energy)
        {
            var free = energy.Available - energy.Need;
            facts.AddChild(Kit.Fact("Свободное электричество", $"{Fmt.Number(Math.Max(0, free), free < 10 ? 1 : 0)} ТВт·ч",
                free > 0 ? $"запас {Percent(free / energy.Need, 0)}" : "станции на пределе", free > 0 ? null : UiTheme.Critical));
        }
        _page.AddChild(new HSeparator());
        if (Placed.Count == 0)
            _page.AddChild(Kit.Muted(_player ? "Пока ничего. Первая стройка появится здесь и на карте." : "Заводы и станции в областях строите только вы, в своей стране."));
        if (running.Count > 0)
            _page.AddChild(Kit.Heading("Идут сейчас"));
        foreach (var p in running)
            _page.AddChild(SiteRow(p));
        if (done.Count > 0)
            _page.AddChild(Kit.Heading("Уже построено"));
        foreach (var p in done)
            _page.AddChild(SiteRow(p));
    }

    Control SiteRow(ProjectSnapshot p)
    {
        var how = p.Financing switch { "loan" => $"кредит, {ShortName(p.Lender!)}", "ppp" => p.Industry != null ? "частный инвестор" : "концессия", _ => "из бюджета" };
        var stopped = !Free(p.Region!);
        var state = stopped ? "Область занята противником, работа стоит"
            : p.Done ? $"Работает с {Fmt.Date(p.Ends)}" : $"Готово {Fmt.Number(p.Progress(_snapshot!.Date) * 100, 0)}%, срок — {Fmt.Date(p.Ends)}; {how}";
        var buttons = Kit.Row(8);
        buttons.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        if (p.Company is { } company && Companies.Any(c => c.Id == company))
            buttons.AddChild(Kit.Push("Компания", () => OpenCompany(company)));
        buttons.AddChild(Kit.Push("На карте", () => RegionRequested?.Invoke(p.Region!)));
        return Kit.ActionRow($"{p.Name}, {RegionOf(p.Region!).Name}", state + ".", buttons, stopped ? UiTheme.Critical : null);
    }

    RegionRecord RegionOf(string id) => _data.Regions.Regions.First(r => r.Id == id);

    /// <summary>Областью владеет и управляет эта страна.</summary>
    bool Free(string region)
    {
        var home = RegionOf(region).Country;
        return _snapshot!.OwnerOf(region, home) == _countryId && _snapshot.ControllerOf(region, home) == _countryId;
    }

    void RenderNewSite()
    {
        var regions = _data.Regions.Regions.Where(r => Free(r.Id)).OrderByDescending(r => r.Population).ToList();
        if (regions.Count == 0 || _country!.Infrastructure?.Offers is not { } all)
            return;
        var offers = all.Where(o => o.Placed).ToList();
        if (regions.All(r => r.Id != _siteRegion))
            _siteRegion = regions[0].Id;
        _siteId ??= offers[0].Id;

        var place = Kit.Row(14);
        _page.AddChild(place);
        place.AddChild(UiTheme.Text("Область", Kit.Body));
        _regionChoice = new OptionButton { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(380, 40), FitToLongestItem = false };
        for (var i = 0; i < regions.Count; i++)
        {
            _regionChoice.AddItem($"{regions[i].Name} · {Fmt.People(regions[i].Population)}");
            if (regions[i].Id == _siteRegion)
                _regionChoice.Select(i);
        }
        _regionChoice.ItemSelected += index =>
        {
            _siteRegion = regions[(int)index].Id;
            Kit.Later(Render);
        };
        place.AddChild(_regionChoice);
        _regionChoice.TooltipText = "Область можно выбрать и щелчком по карте: в её карточке есть «Построить здесь».";

        // Сначала вид объекта, потом сам объект: все девятнадцать сразу не поместились бы над описанием.
        var records = _data.Infrastructure.Projects.Where(r => r.Placed).ToList();
        var kind = SiteKind(records.First(r => r.Id == _siteId));
        foreach (var (name, k) in new[] { ("Электростанции", 0), ("Заводы", 1), ("Добыча", 2) })
            place.AddChild(Kit.Choice(name, k == kind, "", () => ChooseSite(records.First(r => SiteKind(r) == k).Id, _siteSize)));
        var flow = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        flow.AddThemeConstantOverride("h_separation", 8);
        flow.AddThemeConstantOverride("v_separation", 8);
        _page.AddChild(flow);
        foreach (var r in records.Where(r => SiteKind(r) == kind))
        {
            var choice = Kit.Choice(r.Name, r.Id == _siteId, r.Description, () => ChooseSite(r.Id, _siteSize));
            (choice.ClipText, choice.SizeFlagsHorizontal) = (false, SizeFlags.ShrinkBegin);
            flow.AddChild(choice);
        }
        RenderSite(_data.Infrastructure.Projects.First(r => r.Id == _siteId), offers.Where(o => o.Id == _siteId).OrderBy(o => o.Size).ToList());
    }

    /// <summary>Вид объекта: 0 — электростанция, 1 — завод, 2 — добыча.</summary>
    static int SiteKind(ProjectRecord r) => r.Plant != null ? 0 : r.Deposit ? 2 : 1;

    void RenderSite(ProjectRecord record, List<ProjectOfferSnapshot> sizes)
    {
        var offer = sizes[_siteSize];
        var region = _siteRegion!;
        var gdp = _country!.Stat("gdp_usd")?.Value ?? 0;
        double Cost(ProjectOfferSnapshot o) => o.Cost / 100 * SiteModel.At(_data, record, region, o.Jobs).Cost * gdp;

        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        card.AddThemeStyleboxOverride("panel", Kit.CardBox());
        _page.AddChild(card);
        var box = Kit.Column(12);
        card.AddChild(box);
        box.AddChild(Kit.Heading($"{record.Name}, {RegionOf(region).Name}"));
        box.AddChild(Kit.Wrapped(record.Description, Kit.Body, UiTheme.TextSecondary));
        var row = Kit.Row(8);
        box.AddChild(row);
        foreach (var o in sizes)
            row.AddChild(Kit.Choice($"{SizeNames[o.Size]} · {_money.Big(Cost(o))}", o.Size == _siteSize, "", () => ChooseSite(record.Id, o.Size)));

        var facts = Kit.Row(28);
        box.AddChild(facts);
        facts.AddChild(Kit.Fact("Цена", _money.Big(Cost(offer)), $"{Fmt.Number(Cost(offer) / Math.Max(1, gdp) * 100, 2)}% ВВП"));
        facts.AddChild(Kit.Fact("Строить", Fmt.Plural(offer.Months, "месяц", "месяца", "месяцев")));
        if (record.Industry != null)
        {
            facts.AddChild(Kit.Fact("Прибавит выпуска в год", _money.Big(offer.Output)));
            facts.AddChild(Kit.Fact("Рабочих мест", People(offer.Jobs)));
        }
        else
            facts.AddChild(Kit.Fact("Даст в год", Energy(offer.Power), offer.Effect));

        var notes = SiteModel.At(_data, record, region, offer.Jobs).Notes;
        box.AddChild(Kit.Wrapped(notes.Count > 0 ? string.Join(". ", notes) + "." : "Место удобное, доплачивать не придётся.", Kit.Note, UiTheme.TextSecondary));
        if (record.Harm >= 0.4)
            box.AddChild(Kit.Wrapped("Соседство вредное или опасное: чем больше людей в области, тем больше недовольных.", Kit.Note, UiTheme.TextSecondary));
        if (offer.Unavailable is { } why)
            box.AddChild(Kit.Wrapped("Сейчас нельзя. " + why, Kit.Body, UiTheme.Critical));
        else
        {
            var build = Kit.Push("Построить…", () => SiteRequested?.Invoke(_countryId!, record.Id, region, offer.Size), 200, primary: true);
            build.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            box.AddChild(build);
        }
        if (record.Industry != null)
            RenderSiteNeeds(box, record, offer);
    }

    static string Energy(double twh) => twh < 1 ? $"{Fmt.Number(twh * 1000, 0)} ГВт·ч" : $"{Fmt.Number(twh, twh < 10 ? 1 : 0)} ТВт·ч";

    /// <summary>Что понадобится заводу: электричество (хватит ли свободного) и сырьё с деталями (своё или привозное).</summary>
    void RenderSiteNeeds(VBoxContainer box, ProjectRecord record, ProjectOfferSnapshot offer)
    {
        box.AddChild(Kit.Heading("Что понадобится заводу"));
        var grid = Grid();
        box.AddChild(grid);
        var free = _country!.Energy is { } energy ? energy.Available - energy.Need : 0;
        var enough = free >= offer.Power;
        grid.AddChild(Kit.ActionRow("Электричество", enough ? $"{Energy(offer.Power)} в год" : $"{Energy(offer.Power)} в год, свободно {Energy(Math.Max(0, free))}. Сначала постройте электростанцию",
            Kit.Value(enough ? "хватит" : "не хватит", enough ? UiTheme.Good : UiTheme.Critical, Kit.Note)));
        var needs = _data.Companies.Branch(record.Industry!, record.Branch!).Needs ?? _data.Chains.Industries.First(c => c.Industry == record.Industry).Needs;
        foreach (var (good, _) in needs.OrderByDescending(n => n.Value).Take(3))
            grid.AddChild(GoodRow(_country.Industry!, _data.Chains.Goods.ToList().FindIndex(g => g.Industry == good), null));
    }
}
