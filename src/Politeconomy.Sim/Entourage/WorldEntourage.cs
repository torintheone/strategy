using Politeconomy.Sim.Government;

namespace Politeconomy.Sim.Entourage;

/// <summary>Что известно о человеке из окружения сверх его качеств: амбиции, цель и обычная лояльность, к которой он возвращается.</summary>
public sealed class Associate
{
    public double Ambition { get; set; }
    /// <summary>Чего хочет: id из entourage.json → goals; GoalPost — желанный пост (у цели post).</summary>
    public string Goal { get; set; } = "service";
    public string? GoalPost { get; set; }
    /// <summary>Обычная лояльность: к ней с поправками возвращается нынешняя.</summary>
    public double Anchor { get; set; }
    public DateOnly Joined { get; set; }
    /// <summary>Когда вы в последний раз его хвалили или пытались помириться.</summary>
    public DateOnly? Talked { get; set; }

    // Бывший соратник, который ушёл в оппозицию.

    /// <summary>Пост, с которого он ушёл; null — не ушёл.</summary>
    public string? FormerPost { get; set; }
    /// <summary>Сам человек, пока он не возглавил партию (тогда он — Party.Leader).</summary>
    public Character? Person { get; set; }
    public double Grudge { get; set; }
    public DateOnly? Attacked { get; set; }
}

/// <summary>Дружба или вражда двух людей (A &lt; B); Reason — id из entourage.json → ties.</summary>
public sealed record Tie(int A, int B, string Reason, DateOnly Since)
{
    public bool Has(int person) => A == person || B == person;

    public int Other(int person) => A == person ? B : A;
}

/// <summary>Окружение игрока. Есть только в стране, которой он управляет; при смене главы начинается заново.</summary>
public sealed class WorldEntourage
{
    public string Country { get; set; } = "";
    /// <summary>Номер главы, чьё это окружение.</summary>
    public int Leader { get; set; }
    public SortedDictionary<int, Associate> People { get; set; } = [];
    public List<Tie> Ties { get; set; } = [];
    /// <summary>Каким было дело с командой в начале правления: на одобрение влияет только перемена.</summary>
    public double TeamBase { get; set; }
    /// <summary>Преемник: кого вы готовите на своё место; HeirChanged — когда вы в последний раз решали, кто это.</summary>
    public Heir? Heir { get; set; }
    public DateOnly? HeirChanged { get; set; }
    /// <summary>Идущие интриги, не больше одной каждого вида; Quiet — до какого дня новой интриги этого вида не будет.</summary>
    public List<Intrigue> Intrigues { get; set; } = [];
    public int NextIntrigue { get; set; } = 1;
    public SortedDictionary<string, DateOnly> Quiet { get; set; } = new(StringComparer.Ordinal);
    public DateOnly? Reconciled { get; set; }
    public DateOnly? Swapped { get; set; }
}
