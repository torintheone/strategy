using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Government;
using Politeconomy.Sim.Laws;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Politics;

/// <summary>Заметный человек партии: роль, имя, пол, возраст и номер, по которому подбирается портрет.</summary>
public sealed record PartyFigure(string Role, string Name, bool Female, int Age, int Seed);

/// <summary>Как фракция партии отнесётся к замене нынешнего варианта закона на Variant: Support — одобрение её избирателей, 0–1.</summary>
public sealed record PartyLawView(LawRecord Law, LawVariantRecord Variant, double Support);

/// <summary>
/// Партия понятными словами: за что она, какие законы поддержит и кто в её команде. Только читает снимок мира и
/// ничего не меняет, случайные числа партии не трогает. MODEL.md, «Страница партии».
/// </summary>
public static class PartyProfile
{
    /// <summary>Взгляд дальше этого от середины — уже позиция, ближе — «золотая середина» (как в CharactersModel.ViewWords).</summary>
    const double Moderate = 20;
    /// <summary>С какого одобрения избирателей фракция считается сторонником закона; противники — симметрично.</summary>
    public const double For = 0.6;
    /// <summary>Сколько лет человек остаётся на своём месте в партии.</summary>
    const int Term = 8;

    /// <summary>За что партия — по фразе на каждую ось взглядов.</summary>
    public static IReadOnlyList<string> Stands(GameData data, IReadOnlyList<double> position) =>
        data.Parties.Axes.Select((axis, a) => position[a] <= -Moderate ? axis.LowAnswer : position[a] >= Moderate ? axis.HighAnswer : axis.CenterAnswer).ToList();

    /// <summary>
    /// Законы, замену которых избиратели партии одобрят больше всего (support) или меньше всего: не больше count, по одному
    /// варианту на закон. Законы военного времени не показываются: в мирное время их не вносят.
    /// </summary>
    public static IReadOnlyList<PartyLawView> Laws(GameData data, IReadOnlyDictionary<string, string> current, PartySnapshot party, bool support, int count)
    {
        var views = new List<PartyLawView>();
        foreach (var law in data.Laws.Laws)
        {
            if (law.Wartime || !current.TryGetValue(law.Id, out var now))
                continue;
            var options = law.Variants.Where(v => v.Id != now)
                .Select(v => new PartyLawView(law, v, Legislation.PartySupport(data, law, now, v.Id, party.Voters)))
                .Where(v => support ? v.Support >= For : v.Support <= 1 - For);
            if ((support ? options.MaxBy(v => v.Support) : options.MinBy(v => v.Support)) is { } best)
                views.Add(best);
        }
        return views.OrderByDescending(v => support ? v.Support : -v.Support).ThenBy(v => v.Law.Id, StringComparer.Ordinal).Take(count).ToList();
    }

    /// <summary>
    /// Команда партии кроме лидера. Люди выводятся из id партии и года, поэтому не хранятся в сохранении и у всех одни и те же;
    /// раз в <see cref="Term"/> лет место занимает новый человек (у разных мест — в разные годы).
    /// </summary>
    public static IReadOnlyList<PartyFigure> Figures(GameData data, CountrySnapshot country, PartySnapshot party, int year)
    {
        var figures = new List<PartyFigure>();
        foreach (var place in data.Parties.Figures)
        {
            if (place.Seats && party.Seats == 0)
                continue;
            var shift = (int)(Hash($"{party.Id}/{place.Id}") % Term);
            var turn = (year + shift) / Term;
            var seed = Hash($"{party.Id}/{place.Id}/{turn}");
            var r = new DeterministicRandom(seed);
            var share = data.GovernmentBalance.FemaleShare;
            var female = r.Chance(share[Math.Clamp((int)country.Income, 0, share.Count - 1)]);
            var ages = data.GovernmentBalance.MinisterAge;
            var age = r.Next(ages[0], ages[1] + 1) + (year + shift) % Term;
            figures.Add(new PartyFigure(place.Role, CharacterFactory.RandomName(data, country.Id, female, r), female, age, (int)(seed & 0x7FFFFFFF)));
        }
        return figures;
    }

    static ulong Hash(string text)
    {
        var h = 14695981039346656037UL;
        foreach (var ch in text)
            h = (h ^ ch) * 1099511628211UL;
        return h;
    }
}
