using Politeconomy.Sim.Data;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Military;

/// <summary>
/// Решения на войне: приказ на каждом направлении (страна противника) — наступать, держать оборону или отходить;
/// главный удар — регион противника, куда стягиваются силы; мобилизация — нет, частичная или всеобщая; военное
/// положение — закон военного времени (martial_law). Без приказов война идёт как раньше: все наступают, мобилизация
/// частичная. MODEL.md, «Решения на войне».
/// </summary>
public static class WarCommand
{
    public const string Attack = "attack";
    public const string Defend = "defend";
    public const string Withdraw = "withdraw";
    public static readonly IReadOnlyList<string> Stances = [Attack, Defend, Withdraw];

    public const string MartialLaw = "martial_law";
    public const string Martial = "martial";

    public static string StanceName(string stance) => stance switch
    {
        Defend => "держать оборону",
        Withdraw => "отходить",
        _ => "наступать",
    };

    public static string MobilizationName(int level) => level switch
    {
        0 => "без мобилизации",
        1 => "частичная",
        _ => "всеобщая",
    };

    static string Key(string country, string enemy) => country + ":" + enemy;

    /// <summary>
    /// Приказ стороны на направлении против страны enemy: приказ первого из участников стороны (главный — первым),
    /// кто его отдал; нет приказа — наступать.
    /// </summary>
    public static string Stance(War war, int side, string? enemy)
    {
        if (enemy == null || war.Orders.Count == 0)
            return Attack;
        foreach (var member in side == 1 ? war.Attackers : war.Defenders)
            if (war.Orders.TryGetValue(Key(member, enemy), out var stance))
                return stance;
        return Attack;
    }

    /// <summary>Главный удар стороны: регион, выбранный первым из участников стороны, кто его выбрал.</summary>
    public static string? StrikeOf(War war, int side)
    {
        if (war.Strike.Count == 0)
            return null;
        foreach (var member in side == 1 ? war.Attackers : war.Defenders)
            if (war.Strike.TryGetValue(member, out var region))
                return region;
        return null;
    }

    /// <summary>Множитель обороны региона стороны, которая держит здесь приказ stance.</summary>
    public static double DefenseFactor(GameData data, string stance)
    {
        var c = data.WarCommandBalance;
        return stance switch { Defend => c.DefendDefense, Withdraw => c.WithdrawDefense, _ => 1 };
    }

    public static double LossFactor(GameData data, string stance)
    {
        var c = data.WarCommandBalance;
        return stance switch { Defend => c.DefendLosses, Withdraw => c.WithdrawLosses, _ => 1 };
    }

    public static double ExhaustionFactor(GameData data, string stance)
    {
        var c = data.WarCommandBalance;
        return stance switch { Defend => c.DefendExhaustion, Withdraw => c.WithdrawExhaustion, _ => 1 };
    }

    /// <summary>Действует ли военное положение.</summary>
    public static bool IsMartial(World world, string country) =>
        world.Laws?.Countries.GetValueOrDefault(country)?.Current.GetValueOrDefault(MartialLaw) == Martial;

    /// <summary>Уровень мобилизации: решение правительства или, без него, частичная на войне и никакой в мире.</summary>
    public static int Mobilization(World world, string country)
    {
        var a = world.War?.Armies.GetValueOrDefault(country);
        return a?.Mobilization ?? (WarModel.AtWar(world, country) ? 1 : 0);
    }

    /// <summary>Во сколько раз армия больше мирной при этом уровне мобилизации.</summary>
    public static double Target(GameData data, int level) =>
        1 + level switch { 0 => 0, 1 => data.WarBalance.Mobilization, _ => data.WarCommandBalance.General };

    /// <summary>Мобилизованные сверх мирной армии — доля населения.</summary>
    public static double MobilizedShare(World world, string country)
    {
        var a = world.War!.Armies[country];
        var population = world.Economy?.Countries.GetValueOrDefault(country)?.Population ?? 0;
        return population > 0 ? Math.Max(0, a.Soldiers - a.Base) / population : 0;
    }

    /// <summary>Приказ игрока на направлении. Противник должен воевать против нас в этой войне.</summary>
    public static bool Order(World world, string country, int warId, string enemy, string stance)
    {
        if (world.PlayerCountry != country || !Stances.Contains(stance) || Find(world, warId) is not { } war)
            return false;
        var side = war.Side(country);
        if (side == 0 || war.Side(enemy) != 3 - side)
            return false;
        if (stance == Attack)
            war.Orders.Remove(Key(country, enemy));
        else
            war.Orders[Key(country, enemy)] = stance;
        // Главный удар по противнику, против которого больше не наступаем, отменяется.
        if (stance != Attack && war.Strike.TryGetValue(country, out var strike) && world.RegionById(strike)?.Controller == enemy)
            war.Strike.Remove(country);
        WarModel.News(world, war, $"Ставка: на направлении «{world[enemy].Name}» — приказ {StanceName(stance)}.", Sim.News.NewsModel.None);
        return true;
    }

    /// <summary>
    /// Главный удар игрока: регион противника на линии фронта (соседний с регионом нашей стороны). Направление этого
    /// противника переходит в наступление. region = null — отменить.
    /// </summary>
    public static bool SetStrike(World world, string country, int warId, string? region)
    {
        if (world.PlayerCountry != country || Find(world, warId) is not { } war || war.Side(country) == 0)
            return false;
        if (region == null)
            return war.Strike.Remove(country);
        if (!CanStrike(world, war, country, region))
            return false;
        war.Strike[country] = region;
        var enemy = world.RegionById(region)!.Controller;
        war.Orders.Remove(Key(country, enemy));
        WarModel.News(world, war, $"Ставка: главный удар — на регион «{WarModel.RegionName(world, region)}» ({world[enemy].Name}).", Sim.News.NewsModel.None);
        return true;
    }

    /// <summary>Можно ли ударить по региону: его держит противник, и он граничит с регионом нашей стороны.</summary>
    public static bool CanStrike(World world, War war, string country, string region)
    {
        var side = war.Side(country);
        var r = world.RegionById(region);
        if (side == 0 || r == null || war.Side(r.Controller) != 3 - side)
            return false;
        return world.War!.Map.Neighbors(region).Any(n => war.Side(world.RegionById(n.Id)?.Controller) == side);
    }

    /// <summary>Регионы на линии фронта, которые держит сторона 3 − side (на них сторона side может наступать), по коду.</summary>
    public static List<Region> FrontOf(World world, War war, int side)
    {
        var map = world.War!.Map;
        return world.Regions.Where(r => war.Side(r.Controller) == 3 - side
                                        && map.Neighbors(r.Id).Any(n => war.Side(world.RegionById(n.Id)?.Controller) == side))
            .OrderBy(r => r.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>Мобилизация по решению игрока (0 — нет, 1 — частичная, 2 — всеобщая).</summary>
    public static bool Mobilize(World world, string country, int level)
    {
        if (world.PlayerCountry != country || level is < 0 or > 2 || world.War?.Armies.GetValueOrDefault(country) is not { } a)
            return false;
        if (a.Mobilization == level)
            return false;
        a.Mobilization = level;
        var b = world.Data.WarBalance;
        var target = a.Base * Target(world.Data, level);
        world.Log(country, "war", level == 0
            ? $"Мобилизация отменена: армия вернётся к мирной численности ({Fmt.People(a.Base)}) примерно за {Fmt.Plural(2 * b.MobilizationMonths, "месяц", "месяца", "месяцев")}."
            : $"Объявлена {MobilizationName(level)} мобилизация: армия вырастет до {Fmt.People(target)} примерно за {Fmt.Plural(b.MobilizationMonths, "месяц", "месяца", "месяцев")}. " +
              "Рабочих рук станет меньше, часть мужчин уедет за границу, семьи призванных недовольны.",
            Sim.News.NewsModel.None);
        Sim.News.NewsModel.Report(world, country, "war", level == 0
            ? $"{world[country].Name}: мобилизация отменена"
            : $"{world[country].Name}: объявлена {MobilizationName(level)} мобилизация");
        return true;
    }

    /// <summary>
    /// Месяц: главный удар по региону, который уже взят или ушёл с фронта, снимается; законы военного времени в стране,
    /// которая больше не воюет, возвращаются к варианту на старте.
    /// </summary>
    public static void Month(World world)
    {
        var w = world.War!;
        foreach (var war in w.Wars)
            foreach (var (country, region) in war.Strike.ToList())
                if (!CanStrike(world, war, country, region))
                {
                    war.Strike.Remove(country);
                    var done = war.Side(world.RegionById(region)?.Controller) == war.Side(country);
                    WarModel.News(world, war, done
                        ? $"Ставка: главный удар достиг цели — регион «{WarModel.RegionName(world, region)}» взят. Выберите новое направление удара."
                        : $"Ставка: главный удар на «{WarModel.RegionName(world, region)}» отменён — регион больше не на линии фронта.", Sim.News.NewsModel.None);
                }
        if (world.Laws is not { } laws)
            return;
        foreach (var law in world.Data.Laws.Laws.Where(l => l.Wartime))
            foreach (var (country, c) in laws.Countries)
            {
                if (!c.Current.TryGetValue(law.Id, out var current) || current == c.Start[law.Id] || WarModel.AtWar(world, country))
                    continue;
                c.Current[law.Id] = c.Start[law.Id];
                c.Transitions.RemoveAll(t => t.Law == law.Id);
                Laws.LawModel.Recompute(world.Data, c, world.Date);
                c.Version++;
                world.Log(country, "law", $"Война окончена — снят закон «{law.Name}: {law.Variant(current).Name.ToLowerInvariant()}».");
            }
    }

    /// <summary>
    /// Выборы при военном положении на войне не проводятся: срок, который подошёл, переносится на PostponeMonths,
    /// кампания прекращается. Возвращает true, если перенесли.
    /// </summary>
    public static bool PostponeElections(World world, string country, Politics.CountryPolitics p)
    {
        if (!IsMartial(world, country) || !WarModel.AtWar(world, country))
            return false;
        var due = (p.NextElection is { } e && e <= world.Date) || (p.NextPresident is { } pr && pr <= world.Date);
        if (!due)
            return false;
        var months = world.Data.WarCommandBalance.PostponeMonths;
        var date = new DateOnly(world.Date.Year, world.Date.Month, 1).AddMonths(months);
        if (p.NextElection is { } election && election <= world.Date)
            p.NextElection = date;
        if (p.NextPresident is { } president && president <= world.Date)
            p.NextPresident = date;
        p.Campaign = null;
        world.Log(country, "election", $"Выборы отложены: в стране военное положение. Новая дата — {Fmt.Date(date)}, если война к тому времени кончится.");
        return true;
    }

    static War? Find(World world, int id) => world.War?.Wars.FirstOrDefault(w => w.Id == id);
}
