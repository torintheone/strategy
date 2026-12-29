using Godot;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Portraits;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Страница партии: эмблема и полное название, чего она хочет простыми словами, люди партии с портретами, какие законы
/// поддержит и каким помешает, кто за неё голосует. И страница «Сравнить партии»: все на одной схеме.
/// </summary>
public partial class PoliticsScreen
{
    /// <summary>Сколько людей партии показывать: остальные министры — строкой «и ещё…».</summary>
    const int PeopleShown = 6;
    const int LawsShown = 3;

    /// <summary>Что показано на странице партии — для дымового теста.</summary>
    public (int People, int Stands, int Laws) ShownParty { get; private set; }

    void RenderParty(CountrySnapshot country, PoliticsSnapshot p, PartySnapshot party)
    {
        var family = _data.Family(party.Family);
        var head = Kit.Row(18);
        _page.AddChild(head);
        head.AddChild(new PartyBadge(party, 64));
        var titles = Kit.Column(0, 4);
        titles.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        head.AddChild(titles);
        titles.AddChild(Kit.Title(party.Name));
        var status = party.Head ? "партия главы" : party.Ruling ? "в правящей коалиции" : party.Loyal ? "лояльная оппозиция" : "в оппозиции";
        titles.AddChild(Kit.Muted((party.Power ? $"{family.Name}. " : $"{family.Name}, {status}. ") + $"Основана в {party.Founded} году."));
        head.AddChild(Kit.Fact("В опросах", Fmt.Value("percent", Published(party) * 100), tooltip: "Доля среди тех, кто уже решил, за кого голосовать"));
        var seats = country.Government?.Parliament.Seats ?? 0;
        head.AddChild(Kit.Fact("Мест в парламенте", seats > 0 ? $"{Fmt.Number(party.Seats, 0)} из {Fmt.Number(seats, 0)}" : "нет"));
        _page.AddChild(Kit.Wrapped(family.About, 18));

        var people = RenderPeople(country, party);
        var columns = Kit.Row(44);
        _page.AddChild(columns);
        var views = Kit.Column(8, 5);
        columns.AddChild(views);
        views.AddChild(Kit.Heading("За что выступает"));
        var stands = PartyProfile.Stands(_data, party.Position);
        var mean = Mean(p);
        for (var a = 0; a < stands.Count; a++)
        {
            views.AddChild(Kit.Wrapped(stands[a]));
            var scale = new AxisScale { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            scale.Show(_data.Parties.Axes[a], party.Position[a], UiTheme.Hex(party.Color), mean[a]);
            views.AddChild(scale);
        }
        views.AddChild(Kit.Muted("Бледная точка — средние взгляды людей в стране."));

        var right = Kit.Column(6, 5);
        columns.AddChild(right);
        var laws = RenderPartyLaws(country, party, right);
        right.AddChild(Kit.Heading("Кто за неё голосует, %"));
        var classes = _data.Classes.Classes;
        foreach (var k in Enumerable.Range(0, Math.Min(classes.Count, party.Voters.Count)).OrderByDescending(k => party.Voters[k]).Take(4))
        {
            var meter = new Meter();
            meter.Show(classes[k].ShortName ?? classes[k].Name, party.Voters[k] * 100, UiTheme.Hex(classes[k].Color));
            right.AddChild(meter);
        }
        ShownParty = (people, stands.Count, laws);
    }

    /// <summary>Люди партии: лидер, её министры и те, кто ведёт партийные дела. Лидер и министры открывают своё досье.</summary>
    int RenderPeople(CountrySnapshot country, PartySnapshot party)
    {
        var caption = Kit.Row(12);
        caption.AddChild(Kit.Heading("Люди партии"));
        _page.AddChild(caption);
        var grid = new GridContainer { Columns = 3, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 12);
        grid.AddThemeConstantOverride("v_separation", 8);
        _page.AddChild(grid);
        var faces = new HashSet<string>(StringComparer.Ordinal);
        var shown = 0;

        void Card(string name, string role, Action<Portrait> face, int? person)
        {
            shown++;
            var card = new CardButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, Disabled = person == null, TooltipText = person == null ? "" : "Открыть досье" };
            card.Setup(padH: 8, padV: 6, radius: 12, flat: true);
            if (person == null)
                card.MouseDefaultCursorShape = CursorShape.Arrow;
            foreach (var state in new[] { "normal", "disabled" })
                card.AddThemeStyleboxOverride(state, Kit.CardBox(0, 0));
            var row = Kit.Row(12);
            card.Body.AddChild(row);
            var portrait = new Portrait { CustomMinimumSize = new Vector2(66, 86) };
            face(portrait);
            row.AddChild(portrait);
            var text = Kit.Column(0);
            text.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            row.AddChild(text);
            text.AddChild(Kit.Line(name, 17, null, UiTheme.SemiBold));
            var line = Kit.Wrapped(role, Kit.Note, UiTheme.TextMuted);
            line.MaxLinesVisible = 2;
            text.AddChild(line);
            card.PassMouse();
            if (person is { } id)
                card.Pressed += () => Kit.Later(() => PersonRequested?.Invoke(country.Id, id));
            grid.AddChild(card);
        }

        var government = country.Government;
        if ((party.Leader ?? (party.Head ? government?.Leader : null)) is { } leader)
            Card(leader.Name, (party.Head ? $"Лидер партии и {government!.LeaderTitle.ToLowerInvariant()}" : "Лидер партии") + $", {Fmt.Age(leader.Age)}", x =>
            {
                x.Show(country.Id, country.System, party.Head ? null : "", leader);
                if (x.PictureId is { } id)
                    faces.Add(id);
            }, leader.Id);

        var ministers = (government?.Ministers ?? []).Where(m => m.Person.Party == party.Id && m.Person.Id != party.Leader?.Id).ToList();
        // У партии без министров — вся её команда; у правящей место в сетке делят с министрами.
        var figures = PartyProfile.Figures(_data, country, party, _date.Year).Take(ministers.Count > 0 ? 2 : PeopleShown - 1).ToList();
        // Первыми — министры с разными лицами: портретов на регион немного, и одинаковые рядом сбивают с толку.
        var looks = new HashSet<string?>(faces);
        var ordered = ministers.OrderBy(m => looks.Add(Portrait.Data == null ? null
            : PortraitModel.Pick(Portrait.Data, country.Id, PortraitModel.Role(country.System, m.Post), m.Person.Female, m.Person.Age, m.Person.Id)) ? 0 : 1).ToList();
        foreach (var m in ordered.Take(PeopleShown - 1 - figures.Count))
            Card(m.Person.Name, _data.Government.Posts.First(x => x.Id == m.Post).Name, x =>
            {
                x.Show(country.Id, country.System, m.Post, m.Person);
                if (x.PictureId is { } id)
                    faces.Add(id);
            }, m.Person.Id);
        foreach (var f in figures)
            Card(f.Name, $"{f.Role}, {Fmt.Age(f.Age)}", x =>
            {
                // Портретов на регион немного: чтобы на одной странице не было двух одинаковых лиц, пробуем соседние номера.
                for (var i = 0; i < 12; i++)
                {
                    x.Show(country.Id, PortraitRoles.Politician, f.Female, f.Age, f.Seed ^ i);
                    if (x.PictureId == null || faces.Add(x.PictureId))
                        break;
                }
            }, null);
        var more = ministers.Count - (PeopleShown - 1 - figures.Count);
        if (more > 0)
            caption.AddChild(Kit.Line($"и ещё {Fmt.Plural(more, "министр", "министра", "министров")} на вкладке «Правительство»", Kit.Note, UiTheme.TextMuted));
        return shown;
    }

    /// <summary>Какие законы партия поддержит и каким помешает; щелчок открывает закон с этим вариантом.</summary>
    int RenderPartyLaws(CountrySnapshot country, PartySnapshot party, VBoxContainer box)
    {
        if (country.Laws?.Current is not { } current)
            return 0;
        var count = 0;
        foreach (var support in new[] { true, false })
        {
            var laws = PartyProfile.Laws(_data, current, party, support, LawsShown);
            if (laws.Count == 0)
                continue;
            box.AddChild(Kit.Heading(support ? "Проголосует за законы" : "Будет против"));
            foreach (var v in laws)
            {
                count++;
                var (law, variant) = (v.Law.Id, v.Variant.Id);
                var row = Kit.ListRow(() => LawRequested?.Invoke(country.Id, law, variant), false, 3);
                var line = Kit.Row(10);
                row.Body.AddChild(line);
                line.AddChild(Kit.Dot((support ? UiTheme.Good : UiTheme.Critical).ToHtml(false), 10));
                line.AddChild(Kit.Line($"{v.Law.Name}: {v.Variant.Name.ToLowerInvariant()}"));
                row.TooltipText = $"{v.Law.Name}: {v.Variant.Name.ToLowerInvariant()}\nЗа — {Fmt.Value("percent", v.Support * 100)} её избирателей. Щелчок — открыть закон";
                row.PassMouse();
                box.AddChild(row);
            }
        }
        return count;
    }

    void RenderCompare(PoliticsSnapshot p)
    {
        _page.AddChild(Kit.Title("Сравнить партии"));
        _page.AddChild(Kit.Muted("Чем крупнее эмблема, тем популярнее партия. Серый кружок — средние взгляды людей: рядом с ним проще собрать голоса."));
        var row = Kit.Row(28);
        _page.AddChild(row);
        var plane = new PartyPlane { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 5 };
        plane.Show(_data, p.Parties.Select(x => (x, Published(x))).ToList(), Mean(p));
        plane.PartyPressed += Open;
        row.AddChild(plane);
        var list = Kit.Column(6, 3);
        row.AddChild(list);
        list.AddChild(Kit.Heading("Коротко о каждой"));
        foreach (var party in p.Parties.OrderByDescending(Published))
        {
            var id = party.Id;
            var item = Kit.ListRow(() => Open(id), false);
            var line = Kit.Row(10);
            item.Body.AddChild(line);
            line.AddChild(new PartyBadge(party, 28));
            var text = Kit.Column(0);
            line.AddChild(text);
            text.AddChild(Kit.Line(party.Name, Kit.Body, null, UiTheme.Medium));
            var words = Sim.Statistics.CharactersModel.ViewWords(party.Position);
            text.AddChild(Kit.Line(words.Count == 0 ? "взгляды умеренные" : string.Join(", ", words), Kit.Note, UiTheme.TextMuted));
            item.PassMouse();
            list.AddChild(item);
        }
    }
}
