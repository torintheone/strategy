using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Экран «Наука»: слева общая картина и восемь ветвей с долей очков, справа — выбранная ветвь: её доля (в своей стране —
/// кнопками) и семь технологий по порядку: что освоено, что изучается, что можно взять в приоритет.
/// </summary>
public partial class ScienceScreen : SheetScreen
{
    public const string Overview = "overview";

    GameData _data = null!;
    VBoxContainer _list = null!;
    VBoxContainer _page = null!;
    ScrollContainer _pageScroll = null!;
    string? _countryId;
    /// <summary>Что открыто справа: overview или id ветви.</summary>
    string _open = Overview;
    string? _shown;
    ScienceSnapshot? _science;
    WorldSnapshot? _snapshot;
    bool _player;

    /// <summary>Страна, ветвь, на сколько изменить её долю.</summary>
    public event Action<string, string, double>? AllocationChanged;
    /// <summary>Страна, технология (null — снять приоритет).</summary>
    public event Action<string, string?>? PriorityChosen;

    public string? CountryId => _countryId;

    public void Setup(GameData data)
    {
        _data = data;
        InitSheet(data, "science");
        var split = Split();
        split.AddChild(Kit.Scroll(380, 1, out _list));
        split.AddChild(new VSeparator());
        _pageScroll = Kit.Scroll(0, 14, out _page);
        split.AddChild(_pageScroll);
    }

    public void ShowCountry(string countryId, WorldSnapshot snapshot)
    {
        _countryId = countryId;
        _shown = null;
        Appear(() => Refresh(snapshot));
    }

    /// <summary>Открыть страницу: overview или ветвь по id.</summary>
    public void Open(string page)
    {
        _open = page;
        _pageScroll.ScrollVertical = 0;
        Render();
    }

    public void Refresh(WorldSnapshot snapshot)
    {
        if (_countryId == null || !snapshot.Countries.TryGetValue(_countryId, out var country) || country.Science is not { } science)
            return;
        var player = snapshot.PlayerCountry == _countryId;
        // Перерисовываем, только когда что-то изменилось: месяц, распределение, приоритет, освоенное.
        var signature = $"{snapshot.Date:yyyy-MM}|{player}|{science.Priority}|{string.Join(",", science.Allocation.Select(a => a.ToString("F3")))}|{science.Researched.Count}";
        if (signature == _shown)
            return;
        (_shown, _science, _snapshot, _player) = (signature, science, snapshot, player);
        Info = (player ? "" : _data.Countries.Countries.First(c => c.Id == _countryId).ShortName + ". ") +
               $"Освоено {science.Researched.Count} технологий из {_data.Science.Technologies.Count}" + (player ? "" : ". Это не ваша страна, можно только смотреть");
        Render();
    }

    List<TechnologyRecord> Techs(string branch) => _data.Science.Technologies.Where(t => t.Branch == branch).OrderBy(t => t.Tier).ToList();

    void Render()
    {
        if (_science is not { } science || _snapshot is not { } snapshot)
            return;
        Kit.Clear(_list);
        _list.AddChild(Kit.ListRow("Общая картина", () => Open(Overview), _open == Overview));
        _list.AddChild(new HSeparator());
        var branches = _data.Science.Branches;
        for (var k = 0; k < branches.Count; k++)
        {
            var id = branches[k].Id;
            var techs = Techs(id);
            var row = Kit.ListRow(() => Open(id), _open == id, 7);
            var line = Kit.Row(10);
            row.Body.AddChild(line);
            var text = Kit.Column(0);
            line.AddChild(text);
            text.AddChild(Kit.Line(branches[k].Name, 17, null, UiTheme.Medium));
            text.AddChild(Kit.Line(techs.Any(t => t.Id == science.Priority) ? "приоритет" : $"освоено {techs.Count(t => science.Researched.Contains(t.Id))} из {techs.Count}", Kit.Note,
                techs.Any(t => t.Id == science.Priority) ? UiTheme.Accent : UiTheme.TextMuted));
            line.AddChild(Kit.Value(Fmt.Value("percent", science.Allocation[k] * 100), null, 17));
            row.TooltipText = branches[k].Name;
            row.PassMouse();
            _list.AddChild(row);
        }
        Kit.Clear(_page);
        if (branches.FirstOrDefault(b => b.Id == _open) is { } branch)
            RenderBranch(branch, science, snapshot);
        else
            RenderOverview(science);
    }

    void RenderOverview(ScienceSnapshot science)
    {
        _page.AddChild(Kit.Title("Общая картина"));
        var facts = Kit.Row(28);
        _page.AddChild(facts);
        facts.AddChild(Kit.Fact("Очки исследований", Fmt.Number(science.Points, 2) + "% ВВП", "в год"));
        facts.AddChild(Kit.Fact("Тратит государство", Fmt.Number(science.Government, 2) + "% ВВП", "статья бюджета «Наука»"));
        facts.AddChild(Kit.Fact("Тратит бизнес", Fmt.Number(science.Private, 2) + "% ВВП"));
        facts.AddChild(Kit.Fact("Отдача учёных", Fmt.Value("percent", science.Efficiency * 100), "от начала игры", tooltip: "Зависит от числа специалистов, качества образования и свобод."));
        facts.AddChild(Kit.Fact("Утечка мозгов", Fmt.Value("percent", science.Drain * 100), "в год", science.Drain > 0.005 ? UiTheme.Critical : null));
        _page.AddChild(new HSeparator());
        RenderPriority(science);

        _page.AddChild(Kit.Heading("Что изучают сейчас"));
        var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 44);
        grid.AddThemeConstantOverride("v_separation", 10);
        _page.AddChild(grid);
        foreach (var branch in _data.Science.Branches)
        {
            var techs = Techs(branch.Id);
            if (techs.FirstOrDefault(t => !science.Researched.Contains(t.Id)) is not { } next)
                continue;
            var target = techs.FirstOrDefault(t => !science.Researched.Contains(t.Id) && science.Progress?.ContainsKey(t.Id) == true && science.YearsLeft?.ContainsKey(t.Id) == true);
            grid.AddChild(Kit.ActionRow((target ?? next).Name, branch.Name,
                Kit.Value(target != null ? Years(science.YearsLeft![target.Id]) : "ждёт", target != null ? UiTheme.TextSecondary : UiTheme.TextMuted)));
        }
        _page.AddChild(Kit.Muted("Освоить то, что уже есть у многих стран, дешевле. Открыть новое дорого, зато даёт преимущество, пока технологию не освоят другие."));
    }

    void RenderPriority(ScienceSnapshot science)
    {
        if (science.Priority is not { } id || _data.Science.Technologies.FirstOrDefault(t => t.Id == id) is not { } tech)
        {
            _page.AddChild(Kit.ActionRow("Приоритета нет", _player ? "Откройте ветвь слева и выберите технологию: на неё пойдёт половина всех очков." : "Очки делятся по ветвям.", null));
            return;
        }
        var years = science.YearsLeft?.GetValueOrDefault(id);
        _page.AddChild(Kit.ActionRow($"Приоритет: {tech.Name}", $"На неё идёт половина всех очков. Готово {Fmt.Value("percent", (science.Progress?.GetValueOrDefault(id) ?? 0) * 100)}" +
                                     (years is { } y ? $", осталось {Years(y)}." : "."),
            _player ? Kit.Push("Снять приоритет", () => PriorityChosen?.Invoke(_countryId!, null)) : null, UiTheme.Accent));
    }

    void RenderBranch(BranchRecord branch, ScienceSnapshot science, WorldSnapshot snapshot)
    {
        var index = _data.Science.Branches.ToList().IndexOf(branch);
        var top = Kit.Row(12);
        _page.AddChild(top);
        top.AddChild(Kit.Title(branch.Name));
        top.AddChild(Kit.Value("Доля очков", UiTheme.TextSecondary, 17));
        if (_player)
            top.AddChild(Kit.Push("−", () => AllocationChanged?.Invoke(_countryId!, branch.Id, -0.05), 44));
        var share = Kit.Value(Fmt.Value("percent", science.Allocation[index] * 100), null, 20, 78);
        share.HorizontalAlignment = HorizontalAlignment.Center;
        top.AddChild(share);
        if (_player)
            top.AddChild(Kit.Push("+", () => AllocationChanged?.Invoke(_countryId!, branch.Id, 0.05), 44));
        var grid = new GridContainer { Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 12);
        grid.AddThemeConstantOverride("v_separation", 12);
        _page.AddChild(grid);
        foreach (var tech in Techs(branch.Id))
            grid.AddChild(Card(tech, science, snapshot.Adoption.GetValueOrDefault(tech.Id)));
    }

    Control Card(TechnologyRecord tech, ScienceSnapshot science, double adoption)
    {
        var done = science.Researched.Contains(tech.Id);
        var open = !done && science.Progress?.ContainsKey(tech.Id) == true;
        var priority = tech.Id == science.Priority;
        var progress = science.Progress?.GetValueOrDefault(tech.Id) ?? 0;
        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.Fill };
        var box = Kit.CardBox(16, 14);
        if (done)
            box.BgColor = new Color(UiTheme.Good, 0.12f);
        if (priority)
        {
            box.BorderColor = UiTheme.Accent;
            box.SetBorderWidthAll(2);
        }
        card.AddThemeStyleboxOverride("panel", box);
        var column = Kit.Column(4);
        card.AddChild(column);
        column.AddChild(Kit.Wrapped(tech.Name, 17, done || open ? null : UiTheme.TextSecondary, UiTheme.SemiBold));
        column.AddChild(done ? Kit.Wrapped("освоена", Kit.Note, UiTheme.Good)
            : open ? Kit.Wrapped((progress > 0.005 ? $"готово {Fmt.Value("percent", progress * 100)}" : "можно изучать") +
                                 (science.YearsLeft?.TryGetValue(tech.Id, out var years) == true ? ", " + Years(years) : ""), Kit.Note, UiTheme.Accent)
            : Kit.Muted("сначала " + string.Join(", ", (tech.Requires ?? []).Where(r => !science.Researched.Contains(r))
                .Select(r => "«" + _data.Science.Technologies.First(t => t.Id == r).Name + "»").DefaultIfEmpty("предыдущая"))));
        var text = Kit.Muted(tech.Description);
        text.SizeFlagsVertical = SizeFlags.ExpandFill;
        text.TooltipText = adoption > 0 ? $"Освоена у {Fmt.Value("percent", adoption * 100)} мира" : "Пока не открыта никем";
        text.MouseFilter = MouseFilterEnum.Pass;
        column.AddChild(text);
        if (_player && open)
        {
            var button = Kit.Push(priority ? "Снять приоритет" : "В приоритет", () => PriorityChosen?.Invoke(_countryId!, priority ? null : tech.Id));
            button.SizeFlagsHorizontal = SizeFlags.Fill;
            column.AddChild(button);
        }
        return card;
    }

    static string Years(double years) => years < 1 ? "меньше года" : years > 60 ? "больше 60 лет" : "≈ " + Fmt.Plural((long)Math.Round(years), "год", "года", "лет");
}
