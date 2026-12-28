namespace Politeconomy.Sim.Data;

// Губернаторы (data/governors.json). Смысл полей — в _comment файла и в MODEL.md, «Губернаторы».

public sealed record GovernorsFile(IReadOnlyList<GovernorWishRecord> Wishes, IReadOnlyList<GovernorTalkRecord> Talks);

/// <summary>Просьба губернатора: Kind — program, visit или factory.</summary>
public sealed record GovernorWishRecord(string Id, string Kind, string Text, string? Program = null);

/// <summary>Разговор с губернатором: что меняется и на каких условиях.</summary>
public sealed record GovernorTalkRecord(string Id, string Name, string Text, double Loyalty = 0, double Popularity = 0, double Corruption = 0,
    double? MinLoyalty = null, double? Corrupt = null, double Offence = 0, bool Party = false, bool Elected = false, double Chance = 0);

/// <summary>Коэффициенты губернаторов из data/balance.json (раздел governors).</summary>
public sealed class GovernorsBalance
{
    /// <summary>Верность тянется к base + party_ruling (или party_other) + approval × (одобрение − 50) со скоростью loyalty_speed в месяц.</summary>
    public double LoyaltyBase { get; init; } = 48;
    public double LoyaltySpread { get; init; } = 12;
    public double PartyRuling { get; init; } = 15;
    public double PartyOther { get; init; } = -12;
    public double LoyaltyApproval { get; init; } = 0.3;
    public double LoyaltySpeed { get; init; } = 0.03;
    /// <summary>Из какой партии губернатор: назначенный — из правящей, выборный — из победившей в регионе.</summary>
    public double PartyChance { get; init; } = 0.7;
    /// <summary>Популярность тянется к настроению региона и способностям.</summary>
    public double PopularitySpeed { get; init; } = 0.02;
    public double PopularitySkill { get; init; } = 0.4;
    /// <summary>Настроение региона: сколько пунктов даёт самый любимый губернатор и снимает мятежный.</summary>
    public double Mood { get; init; } = 5;
    public double RebelMood { get; init; } = 5;
    public double RebelBelow { get; init; } = 25;
    public double RebelReset { get; init; } = 38;
    /// <summary>Какую часть помощи доводит до людей: способности, честность, мятеж; пределы.</summary>
    public double QualitySkill { get; init; } = 0.3;
    public double QualityHonest { get; init; } = 0.3;
    public double QualityRebel { get; init; } = 0.6;
    public double QualityMin { get; init; } = 0.5;
    public double QualityMax { get; init; } = 1.4;
    /// <summary>Просьбы: вероятность новой в месяц, сколько ждут сразу, срок, верность за исполнение, отказ и молчание.</summary>
    public double WishChance { get; init; } = 0.35;
    public int WishLimit { get; init; } = 3;
    public int WishMonths { get; init; } = 6;
    public double WishGranted { get; init; } = 15;
    public double WishRefused { get; init; } = -8;
    public double WishIgnored { get; init; } = -14;
    /// <summary>Верность за помощь без просьбы, поездку и свёрнутую помощь.</summary>
    public double HelpLoyalty { get; init; } = 5;
    public double VisitLoyalty { get; init; } = 3;
    public double StopLoyalty { get; init; } = -8;
    public int TalkMonths { get; init; } = 6;
    /// <summary>Замена: кандидатов, как часто в одном регионе, настроение за снятого любимца (при популярности 100), верность остальных.</summary>
    public int Candidates { get; init; } = 3;
    public int ReplaceMonths { get; init; } = 12;
    public double ReplaceMood { get; init; } = 10;
    public double ReplaceFear { get; init; } = -1;
    public double AppointmentLoyalty { get; init; } = 15;
    /// <summary>Выборы губернатора: срок, за сколько месяцев можно поддержать, шанс остаться у популярного на 50 и прибавка за популярность.</summary>
    public int TermMonths { get; init; } = 48;
    public int CampaignMonths { get; init; } = 12;
    public double StayChance { get; init; } = 0.55;
    public double StayPopularity { get; init; } = 0.012;
    public int RetireAge { get; init; } = 72;
    public double RetireChance { get; init; } = 0.02;
}
