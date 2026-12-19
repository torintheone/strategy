using Politeconomy.Sim.Data;
using Politeconomy.Sim.Government;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Military;

/// <summary>
/// Командующий армией: талантливый выигрывает бои (сила стороны × (1 + talent × (талант − 50) / 50)); победы делают его
/// известным, а известный честолюбец теряет лояльность — такой генерал опасен (вероятность военного переворота выше, при
/// перевороте он сам возглавляет хунту). Игрок может сменить командующего (выбрав из трёх кандидатов) или наградить его.
/// Качества нового командующего — от своего генератора по номеру командующего, общий генератор мира не трогается.
/// MODEL.md, «Вокруг фронта».
/// </summary>
public static class CommanderModel
{
    /// <summary>Номера персонажей-командующих начинаются отсюда: они не пересекаются с номерами политиков.</summary>
    public const int IdBase = 1_000_000;

    /// <summary>Новый командующий страны: случайные качества по номеру (свой генератор), портрет — военный.</summary>
    public static Commander Create(World world, string country)
    {
        var w = world.War!;
        var b = world.Data.WarSupportBalance;
        var serial = w.NextCommander++;
        var r = new DeterministicRandom(world.Seed ^ Hash(country) ^ ((ulong)serial * 0xD1B54A32D192ED03UL));
        var female = r.Chance(0.06);
        var culture = CharacterFactory.CultureOf(world.Data, country);
        var person = new Character
        {
            Id = IdBase + serial,
            Female = female,
            Culture = culture.Id,
            Name = CharacterFactory.RandomName(world.Data, country, female, r),
            BirthYear = world.Date.Year - r.Next(b.Age[0], b.Age[1] + 1),
            Competence = Quality(r, b.TalentMean, b.TalentSpread),
            Loyalty = Quality(r, b.LoyaltyMean, b.LoyaltySpread),
            Corruption = Quality(r, 35, 15),
            Popularity = b.FameStart[0] + r.NextDouble() * (b.FameStart[1] - b.FameStart[0]),
            Since = world.Date,
            Traits = ["silovik"],
        };
        return new Commander { Person = person, Ambition = Quality(r, b.AmbitionMean, b.AmbitionSpread) };
    }

    static double Quality(DeterministicRandom r, double mean, double spread) => Math.Clamp(mean + r.NextGaussian() * spread, 5, 95);

    static ulong Hash(string text)
    {
        var h = 14695981039346656037UL;
        foreach (var ch in text)
            h = (h ^ ch) * 1099511628211UL;
        return h;
    }

    /// <summary>Командующие для армий, у которых их нет (новая игра, старое сохранение).</summary>
    public static void Ensure(World world)
    {
        foreach (var country in world.Countries)
            if (world.War!.Armies.TryGetValue(country.Id, out var a) && a.Commander == null)
                a.Commander = Create(world, country.Id);
    }

    public static Commander? Of(World world, string country) => world.War?.Armies.GetValueOrDefault(country)?.Commander;

    /// <summary>Множитель силы страны в бою от таланта её командующего.</summary>
    public static double Factor(World world, string country) =>
        Of(world, country) is { } c ? 1 + world.Data.WarSupportBalance.Talent * (c.Talent - 50) / 50 : 1;

    /// <summary>Опасность командующего (0–1): известный, нелояльный и честолюбивый генерал может взять власть сам.</summary>
    public static double Danger(GameData data, Commander? c)
    {
        if (c == null)
            return 0;
        var b = data.WarSupportBalance;
        var fame = Math.Max(0, (c.Fame - b.DangerFame) / (100 - b.DangerFame));
        var disloyal = Math.Max(0, (b.DangerLoyalty - c.Loyalty) / b.DangerLoyalty);
        return Math.Min(1, fame * disloyal * (0.5 + c.Ambition / 100));
    }

    public static double Danger(World world, string country) => Danger(world.Data, Of(world, country));

    /// <summary>Регион сменил контроль: командующий главной стороны, взявшей его, знаменитее, другой — наоборот.</summary>
    public static void Captured(World world, War war, int by)
    {
        var b = world.Data.WarSupportBalance;
        if (Of(world, by == 1 ? war.Attacker : war.Defender) is { } winner)
        {
            winner.Person.Popularity = Math.Min(99, winner.Fame + b.FameCapture);
            winner.Captured++;
        }
        if (Of(world, by == 1 ? war.Defender : war.Attacker) is { } loser)
        {
            loser.Person.Popularity = Math.Max(1, loser.Fame - b.FameLoss);
            loser.Lost++;
        }
    }

    /// <summary>
    /// Месяц: лояльность тянется к лояльности армии, известный честолюбец её теряет; в мире известность возвращается к
    /// обычной. Кандидаты у ИИ не хранятся.
    /// </summary>
    public static void Month(World world)
    {
        var b = world.Data.WarSupportBalance;
        foreach (var country in world.Countries)
        {
            if (world.War!.Armies.GetValueOrDefault(country.Id)?.Commander is not { } c)
                continue;
            var army = world.Politics?.Countries.GetValueOrDefault(country.Id)?.Security.ArmyLoyalty ?? 50;
            var loyalty = c.Loyalty + b.LoyaltyDrift * (army - c.Loyalty);
            if (c.Fame > b.FameAmbition)
                loyalty -= b.AmbitionDrift * (c.Fame - b.FameAmbition) / 50 * c.Ambition / 100;
            c.Person.Loyalty = Math.Clamp(loyalty, 1, 99);
            if (!WarModel.AtWar(world, country.Id) && c.Fame > b.FameBase)
                c.Person.Popularity = Math.Max(b.FameBase, c.Fame - b.FameDecay);
        }
    }

    /// <summary>Кандидаты на пост командующего (игрок решил его сменить): три новых человека.</summary>
    public static bool Candidates(World world, string country)
    {
        if (world.PlayerCountry != country || world.War?.Armies.GetValueOrDefault(country) is not { } a)
            return false;
        if (a.Candidates.Count == 0)
            for (var i = 0; i < 3; i++)
                a.Candidates.Add(Create(world, country));
        return true;
    }

    /// <summary>Сменить командующего можно не чаще раза в ReplaceMonths.</summary>
    public static bool CanReplace(World world, string country) =>
        world.War?.Armies.GetValueOrDefault(country) is { } a
        && (a.Replaced is not { } last || last.AddMonths(world.Data.WarSupportBalance.ReplaceMonths) <= world.Date);

    public static bool CanReward(World world, string country) =>
        world.War?.Armies.GetValueOrDefault(country) is { } a
        && (a.Rewarded is not { } last || last.AddMonths(world.Data.WarSupportBalance.RewardMonths) <= world.Date);

    /// <summary>Игрок назначает кандидата номер index (null — отказаться от смены, кандидаты убираются).</summary>
    public static bool Appoint(World world, string country, int? index)
    {
        if (world.PlayerCountry != country || world.War?.Armies.GetValueOrDefault(country) is not { } a)
            return false;
        if (index is not { } i)
        {
            a.Candidates.Clear();
            return true;
        }
        if (i < 0 || i >= a.Candidates.Count || !CanReplace(world, country))
            return false;
        var next = a.Candidates[i];
        a.Candidates.Clear();
        Replace(world, country, next);
        return true;
    }

    /// <summary>
    /// Смена командующего: известный уходит обиженным — силовики недовольны, популярность главы ниже. next = null —
    /// новый человек (так решает ИИ).
    /// </summary>
    public static void Replace(World world, string country, Commander? next = null)
    {
        var b = world.Data.WarSupportBalance;
        var a = world.War!.Armies[country];
        var old = a.Commander;
        next ??= Create(world, country);
        next.Person.Since = world.Date;
        a.Commander = next;
        a.Replaced = world.Date;
        var offended = old == null ? 0 : Math.Max(0, old.Fame - b.ReplaceFame);
        if (offended > 0)
        {
            if (world.Politics?.Countries.GetValueOrDefault(country)?.Groups.FirstOrDefault(g => g.Id == "security") is { } security)
                security.Memory -= b.ReplaceSecurity * offended;
            if (world.Government?.Countries.GetValueOrDefault(country) is { } g)
                g.Leader.Popularity = Math.Clamp(g.Leader.Popularity - b.ReplacePopularity * offended / 10, 1, 99);
        }
        var text = $"Новый командующий армией — {next.Person.Name}" + (old != null ? $"; {old.Person.Name} отправлен{(old.Person.Female ? "а" : "")} в отставку" : "") +
                   (offended > 0 ? ". Отставка известного генерала задела силовиков и подпортила популярность главы." : ".");
        if (country == world.PlayerCountry)
            world.Log(country, "war", text, Sim.News.NewsModel.None);
        Sim.News.NewsModel.Report(world, country, "war_support", $"{world[country].Name}: новый командующий армией — {next.Person.Name}");
    }

    /// <summary>Наградить командующего: лояльнее, но и знаменитее; стоит денег.</summary>
    public static bool Reward(World world, string country)
    {
        if (world.PlayerCountry != country || Of(world, country) is not { } c || !CanReward(world, country))
            return false;
        var b = world.Data.WarSupportBalance;
        c.Person.Loyalty = Math.Min(99, c.Loyalty + b.RewardLoyalty);
        c.Person.Popularity = Math.Min(99, c.Fame + b.RewardFame);
        world.War!.Armies[country].Rewarded = world.Date;
        if (world.Economy?.Countries.GetValueOrDefault(country) is { } e)
            e.Debt += b.RewardCost / 100 * e.NominalGdp;
        world.Log(country, "war", $"Командующий {c.Person.Name} награждён: лояльность {Fmt.Signed(b.RewardLoyalty, 0)}, известность {Fmt.Signed(b.RewardFame, 0)}.",
            Sim.News.NewsModel.None);
        return true;
    }

    /// <summary>
    /// Военный переворот: если командующий опасен (от JuntaDanger), хунту возглавляет он сам, а армия получает нового
    /// командующего. Возвращает нового главу или null — хунту возглавит другой генерал.
    /// </summary>
    public static Character? TakePower(World world, string country)
    {
        if (Of(world, country) is not { } c || Danger(world, country) < world.Data.WarSupportBalance.JuntaDanger)
            return null;
        var person = c.Person;
        person.Party = null;
        person.Since = world.Date;
        person.Loyalty = 50;
        world.War!.Armies[country].Commander = Create(world, country);
        return person;
    }

    /// <summary>«талантливый» / «средний» / «слабый» — талант словами.</summary>
    public static string TalentWord(double talent) => talent >= 65 ? "талантливый" : talent >= 40 ? "средний" : "слабый";
}
