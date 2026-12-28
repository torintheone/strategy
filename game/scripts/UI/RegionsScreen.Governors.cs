using Godot;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Regions;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>Губернаторы на экране «Регионы»: кто с вами и кто против, что просят, разговоры и замена.</summary>
public partial class RegionsScreen
{
    /// <summary>Регион и разговор (governors.json → talks).</summary>
    public event Action<string, string>? TalkChosen;
    public event Action<string>? WishRefused;
    public event Action<string>? CandidatesRequested;
    /// <summary>Регион и номер кандидата; −1 — оставить прежнего.</summary>
    public event Action<string, int>? AppointChosen;
    public event Action<string, string>? PartyRequested;

    static string Governors(RegionsSnapshot? room) => room == null ? "" : string.Join(',', room.Governors.Values.Select(g =>
        $"{g.Person.Id}{g.Person.Loyalty:F1}{g.Rebel}{g.Wish?.Id}{g.Candidates.Count}{g.WhyNoReplace}"));

    // --- Вся страна

    void RenderGovernors()
    {
        var all = _room!.Governors.Values.ToList();
        if (all.Count == 0)
            return;
        _page.AddChild(Kit.Heading("Губернаторы"));
        var rebels = all.Where(g => g.Rebel).ToList();
        _page.AddChild(Kit.Muted((all[0].Election == null ? "Их назначаете вы." : "Их выбирают жители регионов.") + " Порядок задаёт закон «Местная власть». "
            + $"Верны вам {all.Count(g => !g.Rebel && g.Person.Loyalty >= 50)} из {all.Count}, выступают против {rebels.Count}."));
        foreach (var g in rebels.Concat(all.Where(g => g.Wish != null && !g.Rebel)))
        {
            var id = g.Region;
            var text = g.Wish is { } wish ? $"{Fmt.Quote(GovernorModel.Wish(_data, wish).Text.TrimEnd('.'))}. Ждёт до {Fmt.Date(wish.Until)}." : "Выступает против вас: настроение там хуже, помощь доходит не вся.";
            _page.AddChild(Kit.ActionRow($"{_records[id].Name}: {g.Person.Name}", text, Kit.Push("Открыть", () => Open(id)), g.Rebel ? UiTheme.Critical : null));
        }
    }

    // --- Один регион

    void RenderGovernor(RegionLife r, GovernorSnapshot g)
    {
        _page.AddChild(Kit.Heading("Губернатор"));
        var columns = Kit.Row(44);
        _page.AddChild(columns);
        var left = Kit.Column(8);
        columns.AddChild(left);
        left.AddChild(Head(g.Person));
        if (_country.Politics?.Party(g.Person.Party) is { } party)
            left.AddChild(PartyBadge.Link(party, () => PartyRequested?.Invoke(_countryId!, party.Id)));
        foreach (var (label, value, color) in Qualities(g.Person))
        {
            var meter = new Meter();
            meter.Show(label, value, color);
            left.AddChild(meter);
        }
        left.AddChild(Kit.Wrapped(GovernorText.Quality(g.Quality) + ".", Kit.Body, g.Quality < 0.8 ? UiTheme.Critical : null));
        if (g.Rebel)
            left.AddChild(Kit.Wrapped("Выступает против вас. Успокоится, когда верность вырастет.", Kit.Body, UiTheme.Critical));
        if (g.Election is { } election)
            left.AddChild(Kit.Muted($"Выборы губернатора {Fmt.Date(election)}, шанс остаться {Fmt.Number(g.StayChance * 100, 0)}%."));

        var right = Kit.Column(12);
        columns.AddChild(right);
        if (g.Candidates.Count > 0)
        {
            RenderCandidates(right, r.Id, g);
            return;
        }
        if (g.Wish is { } wish)
            RenderWish(right, r.Id, wish);
        foreach (var talk in _data.Governors.Talks)
        {
            // Разговор о выборах есть только там, где губернаторов выбирают.
            if (talk.Elected && g.Election == null)
                continue;
            var id = talk.Id;
            var why = g.WhyNoTalk[id];
            var button = Kit.Push("Поговорить", () => TalkChosen?.Invoke(r.Id, id), 120);
            button.Disabled = why != null;
            right.AddChild(Kit.ActionRow(talk.Name, why ?? $"{talk.Text}: {GovernorText.Gains(talk)}.", button));
        }
        var replace = Kit.Push("Сменить", () => CandidatesRequested?.Invoke(r.Id), 120, critical: true);
        replace.Disabled = g.WhyNoReplace != null;
        right.AddChild(Kit.ActionRow("Отправить в отставку", g.WhyNoReplace ?? "Выберете одного из трёх кандидатов. "
            + (g.Upset >= 0.5 ? $"Жители губернатора любят: настроение {Fmt.Signed(-g.Upset, 0)}." : "Жители не расстроятся."), replace));
    }

    HBoxContainer Head(CharacterSnapshot person)
    {
        var row = Kit.Row(16);
        var portrait = new Portrait { CustomMinimumSize = new Vector2(84, 108), SizeFlagsVertical = SizeFlags.ShrinkBegin };
        portrait.Show(_countryId!, _country.System, "", person);
        row.AddChild(portrait);
        var text = Kit.Column(2);
        text.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(text);
        text.AddChild(Kit.Wrapped(person.Name, 19, null, UiTheme.SemiBold));
        text.AddChild(Kit.Muted($"{Fmt.Age(person.Age)}, на посту с {Fmt.Date(person.Since)}"));
        var traits = _data.Government.Traits.Where(t => person.Traits.Contains(t.Id)).ToList();
        if (traits.Count > 0)
            text.AddChild(Kit.Hint(Kit.Wrapped(string.Join(", ", traits.Select(t => t.Name))), string.Join('\n', traits.Select(t => $"{t.Name}: {t.Description}"))));
        return row;
    }

    static (string Label, double Value, Color Color)[] Qualities(CharacterSnapshot p) =>
    [
        ("Верность вам", p.Loyalty, p.Loyalty < 35 ? UiTheme.Critical : UiTheme.Info), ("Способности", p.Competence, UiTheme.Accent),
        ("Честность", 100 - p.Corruption, UiTheme.Good), ("Любовь жителей", p.Popularity, UiTheme.TextSecondary),
    ];

    void RenderWish(VBoxContainer box, string region, GovernorWish wish)
    {
        var record = GovernorModel.Wish(_data, wish);
        var buttons = Kit.Row(8);
        var (name, act, why) = record.Kind switch
        {
            "visit" => ("Поехать", (Action)(() => VisitChosen?.Invoke(region)), _room!.WhyNoVisit),
            "factory" => ("Построить", () => BuildRequested?.Invoke(region), null),
            _ => ("Помочь", () => HelpChosen?.Invoke(region, record.Program!, true), _room!.WhyNoProgram(_data, region, record.Program!)),
        };
        var yes = Kit.Push(name, act, 110, primary: true);
        yes.Disabled = why != null;
        buttons.AddChild(yes);
        buttons.AddChild(Kit.Push("Отказать", () => WishRefused?.Invoke(region), 110));
        var b = _data.GovernorsBalance;
        var cost = record.Kind == "program" && _data.RegionEconomy.Programs.First(p => p.Id == record.Program) is { } program
            ? $" Стоит {Yearly(RegionActions.Cost(_regions.First(r => r.Id == region), program))}." : "";
        box.AddChild(Kit.ActionRow("Просьба: " + Fmt.Quote(record.Text.TrimEnd('.')), $"{(why == null ? "" : why + " ")}Ждёт до {Fmt.Date(wish.Until)}.{cost} "
            + $"Верность: выполнить {Fmt.Signed(b.WishGranted, 0)}, отказать {Fmt.Signed(b.WishRefused, 0)}, промолчать {Fmt.Signed(b.WishIgnored, 0)}.", buttons));
    }

    void RenderCandidates(VBoxContainer box, string region, GovernorSnapshot g)
    {
        box.AddChild(Kit.Heading("Кого назначить"));
        for (var i = 0; i < g.Candidates.Count; i++)
        {
            var (person, quality) = g.Candidates[i];
            var index = i;
            box.AddChild(Kit.ActionRow($"{person.Name}, {Fmt.Age(person.Age)}",
                $"{_country.Politics?.Party(person.Party)?.Name ?? "Без партии"}. Верность {Fmt.Number(person.Loyalty, 0)}, способности {Fmt.Number(person.Competence, 0)}, "
                + $"честность {Fmt.Number(100 - person.Corruption, 0)}, любовь жителей {Fmt.Number(person.Popularity, 0)}. {GovernorText.Quality(quality)}.",
                Kit.Push("Назначить", () => AppointChosen?.Invoke(region, index), 120)));
        }
        box.AddChild(Kit.ActionRow("Оставить прежнего", "Кандидаты уйдут.", Kit.Push("Оставить", () => AppointChosen?.Invoke(region, -1), 120)));
    }
}
