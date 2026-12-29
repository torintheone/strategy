namespace Politeconomy.Sim.Data;

// Окружение игрока (data/entourage.json). Смысл полей — в _comment файла и в MODEL.md, «Окружение».

public sealed record EntourageFile(IReadOnlyList<string> Prestige, IReadOnlyList<PersonGoalRecord> Goals, IReadOnlyList<TieReasonRecord> Ties,
    IReadOnlyList<IntrigueRecord> Intrigues)
{
    public IntrigueRecord Intrigue(string id) => Intrigues.First(i => i.Id == id);

    public PersonGoalRecord Goal(string id) => Goals.First(g => g.Id == id);

    public TieReasonRecord Tie(string id) => Ties.First(t => t.Id == id);
}

/// <summary>Чего человек хочет: название и пояснение ({post} — желанный пост).</summary>
public sealed record PersonGoalRecord(string Id, string Name, string Text);

/// <summary>Почему двое дружат (Kind = friend) или враждуют (rival); When — кому причина подходит.</summary>
public sealed record TieReasonRecord(string Id, string Kind, string When, double Weight, string Text);

/// <summary>Интрига: plot (заговор), leak (утечка), alliance (союз против министра). Name — заголовок, Text — что происходит, Choices — что можно сделать.</summary>
public sealed record IntrigueRecord(string Id, string Name, string Text, IReadOnlyList<IntrigueChoiceRecord> Choices)
{
    public IntrigueChoiceRecord Choice(string id) => Choices.First(c => c.Id == id);
}

/// <summary>Решение по интриге: {who} — человек или компания, о которых идёт речь.</summary>
public sealed record IntrigueChoiceRecord(string Id, string Name, string Text);

/// <summary>Коэффициенты окружения из data/balance.json (раздел entourage).</summary>
public sealed class EntourageBalance
{
    /// <summary>Кто входит в окружение, кроме министров: лидеры партий и губернаторы самых больших регионов.</summary>
    public int PartyLeaders { get; init; } = 4;
    public int Governors { get; init; } = 4;
    /// <summary>Амбиции 0–100: среднее, разброс, прибавка за популярность; с какой амбиции и популярности человек метит на ваше место, с какой амбиции хочет пост повыше, с какой продажности — денег.</summary>
    public double AmbitionMean { get; init; } = 48;
    public double AmbitionSpread { get; init; } = 20;
    public double AmbitionPopularity { get; init; } = 0.4;
    public double TopAmbition { get; init; } = 62;
    public double TopPopularity { get; init; } = 55;
    public double PostAmbition { get; init; } = 52;
    public double MoneyCorruption { get; init; } = 60;
    /// <summary>Новый человек находит друга и соперника с такой вероятностью (вторая попытка — вдвое реже); связей у одного не больше ties_max.</summary>
    public double FriendChance { get; init; } = 0.6;
    public double RivalChance { get; init; } = 0.5;
    public int TiesMax { get; init; } = 4;
    /// <summary>Взгляды ближе close — близкие, дальше far — далёкие (среднее расстояние по трём осям).</summary>
    public double Close { get; init; } = 18;
    public double Far { get; init; } = 38;
    /// <summary>Лояльность министра каждый месяц тянется к своей обычной с поправкой на одобрение и цель top; половина каждой перемены запоминается.</summary>
    public double LoyaltySpeed { get; init; } = 0.05;
    public double LoyaltyApproval { get; init; } = 0.3;
    public double TopLoyalty { get; init; } = -15;
    public double Memory { get; init; } = 0.5;
    /// <summary>Популярность министра тянется к 45 + skill × (компетентность − 50) + approval × (одобрение − 50).</summary>
    public double PopularitySpeed { get; init; } = 0.02;
    public double PopularitySkill { get; init; } = 0.6;
    public double PopularityApproval { get; init; } = 0.3;
    /// <summary>Команда: сколько пунктов одобрения дают дружба и вражда пар министров и средняя популярность министров; предел.</summary>
    public double TeamFriends { get; init; } = 0.4;
    public double TeamRivals { get; init; } = 0.6;
    public double TeamPopularity { get; init; } = 0.15;
    public double TeamMax { get; init; } = 5;
    /// <summary>Во сколько раз дольше министр готовит закон за каждого соперника в правительстве и быстрее за каждого друга.</summary>
    public double DraftRival { get; init; } = 0.1;
    public double DraftFriend { get; init; } = 0.05;
    /// <summary>Увольнение: лояльность друзей и соперников уволенного.</summary>
    public double FiredFriends { get; init; } = -10;
    public double FiredRivals { get; init; } = 5;
    /// <summary>Обида уволенного 0–100: base + ambition × (амбиции − 50) + popularity × (популярность − 45); от leave_grudge он уходит в оппозицию, меньше — на покой.</summary>
    public double GrudgeBase { get; init; } = 38;
    public double GrudgeAmbition { get; init; } = 0.8;
    public double GrudgePopularity { get; init; } = 0.4;
    public double LeaveGrudge { get; init; } = 50;
    public double GrudgeFade { get; init; } = 0.8;
    /// <summary>Партия, к которой он примкнул: прибавка к привлекательности при популярности 100.</summary>
    public double JoinMomentum { get; init; } = 0.15;
    /// <summary>Обиженный критикует вас: вероятность в месяц при обиде 100, пауза в месяцах, ваша популярность и привлекательность его партии.</summary>
    public double AttackChance { get; init; } = 0.3;
    public int AttackMonths { get; init; } = 4;
    public double AttackPopularity { get; init; } = 5;
    public double AttackMomentum { get; init; } = 0.05;
    /// <summary>Популярный обиженный возглавляет свою новую партию: вероятность в месяц.</summary>
    public double LeadChance { get; init; } = 0.04;
    /// <summary>Министр с лояльностью ниже walk_below сам хлопает дверью: вероятность в месяц, но не раньше чем через walk_months.</summary>
    public double WalkBelow { get; init; } = 25;
    public double WalkChance { get; init; } = 0.08;
    public int WalkMonths { get; init; } = 6;
    /// <summary>Раз в месяц в правительстве кто-то ссорится или сближается: вероятности.</summary>
    public double FeudChance { get; init; } = 0.04;
    public double BondChance { get; init; } = 0.04;
    /// <summary>Похвала: раз в сколько месяцев, лояльность, популярность, лояльность соперников.</summary>
    public int PraiseMonths { get; init; } = 6;
    public double PraiseLoyalty { get; init; } = 8;
    public double PraisePopularity { get; init; } = 5;
    public double PraiseRivals { get; init; } = -3;
    /// <summary>Помирить двоих: пауза, шанс = base + loyalty × (лояльность менее верного − 50), в пределах 10–90%; цена неудачи.</summary>
    public int ReconcileMonths { get; init; } = 3;
    public double ReconcileBase { get; init; } = 0.5;
    public double ReconcileLoyalty { get; init; } = 0.01;
    public double ReconcileFail { get; init; } = -2;
    /// <summary>Поменять двух министров местами: пауза; желанный пост, понижение (с видного на обычный), просто перестановка.</summary>
    public int SwapMonths { get; init; } = 6;
    public double SwapWanted { get; init; } = 18;
    public double SwapLower { get; init; } = -12;
    public double SwapOther { get; init; } = -2;
    /// <summary>Помириться с ушедшим: пауза, на сколько падает обида; с какой обиды его можно вернуть и с какой лояльностью он придёт.</summary>
    public int PeaceMonths { get; init; } = 6;
    public double PeaceGrudge { get; init; } = 25;
    public double PeacePopularity { get; init; } = 2;
    public double RecallGrudge { get; init; } = 35;
    public double RecallLoyalty { get; init; } = 55;
}
