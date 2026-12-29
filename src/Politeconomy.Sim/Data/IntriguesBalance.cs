namespace Politeconomy.Sim.Data;

/// <summary>Преемник и интриги: коэффициенты из data/balance.json (раздел intrigues). MODEL.md, «Преемник и интриги».</summary>
public sealed class IntriguesBalance
{
    /// <summary>Преемник: раз в сколько месяцев можно менять решение; его лояльность, лояльность прежнего преемника, претендентов на ваше место, друзей и соперников преемника.</summary>
    public int HeirMonths { get; init; } = 6;
    public double HeirLoyalty { get; init; } = 10;
    public double HeirDropped { get; init; } = -15;
    public double HeirEnvy { get; init; } = -8;
    public double HeirFriends { get; init; } = 3;
    public double HeirRivals { get; init; } = -4;
    /// <summary>Прибавка к обиде, если уволить преемника.</summary>
    public double HeirGrudge { get; init; } = 25;
    /// <summary>Готовность 0–100: в начале, прибавка в месяц (× (0,5 + компетентность / 100)); популярность преемника в месяц.</summary>
    public double ReadyStart { get; init; } = 10;
    public double ReadyMonth { get; init; } = 1.4;
    public double HeirPopularity { get; init; } = 0.3;
    /// <summary>Важное дело: пауза, вероятность успеха = base + skill × компетентность / 100; готовность и популярность при успехе и неудаче, ваша популярность при неудаче.</summary>
    public int TaskMonths { get; init; } = 4;
    public double TaskBase { get; init; } = 0.35;
    public double TaskSkill { get; init; } = 0.5;
    public double TaskReady { get; init; } = 12;
    public double TaskPopularity { get; init; } = 4;
    public double TaskFailReady { get; init; } = 4;
    public double TaskFailPopularity { get; init; } = -3;
    public double TaskFailLeader { get; init; } = -1;
    /// <summary>Преемник, который популярнее вас на столько пунктов и честолюбив, торопится: лояльность в месяц.</summary>
    public double RushPopularity { get; init; } = 10;
    public double RushLoyalty { get; init; } = -1.5;
    /// <summary>Передать власть: готовность не ниже, вы правите не меньше месяцев; популярность нового главы + take_ready × (готовность − 50).</summary>
    public double HandReady { get; init; } = 40;
    public int HandMonths { get; init; } = 24;
    public double TakeReady { get; init; } = 0.2;
    /// <summary>Первые месяцы правления без интриг.</summary>
    public int CalmMonths { get; init; } = 12;
    /// <summary>Заговор: вероятность в месяц, если есть кому (цель top и лояльность ниже plot_loyalty); растёт при низкой лояльности и одобрении. Пауза после заговора.</summary>
    public double PlotChance { get; init; } = 0.05;
    public double PlotLoyalty { get; init; } = 50;
    public int PlotQuiet { get; init; } = 30;
    /// <summary>Кто присоединяется: нелояльный (ниже join_loyalty) или друг заговорщика (ниже join_friend) — вероятность в месяц; не больше members_max. Директора компаний — director_chance × продажность / 100, не больше directors_max.</summary>
    public double JoinChance { get; init; } = 0.15;
    public double JoinLoyalty { get; init; } = 40;
    public double JoinFriend { get; init; } = 58;
    public int MembersMax { get; init; } = 4;
    public double DirectorChance { get; init; } = 0.06;
    public int DirectorsMax { get; init; } = 2;
    /// <summary>Сила заговора 0–100: в начале и рост в месяц: grow + за участника + за директора + (50 − одобрение) × grow_approval.</summary>
    public double StartStrength { get; init; } = 10;
    public double Grow { get; init; } = 1.5;
    public double GrowMember { get; init; } = 1.3;
    public double GrowDirector { get; init; } = 1.3;
    public double GrowApproval { get; init; } = 0.12;
    /// <summary>С какой силы ходят слухи и с какой заговорщики готовы действовать; с какой лояльности главный заговорщик передумает.</summary>
    public double Rumour { get; init; } = 25;
    public double ReadyToAct { get; init; } = 75;
    public double GiveUp { get; init; } = 62;
    /// <summary>Улики 0–100: сколько в месяц приносит разведка со средним главой; с каких улик известен главный и ещё по одному участнику за каждые proof_step.</summary>
    public double ProofMonth { get; init; } = 2.5;
    public double ProofLeader { get; init; } = 35;
    public double ProofStep { get; init; } = 12;
    /// <summary>Расследование: пауза, улики, лояльность министров.</summary>
    public int SearchMonths { get; init; } = 2;
    public double SearchProof { get; init; } = 22;
    public double SearchLoyalty { get; init; } = -1;
    /// <summary>Переманить: вероятность = base + 0,01 × (лояльность − 40), у главного меньше на talk_leader; лояльность и улики при успехе, лояльность и сила заговора при отказе.</summary>
    public double TalkBase { get; init; } = 0.45;
    public double TalkLeader { get; init; } = 0.25;
    public double TalkLoyalty { get; init; } = 12;
    public double TalkProof { get; init; } = 15;
    public double TalkFail { get; init; } = -3;
    public double TalkAlarm { get; init; } = 5;
    /// <summary>Разоблачение: пауза после неудачи; ваша популярность при успехе; при неудаче — популярность, лояльность министров, сила заговора. Прощённые участники — scared.</summary>
    public int ExposeMonths { get; init; } = 3;
    public double ExposePopularity { get; init; } = 3;
    public double ExposeFailPopularity { get; init; } = -4;
    public double ExposeFailLoyalty { get; init; } = -4;
    public double ExposeAlarm { get; init; } = 10;
    public double Scared { get; init; } = 8;
    /// <summary>Выступление: вероятность успеха = base + за участника + за директора + 0,01 × (50 − одобрение) + 0,008 × (45 − ваша популярность), от act_min до act_max.</summary>
    public double ActBase { get; init; } = 0.2;
    public double ActMember { get; init; } = 0.07;
    public double ActDirector { get; init; } = 0.04;
    public double ActMin { get; init; } = 0.05;
    public double ActMax { get; init; } = 0.85;
    /// <summary>Утечка: вероятность в месяц, пауза, срок решения в месяцах, лояльность, ниже которой человек может проговориться.</summary>
    public double LeakChance { get; init; } = 0.035;
    public int LeakQuiet { get; init; } = 15;
    public int LeakMonths { get; init; } = 2;
    public double LeakLoyalty { get; init; } = 50;
    /// <summary>Ваша популярность или популярность соперника после утечки; найти виновного: base + skill × компетентность главы разведки / 100.</summary>
    public double LeakLeader { get; init; } = -3;
    public double LeakTarget { get; init; } = -8;
    public double LeakBase { get; init; } = 0.25;
    public double LeakSkill { get; init; } = 0.6;
    /// <summary>Ошиблись: лояльность невиновного и его друзей; признался — лояльность; простили — лояльность; не искали — пауза короче.</summary>
    public double AccuseWrong { get; init; } = -14;
    public double AccuseFriends { get; init; } = -5;
    public double AccuseRight { get; init; } = 4;
    public double ForgiveLoyalty { get; init; } = 12;
    public int IgnoreQuiet { get; init; } = 6;
    /// <summary>Союз против министра: вероятность в месяц, пауза, срок; лояльность союзников при согласии, отказе и молчании, защищённого при отказе; примирение удалось.</summary>
    public double AllianceChance { get; init; } = 0.04;
    public int AllianceQuiet { get; init; } = 18;
    public int AllianceMonths { get; init; } = 3;
    public double YieldLoyalty { get; init; } = 9;
    public double RefuseLoyalty { get; init; } = -8;
    public double SilenceLoyalty { get; init; } = -11;
    public double RefuseThanks { get; init; } = 8;
    public double ReconciledLoyalty { get; init; } = 3;
}
