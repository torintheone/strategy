using Politeconomy.Sim.Diplomacy;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Military;

/// <summary>
/// Участие в чужой войне, не воюя самому: поставки оружия одной из сторон, добровольцы, морская блокада противника.
/// Даритель платит (расходы на оборону, солдаты, усталость), отношения с противником хуже, с получателем лучше.
/// MODEL.md, «Вокруг фронта».
/// </summary>
public static class WarSupport
{
    public const string Arms = "arms";
    public const string Volunteers = "volunteers";
    public const string Blockade = "blockade";
    public static readonly IReadOnlyList<string> Kinds = [Arms, Volunteers, Blockade];

    public static string KindName(string kind) => kind switch
    {
        Arms => "поставки оружия",
        Volunteers => "добровольцы",
        _ => "морская блокада",
    };

    static War? Find(World world, int id) => world.War?.Wars.FirstOrDefault(w => w.Id == id);

    /// <summary>Противник получателя в войне: главная страна другой стороны.</summary>
    public static string Enemy(War war, string recipient) => war.Side(recipient) == 1 ? war.Defender : war.Attacker;

    /// <summary>Можно ли помогать стороне recipient в войне war этим способом и почему нет.</summary>
    public static (bool Allowed, string Reason) CanAid(World world, string donor, War war, string recipient, string kind)
    {
        if (!Kinds.Contains(kind) || !war.IsMain(recipient))
            return (false, "Помогать можно главной стране одной из сторон.");
        if (war.Involves(donor))
            return (false, "Мы сами воюем в этой войне.");
        var enemy = Enemy(war, recipient);
        if (DiplomacyModel.Allies(world, donor, enemy))
            return (false, $"Страна «{world[enemy].Name}» — наш союзник.");
        var aid = world.War!.Aid;
        if (aid.Any(a => a.Donor == donor && a.War == war.Id && a.Recipient != recipient))
            return (false, "Мы уже помогаем другой стороне этой войны.");
        if (aid.Any(a => a.Donor == donor && a.War == war.Id && a.Kind == kind))
            return (false, "Уже идёт.");
        if (kind == Blockade && WarModel.Strength(world, donor) < world.Data.WarSupportBalance.BlockadeRatio * WarModel.Strength(world, enemy))
            return (false, $"Для блокады нужна армия и флот не слабее, чем у страны «{world[enemy].Name}».");
        return (true, "");
    }

    /// <summary>
    /// Начать помощь. Игрок — за свою страну; player = false — решение ИИ или события (без проверки игрока).
    /// Отношения с противником хуже, с получателем лучше на половину того же.
    /// </summary>
    public static bool Start(World world, string donor, int warId, string recipient, string kind, bool player = true)
    {
        if ((player && world.PlayerCountry != donor) || Find(world, warId) is not { } war || !CanAid(world, donor, war, recipient, kind).Allowed)
            return false;
        var b = world.Data.WarSupportBalance;
        world.War!.Aid.Add(new WarAid { Donor = donor, War = war.Id, Recipient = recipient, Kind = kind, Since = world.Date });
        var enemy = Enemy(war, recipient);
        var hit = kind switch { Arms => b.ArmsRelations, Volunteers => b.VolunteersRelations, _ => b.BlockadeRelations };
        DiplomacyModel.WarRelations(world, donor, [(enemy, -hit), (recipient, hit / 2)]);
        var text = kind switch
        {
            Arms => $"{world[donor].Name} поставляет оружие стране «{world[recipient].Name}» в войне против страны «{world[enemy].Name}».",
            Volunteers => $"{world[donor].Name} отправляет добровольцев воевать за страну «{world[recipient].Name}» против страны «{world[enemy].Name}».",
            _ => $"{world[donor].Name} объявляет морскую блокаду страны «{world[enemy].Name}» в поддержку страны «{world[recipient].Name}».",
        };
        Report(world, donor, text, enemy);
        return true;
    }

    /// <summary>Прекратить помощь (игрок).</summary>
    public static bool Stop(World world, string donor, int warId, string kind)
    {
        if (world.PlayerCountry != donor || world.War is not { } w)
            return false;
        var aid = w.Aid.FirstOrDefault(a => a.Donor == donor && a.War == warId && a.Kind == kind);
        if (aid == null)
            return false;
        w.Aid.Remove(aid);
        world.Log(donor, "war", $"Прекращены {KindName(kind)}: {world[aid.Recipient].Name}.", Sim.News.NewsModel.None);
        return true;
    }

    /// <summary>Сила, которую добровольцы прибавляют стороне side в войне.</summary>
    public static double VolunteerStrength(World world, War war, int side)
    {
        var w = world.War!;
        if (w.Aid.Count == 0)
            return 0;
        var b = world.Data.WarSupportBalance;
        return w.Aid.Where(a => a.War == war.Id && a.Kind == Volunteers && war.Side(a.Recipient) == side)
            .Sum(a => WarModel.Strength(world, a.Donor) * b.VolunteersCommit);
    }

    /// <summary>Есть ли у страны база на земле host.</summary>
    public static bool HasBase(World world, string country, string host) =>
        world.War?.Bases.Any(x => x.Country == country && x.Host == host) == true;

    /// <summary>Учения страны, которые идут сейчас.</summary>
    public static Exercise? ActiveExercise(World world, string country) =>
        world.War?.Exercises.FirstOrDefault(x => x.Country == country && x.Until > world.Date);

    /// <summary>
    /// Месяц: помощь войнам, которые кончились или в которые даритель вступил сам, прекращается; оружие — оснащение
    /// получателю, добровольцы — потери и усталость дарителя, блокада — противник теряет оснащение. Базы у тех, кто
    /// перестал быть союзником, закрываются; прошедшие учения забываются после перезарядки; отношения с хозяевами баз растут.
    /// </summary>
    public static void Month(World world)
    {
        var w = world.War!;
        var b = world.Data.WarSupportBalance;
        var wb = world.Data.WarBalance;
        foreach (var aid in w.Aid.ToList())
        {
            var war = Find(world, aid.War);
            if (war == null || war.Involves(aid.Donor))
            {
                w.Aid.Remove(aid);
                if (aid.Donor == world.PlayerCountry)
                    world.Log(aid.Donor, "war", war == null
                        ? $"Война кончилась: {KindName(aid.Kind)} стране «{world[aid.Recipient].Name}» прекращены."
                        : $"Мы сами воюем: {KindName(aid.Kind)} стране «{world[aid.Recipient].Name}» прекращены.", Sim.News.NewsModel.None);
                continue;
            }
            var donor = w.Armies[aid.Donor];
            switch (aid.Kind)
            {
                case Arms:
                    w.Armies[aid.Recipient].Equipment += DefenseUsd(world, aid.Donor) * b.ArmsShare / 12;
                    break;
                case Volunteers:
                    var dead = Math.Min(donor.Soldiers, donor.Soldiers * b.VolunteersCommit * wb.SoldierLoss * b.VolunteersLoss);
                    donor.Soldiers -= dead;
                    donor.Losses += dead;
                    WarModel.Kill(world, aid.Donor, dead, 0);
                    donor.Exhaustion = Math.Min(100, donor.Exhaustion + b.VolunteersExhaustion);
                    break;
                default:
                    var enemy = w.Armies[Enemy(war, aid.Recipient)];
                    enemy.Equipment *= 1 - b.BlockadeEquipment / 12;
                    break;
            }
        }
        w.Exercises.RemoveAll(x => x.Since.AddMonths(b.ExerciseCooldown) <= world.Date);
        foreach (var x in w.Bases.ToList())
        {
            if (!DiplomacyModel.Allies(world, x.Country, x.Host))
            {
                w.Bases.Remove(x);
                if (x.Country == world.PlayerCountry || x.Host == world.PlayerCountry)
                    world.Log(world.PlayerCountry!, "war", $"Закрыта военная база страны «{world[x.Country].Name}» на земле страны «{world[x.Host].Name}»: они больше не союзники.",
                        Sim.News.NewsModel.None);
                continue;
            }
            DiplomacyModel.WarRelations(world, x.Host, [(x.Country, b.BaseRelations / 12)], refresh: false);
        }
    }

    /// <summary>Поправки к модели: расходы дарителей и хозяев баз, удар блокады, тревога инвесторов у соседа учений.</summary>
    public static void Effects(World world, string country, Dictionary<string, double> effects)
    {
        var w = world.War!;
        var b = world.Data.WarSupportBalance;
        void Add(string key, double value) => effects[key] = effects.GetValueOrDefault(key) + value;
        foreach (var aid in w.Aid)
        {
            if (aid.Donor == country)
                Add("spending.defense", aid.Kind switch { Arms => b.ArmsSpending, Blockade => b.BlockadeSpending, _ => 0 });
            if (aid.Kind == Blockade && Find(world, aid.War) is { } war && Enemy(war, aid.Recipient) == country)
            {
                Add("potential_growth", b.BlockadeGrowth);
                Add("spread", b.BlockadeSpread);
            }
        }
        foreach (var x in w.Exercises)
            if (x.Target == country && x.Until > world.Date)
                Add("spread", b.ExerciseSpread);
        foreach (var x in w.Bases)
            if (x.Country == country)
                Add("spending.defense", b.BaseCost);
    }

    /// <summary>Прибавка к боевому духу: учения идут.</summary>
    public static double Morale(World world, string country) =>
        ActiveExercise(world, country) != null ? world.Data.WarSupportBalance.ExerciseMorale : 0;

    /// <summary>Можно ли провести учения у границы соседа и почему нет.</summary>
    public static (bool Allowed, string Reason) CanExercise(World world, string country, string target)
    {
        var w = world.War!;
        if (country == target || world.ById(target) is null)
            return (false, "Нужна другая страна.");
        if (ActiveExercise(world, country) is { } now)
            return (false, $"Учения уже идут — у границы страны «{world[now.Target].Name}», до {Fmt.Date(now.Until)}.");
        if (WarModel.WarBetween(world, country, target) != null)
            return (false, "Мы уже воюем с этой страной.");
        if (DiplomacyModel.Allies(world, country, target))
            return (false, "Это наш союзник.");
        if (!WarModel.Touch(world, country, target))
            return (false, "Наши земли не соприкасаются.");
        if (w.Exercises.FirstOrDefault(x => x.Country == country && x.Target == target) is { } last)
            return (false, $"У этой границы учения уже были; снова — с {Fmt.Date(last.Since.AddMonths(world.Data.WarSupportBalance.ExerciseCooldown))}.");
        return (true, "");
    }

    /// <summary>
    /// Учения у границы соседа: разово цена, у нас боевой дух и популярность главы выше, у соседа тревожатся инвесторы,
    /// отношения с ним хуже. player = false — решение ИИ.
    /// </summary>
    public static bool StartExercise(World world, string country, string target, bool player = true)
    {
        if ((player && world.PlayerCountry != country) || !CanExercise(world, country, target).Allowed)
            return false;
        var b = world.Data.WarSupportBalance;
        var until = world.Date.AddMonths(b.ExerciseMonths);
        world.War!.Exercises.Add(new Exercise { Country = country, Target = target, Since = world.Date, Until = until });
        if (world.Economy?.Countries.GetValueOrDefault(country) is { } e)
            e.Debt += b.ExerciseCost / 100 * e.NominalGdp;
        if (world.Government?.Countries.GetValueOrDefault(country) is { } g)
            g.Leader.Popularity = Math.Clamp(g.Leader.Popularity + b.ExercisePopularity, 1, 99);
        DiplomacyModel.WarRelations(world, country, [(target, -b.ExerciseRelations)]);
        Report(world, country, $"{world[country].Name} проводит военные учения у границы страны «{world[target].Name}» (до {Fmt.Date(until)}).", target);
        return true;
    }

    /// <summary>Можно ли открыть базу на земле host и почему нет.</summary>
    public static (bool Allowed, string Reason) CanBase(World world, string country, string host)
    {
        if (country == host || world.ById(host) is null)
            return (false, "Нужна другая страна.");
        if (HasBase(world, country, host))
            return (false, "База уже есть.");
        if (!DiplomacyModel.Allies(world, country, host))
            return (false, "Базу пускают только союзники: общий военный блок или военный союз.");
        var relations = DiplomacyModel.Relations(world, host, country);
        if (relations < world.Data.WarSupportBalance.BaseMinRelations)
            return (false, $"Отношения {Fmt.Signed(relations, 0)} — нужно от {Fmt.Number(world.Data.WarSupportBalance.BaseMinRelations, 0)}.");
        return (true, "");
    }

    /// <summary>Открыть базу у союзника: те, кто с хозяином не ладит, недовольны. player = false — решение ИИ.</summary>
    public static bool OpenBase(World world, string country, string host, bool player = true)
    {
        if ((player && world.PlayerCountry != country) || !CanBase(world, country, host).Allowed)
            return false;
        var b = world.Data.WarSupportBalance;
        world.War!.Bases.Add(new MilitaryBase { Country = country, Host = host, Since = world.Date });
        var rivals = world.Countries.Where(c => c.Id != country && c.Id != host && DiplomacyModel.Relations(world, c.Id, host) < 0)
            .Select(c => (c.Id, -b.BaseRivals)).ToList();
        DiplomacyModel.WarRelations(world, country, rivals);
        Report(world, country, $"{world[country].Name} открывает военную базу на земле страны «{world[host].Name}».", host);
        return true;
    }

    /// <summary>Закрыть базу (игрок).</summary>
    public static bool CloseBase(World world, string country, string host)
    {
        if (world.PlayerCountry != country || world.War?.Bases.FirstOrDefault(x => x.Country == country && x.Host == host) is not { } x)
            return false;
        world.War.Bases.Remove(x);
        world.Log(country, "war", $"Закрыта наша военная база на земле страны «{world[host].Name}».", Sim.News.NewsModel.None);
        return true;
    }

    static double DefenseUsd(World world, string country)
    {
        var e = world.Economy![country];
        var k = world.Data.Budget.Spending.FindIndex(s => s.Id == "defense");
        if (k < 0 || e.ExchangeRate <= 0 || k >= e.Spending.Length)
            return 0;
        var nominal = e.Spending[k] > 0 ? e.Spending[k] : e.SpendingPlan[k] * e.NominalGdp;
        return Math.Max(0, nominal) / e.ExchangeRate;
    }

    static void Report(World world, string country, string text, string partner)
    {
        // Решение игрока и то, что сделали у его границ или на его земле, — в журнал его страны.
        if (world.PlayerCountry is { } me && (country == me || partner == me))
            world.Log(me, "war", text, Sim.News.NewsModel.None);
        Sim.News.NewsModel.Report(world, country, "war_support", text, partner);
    }
}
