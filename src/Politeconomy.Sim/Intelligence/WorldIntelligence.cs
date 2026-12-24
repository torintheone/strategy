namespace Politeconomy.Sim.Intelligence;

/// <summary>Разведка всех стран. MODEL.md, «Разведка».</summary>
public sealed class WorldIntelligence
{
    public SortedDictionary<string, CountryIntelligence> Countries { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Поводы к войне: кого поймали на диверсиях или подготовке переворота, у кого и до какой даты.</summary>
    public List<WarPretext> Pretexts { get; set; } = [];
    /// <summary>Сколько тайных операций закончилось (finished), удалось (success) и раскрыто (exposed) — «вид:итог» (для проверок баланса).</summary>
    public SortedDictionary<string, int> Counts { get; set; } = new(StringComparer.Ordinal);

    public CountryIntelligence this[string country] => Countries[country];

    public void Count(string kind, string result) => Counts[$"{kind}:{result}"] = Counts.GetValueOrDefault($"{kind}:{result}") + 1;
}

/// <summary>
/// Разведка страны: финансирование (номер в balance.json → intelligence.funding, 1 — обычное), упор (agents, balanced,
/// counter), сила службы и контрразведки (0–100), приоритетные страны, агентурные сети (страна → 0–100), начатые
/// операции, досье, проверки министров, раскрытые у нас чужие агенты и поправки к модели.
/// </summary>
public sealed class CountryIntelligence
{
    public int Funding { get; set; } = 1;
    public string Focus { get; set; } = IntelligenceModel.Balanced;
    public double Service { get; set; }
    public double Counter { get; set; }
    public List<string> Targets { get; set; } = [];
    public SortedDictionary<string, double> Networks { get; set; } = new(StringComparer.Ordinal);
    public List<IntelOperation> Operations { get; set; } = [];
    public SortedDictionary<string, Dossier> Dossiers { get; set; } = new(StringComparer.Ordinal);
    /// <summary>Последние проверки министров: пост → итог.</summary>
    public SortedDictionary<string, MinisterCheck> Checks { get; set; } = new(StringComparer.Ordinal);
    public List<CaughtSpies> Caught { get; set; } = [];
    public Dictionary<string, double> Effects { get; set; } = new(StringComparer.Ordinal);
    /// <summary>Подкупленные нами министры: страна → кто.</summary>
    public SortedDictionary<string, Mole> Moles { get; set; } = new(StringComparer.Ordinal);
    /// <summary>Партии, которым мы помогли на выборах: страна → партия.</summary>
    public SortedDictionary<string, SponsoredParty> Sponsored { get; set; } = new(StringComparer.Ordinal);
    /// <summary>До какой даты нельзя повторить тайную операцию: «вид:страна» → дата.</summary>
    public SortedDictionary<string, DateOnly> Cooldowns { get; set; } = new(StringComparer.Ordinal);

    public double Network(string target) => Networks.GetValueOrDefault(target);
}

/// <summary>
/// Операция: collect — сбор сведений (Target — страна), vet — проверка министра (Target — пост, Person — номер министра) или
/// тайная операция из operations.json (Target — страна, Choice — что выбрано, ChoiceName — его название, Person — номер
/// подкупаемого министра).
/// </summary>
public sealed class IntelOperation
{
    public string Kind { get; set; } = "";
    public string Target { get; set; } = "";
    public int Person { get; set; }
    public string Choice { get; set; } = "";
    public string ChoiceName { get; set; } = "";
    public DateOnly Since { get; set; }
    public DateOnly Until { get; set; }
}

/// <summary>Досье на страну: когда собрано, при какой сети, разделы с текстом (сведения на день сбора).</summary>
public sealed class Dossier
{
    public DateOnly Date { get; set; }
    public double Network { get; set; }
    public List<DossierSection> Sections { get; set; } = [];
}

public sealed record DossierSection(string Title, List<string> Lines);

/// <summary>Итог проверки министра: кто, когда, удалось ли узнать правду, насколько он приукрашивает доклады (доля), что нашли — словами.</summary>
public sealed class MinisterCheck
{
    public int Person { get; set; }
    public string Name { get; set; } = "";
    public DateOnly Date { get; set; }
    public bool Found { get; set; }
    public double Spin { get; set; }
    public List<string> Lines { get; set; } = [];
}

/// <summary>Наша контрразведка раскрыла агентов страны Country; Operation — на какой тайной операции (null — просто сеть).</summary>
public sealed record CaughtSpies(DateOnly Date, string Country)
{
    public string? Operation { get; init; }
}

/// <summary>Подкупленный министр чужой страны: пост, номер и имя, с какой даты.</summary>
public sealed class Mole
{
    public string Post { get; set; } = "";
    public int Person { get; set; }
    public string Name { get; set; } = "";
    public DateOnly Since { get; set; }
}

/// <summary>Партия, которой помогли на выборах: была ли она тогда у власти, когда помогли и до какой даты ждать благодарности.</summary>
public sealed record SponsoredParty(string Party, bool WasHead, DateOnly Since, DateOnly Until);

/// <summary>Повод к войне у страны Victim против страны Culprit — до даты Until.</summary>
public sealed record WarPretext(string Victim, string Culprit, DateOnly Until);
