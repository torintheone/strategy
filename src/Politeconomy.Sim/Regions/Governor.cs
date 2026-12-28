using Politeconomy.Sim.Government;

namespace Politeconomy.Sim.Regions;

/// <summary>О чём губернатор просит (governors.json → wishes) и до какого дня ждёт.</summary>
public sealed record GovernorWish(string Id, DateOnly Since, DateOnly Until);

/// <summary>
/// Губернатор региона. Loyalty персонажа — верность игроку, Popularity — любовь жителей региона.
/// </summary>
public sealed class Governor
{
    public Character Person { get; set; } = new();
    /// <summary>Открыто выступает против вас.</summary>
    public bool Rebel { get; set; }
    /// <summary>Ближайшие выборы губернатора; null — его назначает столица.</summary>
    public DateOnly? Election { get; set; }
    /// <summary>Вы поддержали его на ближайших выборах: прибавка к шансу остаться.</summary>
    public double Backing { get; set; }
    public GovernorWish? Wish { get; set; }
    public DateOnly? Talked { get; set; }
    /// <summary>Когда вы в последний раз сменили губернатора здесь.</summary>
    public DateOnly? Replaced { get; set; }
    /// <summary>Кандидаты на его место, если игрок попросил замену.</summary>
    public List<Character> Candidates { get; set; } = [];
}
