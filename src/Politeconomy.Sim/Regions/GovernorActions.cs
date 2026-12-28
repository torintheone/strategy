using Politeconomy.Sim.Data;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Regions;

/// <summary>Решения игрока о губернаторах: сменить назначенного, договориться, отказать в просьбе. Исполняется просьба обычной помощью региону.</summary>
public static class GovernorActions
{
    /// <summary>Почему губернатора нельзя сменить; null — можно.</summary>
    public static string? WhyNoReplace(World world, Governor g)
    {
        if (g.Election is { } election)
            return $"Губернатора здесь выбирают жители, выборы — {Fmt.Date(election)}. Порядок меняет закон «Местная власть».";
        var next = g.Replaced?.AddMonths(world.Data.GovernorsBalance.ReplaceMonths);
        return next > world.Date ? $"Недавно уже сменили: снова можно с {Fmt.Date(next.Value)}." : null;
    }

    /// <summary>Почему разговор сейчас невозможен; null — можно.</summary>
    public static string? WhyNoTalk(World world, Governor g, GovernorTalkRecord talk)
    {
        var b = world.Data.GovernorsBalance;
        if (talk.Elected && (g.Election is not { } election || election > world.Date.AddMonths(b.CampaignMonths)))
            return g.Election == null ? "Губернаторов назначают, а не выбирают." : $"Рано: выборы только {Fmt.Date(g.Election.Value)}.";
        if (talk.Elected && g.Backing > 0)
            return "Поддержка уже обещана.";
        if (talk.Party && (world.PlayerCountry is not { } me || PoliticsModel.HeadParty(world, me) is not { } head))
            return "В стране нет правящей партии.";
        if (talk.Party && world.Politics!.Countries[world.PlayerCountry!].Party(g.Person.Party)?.Ruling == true)
            return "Уже в партии власти.";
        if (g.Talked?.AddMonths(b.TalkMonths) is { } next && next > world.Date)
            return $"Вы недавно говорили: снова можно с {Fmt.Date(next)}.";
        return talk.MinLoyalty > g.Person.Loyalty ? $"Откажется: нужна верность от {Fmt.Number(talk.MinLoyalty.Value, 0)}." : null;
    }

    static Governor? Mine(World world, string country, string region) => world.PlayerCountry == country ? GovernorModel.Of(world, region) : null;

    public static bool Talk(World world, string country, string region, string talk)
    {
        if (Mine(world, country, region) is not { } g || world.Data.Governors.Talks.FirstOrDefault(t => t.Id == talk) is not { } t || WhyNoTalk(world, g, t) != null)
            return false;
        g.Talked = world.Date;
        var p = g.Person;
        if (t.Corrupt > p.Corruption)
        {
            GovernorModel.Change(g, t.Offence);
            GovernorModel.Log(world, country, region, $"губернатор {p.Name} в ярости от ваших угроз: скрывать нечего.");
        }
        else
        {
            GovernorModel.Change(g, t.Loyalty);
            p.Popularity = Math.Clamp(p.Popularity + t.Popularity, 1, 99);
            p.Corruption = Math.Clamp(p.Corruption + t.Corruption, 1, 99);
            g.Backing += t.Chance;
            if (t.Party)
                p.Party = PoliticsModel.HeadParty(world, country)!.Id;
            GovernorModel.Log(world, country, region, $"{Fmt.Quote(t.Name)} — губернатор {p.Name} стал{(p.Female ? "а" : "")} вернее вам.");
        }
        RegionActions.Changed(world, country);
        return true;
    }

    public static bool Refuse(World world, string country, string region)
    {
        if (Mine(world, country, region) is not { Wish: not null } g)
            return false;
        g.Wish = null;
        GovernorModel.Change(g, world.Data.GovernorsBalance.WishRefused);
        GovernorModel.Log(world, country, region, $"губернатор {g.Person.Name} получил{(g.Person.Female ? "а" : "")} отказ.");
        RegionActions.Changed(world, country);
        return true;
    }

    /// <summary>Подобрать кандидатов на место губернатора.</summary>
    public static bool RequestCandidates(World world, string country, string region)
    {
        if (Mine(world, country, region) is not { } g || WhyNoReplace(world, g) != null)
            return false;
        if (g.Candidates.Count == 0)
            for (var i = 0; i < world.Data.GovernorsBalance.Candidates; i++)
                g.Candidates.Add(GovernorModel.Create(world, country, region, "candidate" + i));
        return true;
    }

    /// <summary>Назначить кандидата; index −1 — оставить прежнего.</summary>
    public static bool Appoint(World world, string country, string region, int index)
    {
        if (Mine(world, country, region) is not { } g || index >= g.Candidates.Count)
            return false;
        if (index < 0)
        {
            g.Candidates.Clear();
            return true;
        }
        if (WhyNoReplace(world, g) != null)
            return false;
        var b = world.Data.GovernorsBalance;
        var old = g.Person;
        // Снимать любимца жителей дорого; остальные губернаторы примеряют отставку на себя.
        RegionActions.Memory(world, region).Goodwill -= Upset(b, old.Popularity);
        // Снять того, на кого злится регион, — частый ответ протесту, который начался там.
        if (old.Popularity < 50)
            ProtestPlaces.Ease(world, country, region, world.Data.RegionTroubleBalance.GovernorCalm);
        GovernorModel.Take(world, g, g.Candidates[index]);
        g.Replaced = world.Date;
        GovernorModel.Change(g, b.AppointmentLoyalty);
        foreach (var other in world.RegionLife!.Countries[country].Governors.Values.Where(x => x != g))
            GovernorModel.Change(other, b.ReplaceFear);
        GovernorModel.Log(world, country, region, $"губернатор {old.Name} уходит в отставку. Новый губернатор — {g.Person.Name}.");
        RegionActions.Changed(world, country);
        return true;
    }

    /// <summary>Сколько настроения региона стоит отставка губернатора с такой популярностью.</summary>
    public static double Upset(GovernorsBalance b, double popularity) => b.ReplaceMood * Math.Max(0, popularity - 40) / 60;
}
