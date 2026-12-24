using Politeconomy.Sim.Diplomacy;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.News;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Intelligence;

/// <summary>
/// Операции игрока: сбор сведений о стране (досье; могут раскрыть — отношения хуже) и проверка своего министра
/// (приукрашивает ли он доклады; министр может узнать и обидеться). MODEL.md, «Разведка».
/// </summary>
public static class IntelligenceOps
{
    public const string Collect = "collect", Vet = "vet";

    static CountryIntelligence? Mine(World world, string country) =>
        world.PlayerCountry == country ? world.Intelligence?.Countries.GetValueOrDefault(country) : null;

    /// <summary>Вероятность, что сбор сведений в стране раскроют.</summary>
    public static double ExposeRisk(World world, string country, string target)
    {
        var b = world.Data.IntelligenceBalance;
        var w = world.Intelligence!;
        return Math.Clamp(b.Expose * w[target].Counter / 50 * (1 - w[country].Network(target) / 100), b.ExposeMin, b.ExposeMax);
    }

    public static int CollectMonths(World world, double network) =>
        Math.Max(1, world.Data.IntelligenceBalance.CollectMonths - (network >= world.Data.IntelligenceBalance.FastNetwork ? 1 : 0));

    public static (bool Allowed, string Reason) CanCollect(World world, string country, string target)
    {
        var b = world.Data.IntelligenceBalance;
        if (Mine(world, country) is not { } c || target == country || world.ById(target) is null)
            return (false, "Сведения собирают о других странах.");
        if (c.Operations.Any(o => o.Kind == Collect && o.Target == target))
            return (false, "Агенты уже собирают сведения.");
        if (c.Network(target) < b.CollectNetwork)
            return (false, $"Нужна сеть не меньше {Fmt.Number(b.CollectNetwork, 0)}.");
        if (c.Operations.Count(o => o.Kind == Collect) >= b.CollectMax)
            return (false, "Служба уже собирает сведения о других странах.");
        return (true, "");
    }

    public static bool StartCollect(World world, string country, string target)
    {
        if (!CanCollect(world, country, target).Allowed)
            return false;
        var c = world.Intelligence![country];
        c.Operations.Add(new IntelOperation
        {
            Kind = Collect, Target = target, Since = world.Date, Until = world.Date.AddMonths(CollectMonths(world, c.Network(target))),
        });
        return true;
    }

    public static (bool Allowed, string Reason) CanVet(World world, string country, string post)
    {
        if (Mine(world, country) is not { } c || world.Government?.Countries.GetValueOrDefault(country)?.Minister(post) is not { } minister)
            return (false, "На посту никого нет.");
        if (post == IntelligenceModel.DirectorPost)
            return (false, "Служба не проверяет собственного директора.");
        if (c.Operations.Any(o => o.Kind == Vet))
            return (false, "Идёт другая проверка: служба ведёт их по одной.");
        if (c.Checks.GetValueOrDefault(post) is { } last && last.Person == minister.Id && last.Found
            && last.Date.AddMonths(world.Data.IntelligenceBalance.VetCooldown) > world.Date)
            return (false, "Этого министра недавно проверяли.");
        return (true, "");
    }

    public static bool StartVet(World world, string country, string post)
    {
        if (!CanVet(world, country, post).Allowed)
            return false;
        world.Intelligence![country].Operations.Add(new IntelOperation
        {
            Kind = Vet, Target = post, Person = world.Government![country].Ministers[post].Id,
            Since = world.Date, Until = world.Date.AddMonths(world.Data.IntelligenceBalance.VetMonths),
        });
        return true;
    }

    /// <summary>Месяц: операции игрока, срок которых вышел, заканчиваются.</summary>
    public static void Month(World world)
    {
        if (world.PlayerCountry is not { } me || Mine(world, me) is not { } c)
            return;
        foreach (var op in c.Operations.Where(o => o.Kind is Collect or Vet && o.Until <= world.Date).ToList())
        {
            c.Operations.Remove(op);
            if (op.Kind == Collect)
                FinishCollect(world, me, c, op.Target);
            else
                FinishVet(world, me, c, op);
        }
    }

    static void FinishCollect(World world, string me, CountryIntelligence c, string target)
    {
        var b = world.Data.IntelligenceBalance;
        var r = IntelligenceModel.Rng(world, me, target, Collect);
        var name = world[target].Name;
        if (r.Chance(ExposeRisk(world, me, target)))
        {
            c.Networks[target] = c.Network(target) * (1 - b.ExposeLoss);
            DiplomacyModel.WarRelations(world, me, [(target, -b.ExposeRelations)]);
            world.Log(me, "intelligence", $"{name}: наших агентов поймали на сборе сведений. Отношения {Fmt.Signed(-b.ExposeRelations, 0)}, " +
                                          $"сеть там теперь {Fmt.Number(c.Network(target), 0)} из 100.", "spy_exposed");
            return;
        }
        if (!r.Chance(Math.Min(0.98, b.SuccessBase + b.SuccessNetwork * c.Network(target) / 100)))
        {
            world.Log(me, "intelligence", $"{name}: агенты вернулись ни с чем. Чем больше сеть, тем выше шанс удачи.", NewsModel.None);
            return;
        }
        c.Dossiers[target] = DossierWriter.Write(world, me, target, c.Network(target));
        world.Log(me, "intelligence", $"{name}: досье готово. Оно на экране «Разведка» (R).", NewsModel.None);
    }

    static void FinishVet(World world, string me, CountryIntelligence c, IntelOperation op)
    {
        var post = world.Data.Government.Posts.First(p => p.Id == op.Target);
        var g = world.Government![me];
        if (g.Minister(op.Target) is not { } minister || minister.Id != op.Person)
        {
            world.Log(me, "intelligence", $"Проверка прекращена: {Lower(post.Name)} уже сменился.", NewsModel.None);
            return;
        }
        var b = world.Data.IntelligenceBalance;
        var r = IntelligenceModel.Rng(world, me, op.Target, Vet);
        var found = r.Chance(Math.Min(0.97, b.VetBase + b.VetCounter * c.Counter / 100));
        var check = new MinisterCheck { Person = minister.Id, Name = minister.Name, Date = world.Date, Found = found };
        if (found)
        {
            check.Spin = MinistryReport.Spin(world.Data.ReportsBalance, minister.Competence, minister.Corruption, minister.Traits);
            check.Lines = DossierWriter.MinisterLines(world, me, post, minister, check.Spin);
        }
        c.Checks[op.Target] = check;
        var leak = b.VetLeak * ((g.Minister(IntelligenceModel.DirectorPost)?.Loyalty ?? 50) < 35 ? 2 : 1);
        var leaked = r.Chance(leak);
        if (leaked)
        {
            minister.Loyalty = Math.Max(1, minister.Loyalty - b.VetLoyalty);
            g.Version++;
        }
        world.Log(me, "intelligence", $"Проверка окончена. {post.Name} {minister.Name}: {(found ? DossierWriter.Verdict(check.Spin) : "улик собрать не удалось, можно проверить ещё раз")}." +
                                      (leaked ? $" Министр узнал о проверке и обижен: лояльность {Fmt.Signed(-b.VetLoyalty, 0)}." : ""), NewsModel.None);
    }

    static string Lower(string text) => text.Length == 0 ? text : char.ToLowerInvariant(text[0]) + text[1..];
}
