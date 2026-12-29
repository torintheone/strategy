using Godot;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Regions;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>Беды на экране «Регионы»: где закрывают заводы и где протесты, по всей стране и в одном регионе.</summary>
public partial class RegionsScreen
{
    public event Action<int>? ClosureRequested;
    /// <summary>Страна и протест.</summary>
    public event Action<string, int>? ProtestRequested;

    string Trouble(RegionsSnapshot? room, CountrySnapshot country) =>
        string.Join(',', room?.Closures.Select(x => $"{x.Id}{x.Decision}{x.Announced}") ?? []) + '|'
        + string.Join(',', country.Politics?.Protests?.Select(p => $"{p.Id}/{p.Stage}/{p.Answered}/{string.Join('+', p.Regions)}") ?? []);

    IEnumerable<ProtestSnapshot> Protests(string region) => (_country.Politics?.Protests ?? []).Where(p => p.Regions.Contains(region)).OrderByDescending(p => p.Stage);

    /// <summary>Пометка в списке регионов: что там случилось.</summary>
    string TroubleMark(RegionLife r) => _room?.Closures.FirstOrDefault(x => x.Region == r.Id && x.Decision == null) is { } closure ? $"закрывают {closure.Object}"
        : Protests(r.Id).FirstOrDefault() is { } protest ? protest.StageName : "";

    void RenderTroubles()
    {
        var protests = (_country.Politics?.Protests ?? []).Where(p => p.Regions.Count > 0).OrderByDescending(p => p.Stage).ToList();
        var closures = _room?.Closures ?? [];
        if (protests.Count == 0 && closures.Count == 0)
            return;
        _page.AddChild(Kit.Heading("Где неспокойно"));
        foreach (var x in closures)
            _page.AddChild(ClosureRow(x, $"{_records[x.Region].Name}: "));
        foreach (var p in protests)
            _page.AddChild(ProtestRow(p, TroubleText.Where(_data, _world!, p)));
    }

    void RenderTroubles(RegionLife r)
    {
        var protests = Protests(r.Id).ToList();
        var closures = (_room?.Closures ?? []).Where(x => x.Region == r.Id).ToList();
        if (protests.Count == 0 && closures.Count == 0)
            return;
        _page.AddChild(Kit.Heading("Что случилось"));
        foreach (var x in closures)
            _page.AddChild(ClosureRow(x, ""));
        foreach (var p in protests)
            _page.AddChild(ProtestRow(p, TroubleText.Here(_data, p, r.Id) + (_room != null && p.Regions[0] == r.Id ? " Помощь этому региону остудит протест." : "")));
    }

    HBoxContainer ClosureRow(ClosureSnapshot x, string place)
    {
        var title = place + (place.Length > 0 ? x.Kind + " компании " + Fmt.Quote(x.Name) : TroubleText.Plant(x));
        if (x.Decision == null)
        {
            var id = x.Id;
            return Kit.ActionRow(title, $"Хозяин хочет закрыть предприятие, без работы останутся {Fmt.People(x.Jobs)} человек. Решить нужно до {Fmt.Date(x.Deadline)}.",
                Kit.Push("Решить", () => ClosureRequested?.Invoke(id), 140, primary: true), UiTheme.Critical);
        }
        var closed = _data.RegionEconomy.Closures.Choices.First(c => c.Id == x.Decision).Jobs > 0;
        return Kit.ActionRow(title, $"{(closed ? "Закрыто, людей переучивают" : "Работает на деньги бюджета")} до {Fmt.Date(x.Until!.Value)}. Стоит {Yearly(x.Cost)}.", null);
    }

    HBoxContainer ProtestRow(ProtestSnapshot p, string where)
    {
        Button? answer = null;
        if (_room != null)
        {
            var id = p.Id;
            answer = Kit.Push(p.Answered ? "Уже ответили" : "Ответить", () => ProtestRequested?.Invoke(_countryId!, id), 140);
            answer.Disabled = p.Answered;
            answer.TooltipText = p.Answered ? "На протест можно ответить раз в месяц" : "Уступить, договориться, промолчать или разогнать";
        }
        return Kit.ActionRow($"{_data.Classes.Classes[p.Class].Name}: {p.StageName}", $"{char.ToUpperInvariant(p.CauseText[0])}{p.CauseText[1..]}. {where}", answer,
            p.Stage >= 3 ? UiTheme.Critical : p.Stage >= 2 ? UiTheme.Accent : null);
    }

    /// <summary>Чужая страна тоже помогает своим регионам: видно, где и чем.</summary>
    void RenderForeignHelp(string? region)
    {
        var help = _world!.RegionPrograms.Where(p => region != null ? p.Region == region : _regions.Any(r => r.Id == p.Region)).ToList();
        if (_room != null || help.Count == 0)
            return;
        _page.AddChild(Kit.Heading("Правительство помогает"));
        foreach (var p in help)
        {
            var record = _data.RegionEconomy.Programs.First(x => x.Id == p.Program);
            _page.AddChild(Kit.ActionRow(region != null ? record.Name : $"{_records[p.Region].Name}: {record.Name.ToLowerInvariant()}", Running(p), null));
        }
    }
}
