using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Government;

namespace Politeconomy.Sim.Text;

/// <summary>Окружение словами: кто человек, чего хочет, с кем дружит и что будет, если его уволить.</summary>
public static class EntourageText
{
    static PostRecord Post(GameData data, string id) => data.Government.Posts.First(p => p.Id == id);

    /// <summary>Должность: «Министр финансов», «Лидер партии «Союз труда»», «Губернатор: Баия», «Раньше: министр энергетики».</summary>
    public static string Role(GameData data, AssociateSnapshot a, PoliticsSnapshot? politics) => a switch
    {
        { Kind: "party" } => $"Лидер партии {Fmt.Quote(politics?.Party(a.Place)?.Name ?? "")}" + (a.Former is { } post ? $", раньше {Post(data, post).Name.ToLowerInvariant()}" : ""),
        { Kind: "governor" } => $"Губернатор: {data.Regions.Regions.First(r => r.Id == a.Place).Name}",
        { Kind: "former" } => $"Раньше: {Post(data, a.Place).Name.ToLowerInvariant()}",
        { Kind: "candidate" } => $"Кандидат: {Post(data, a.Place).Name.ToLowerInvariant()}",
        _ => Post(data, a.Place).Name,
    };

    /// <summary>Должность одним-двумя словами — подпись под портретом.</summary>
    public static string ShortRole(GameData data, AssociateSnapshot a) => a.Kind switch
    {
        "party" => a.Former != null ? "ушёл от вас" : "лидер партии",
        "governor" => "губернатор",
        "former" => a.Person.Female ? "ушла от вас" : "ушёл от вас",
        _ => Post(data, a.Place).Short,
    };

    /// <summary>Фамилия: по порядку имён в культуре страны.</summary>
    public static string Surname(GameData data, string country, string name)
    {
        var words = name.Split(' ');
        return CharacterFactory.CultureOf(data, country).Order == "family_given" ? words[0] : words[^1];
    }

    /// <summary>Что человек думает о своей цели.</summary>
    public static string Goal(GameData data, AssociateSnapshot a) =>
        data.Entourage.Goal(a.Goal).Text.Replace("{post}", a.GoalPost is { } post ? Post(data, post).Name.ToLowerInvariant() : "");

    /// <summary>Друзья и соперники строками: «Друг: Анна Котова (вместе учились)».</summary>
    public static IReadOnlyList<(string Text, bool Friends)> TieLines(EntourageSnapshot all, int person) =>
        all.TiesOf(person).OrderByDescending(x => x.Tie.Friends)
            .Select(x => ($"{(x.Tie.Friends ? "Друг" : "Соперник")}: {x.Other.Person.Name} ({x.Tie.Text})", x.Tie.Friends)).ToList();

    /// <summary>Что будет, если уволить министра.</summary>
    public static string IfFired(GameData data, EntourageSnapshot all, AssociateSnapshot a, PoliticsSnapshot? politics)
    {
        var parts = new List<string>
        {
            !a.Leaves ? "уйдёт без скандала"
            : a.LeavesTo is { } party && politics?.Party(party)?.Name is { } name ? $"уйдёт в оппозицию ({Fmt.Quote(name)}) и запомнит обиду"
            : "останется в политике и будет критиковать вас",
        };
        var friends = all.TiesOf(a.Person.Id).Count(x => x.Tie.Friends && x.Other.Kind is ("minister" or "governor"));
        if (friends > 0)
            parts.Add($"{Fmt.Plural(friends, "друг", "друга", "друзей")} {(friends == 1 ? "обидится" : "обидятся")} на вас");
        return "Если уволить: " + string.Join(", ", parts) + ".";
    }

    /// <summary>Как команда влияет на одобрение.</summary>
    public static string Team(double team) => Math.Abs(team) < 0.05 ? "Команда не меняет одобрение"
        : $"Команда {(team > 0 ? "прибавляет" : "отнимает")} {Fmt.Number(Math.Abs(team), 1)} п.{Fmt.Nbsp}п. одобрения";

    /// <summary>Обида словами.</summary>
    public static string Grudge(double grudge) => grudge switch
    {
        <= 0 => "обиды нет",
        <= 35 => "обида почти забыта",
        <= 60 => "обида сильна",
        _ => "обида очень сильна",
    };
}
