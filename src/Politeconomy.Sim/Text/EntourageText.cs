using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Entourage;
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

    /// <summary>Вероятность целым числом процентов.</summary>
    public static string Percent(double chance) => $"{Fmt.Number(chance * 100, 0)}%";

    /// <summary>Готовность преемника словами.</summary>
    public static string Ready(double ready) => ready switch
    {
        < 40 => "ещё не готов",
        < 70 => "почти готов",
        _ => "готов править",
    };

    /// <summary>О чём интрига: кто, против кого, сколько времени есть.</summary>
    public static string Intrigue(GameData data, EntourageSnapshot all, IntrigueSnapshot x)
    {
        string Names(IEnumerable<int> ids) => string.Join(", ", ids.Select(id => all.Find(id)?.Person.Name).OfType<string>());
        return x.Kind switch
        {
            Entourage.Intrigue.Plot => data.Entourage.Intrigue(x.Kind).Text + " " +
                (x.Known.Count == 0 ? "Кто в нём участвует, пока неизвестно."
                    : $"Главный заговорщик — {Names(x.Known.Take(1))}." + (x.Known.Count > 1 ? $" С ним: {Names(x.Known.Skip(1))}." : "")
                      + (x.Companies.Count > 0 ? $" Деньги дают директора компаний: {string.Join(", ", x.Companies.Select(c => Fmt.Quote(c.Name)))}." : "")
                      + (x.More ? " Есть и другие, но имён пока нет." : "")),
            Entourage.Intrigue.Leak => x.Found ? $"Тайну журналистам выдал человек из вашего правительства: {Names(x.Known)}."
                : data.Entourage.Intrigue(x.Kind).Text + (x.Target is { } hurt ? $" Больше всех пострадала репутация: {Names([hurt])}." : " Пострадала ваша популярность."),
            _ => $"{Names(x.Known)} требуют уволить министра: {Names([x.Target!.Value])}. {data.Entourage.Intrigue(x.Kind).Text}",
        };
    }

    /// <summary>Роль человека в интриге.</summary>
    public static string Plotter(IntrigueSnapshot x, int person) => x.Kind switch
    {
        Entourage.Intrigue.Plot => x.Known[0] == person ? "Это главный заговорщик" : "Помогает главному заговорщику",
        Entourage.Intrigue.Leak => "Разведка доказала вину",
        _ => $"Ждёт ответа до {Fmt.Date(x.Deadline!.Value)}",
    };

    /// <summary>Сила заговора словами.</summary>
    public static string Plot(IntrigueSnapshot x) => $"{(x.Strength >= 75 ? "Заговорщики готовы действовать" : x.Strength >= 45 ? "Заговор крепнет" : "Заговор ещё слаб")}. " +
        $"Если они выступят сейчас, вы потеряете власть с вероятностью {Percent(x.Odds)}.";

    /// <summary>Решение словами: название с именем и пояснение с вероятностью успеха.</summary>
    public static (string Name, string Text) Choice(GameData data, EntourageSnapshot all, IntrigueSnapshot x, IntrigueOption o)
    {
        var record = data.Entourage.Intrigue(x.Kind).Choice(o.Choice);
        var who = o.Person is { } id ? all.Find(id)?.Person.Name : x.Companies.FirstOrDefault(c => c.Id == o.Company).Name is { } name ? Fmt.Quote(name) : "";
        return (record.Name.Replace("{who}", who), o.WhyNot ?? (o.Chance is { } chance ? $"Вероятность успеха — {Percent(chance)}. " : "") + record.Text);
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
