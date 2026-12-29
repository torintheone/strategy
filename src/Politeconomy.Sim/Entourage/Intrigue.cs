namespace Politeconomy.Sim.Entourage;

/// <summary>
/// Интрига в правительстве. Leader — главный заговорщик, тот, кто выдал тайну, или тот, кто собрал союз; Members — остальные участники
/// (номера людей), Companies — компании, чьи директора дают деньги, Target — против кого (null — против вас).
/// </summary>
public sealed class Intrigue
{
    public const string Plot = "plot";
    public const string Leak = "leak";
    public const string Alliance = "alliance";

    public int Id { get; set; }
    public string Kind { get; set; } = Plot;
    public int Leader { get; set; }
    public List<int> Members { get; set; } = [];
    public List<int> Companies { get; set; } = [];
    public int? Target { get; set; }
    public DateOnly Since { get; set; }
    /// <summary>До какого дня решать; у заговора срока нет.</summary>
    public DateOnly? Deadline { get; set; }
    /// <summary>Сила заговора и улики, 0–100.</summary>
    public double Strength { get; set; }
    public double Proof { get; set; }
    /// <summary>Что вы знаете: 0 — ничего, 1 — ходят слухи (или виновный не найден), 2 — известен главный, 3 — заговорщики готовы действовать.</summary>
    public int Stage { get; set; }
    /// <summary>Кого подозревают в утечке, по порядку номеров.</summary>
    public List<int> Suspects { get; set; } = [];
    public DateOnly? Searched { get; set; }
    public DateOnly? Talked { get; set; }
    public DateOnly? Exposed { get; set; }

    public IEnumerable<int> People => Members.Prepend(Leader);
}
