using Politeconomy.Sim.Data;
using Politeconomy.Sim.Diplomacy;
using Politeconomy.Sim.Events;
using Politeconomy.Sim.Government;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.News;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Science;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Intelligence;

/// <summary>
/// Чем кончаются тайные операции: раскрытие (скандал, санкции, событие у игрока), неудача или последствия; ежемесячная жизнь
/// подкупленных министров и благодарность партий, которым помогли. Отношения пересчитываются один раз в конце месяца
/// разведки. MODEL.md, «Тайные операции».
/// </summary>
public static class CovertEffects
{
    /// <summary>Месяц всех стран: закончить операции, чей срок вышел, подкупленные министры, благодарные партии, забытые поводы к войне.</summary>
    public static void Month(World world)
    {
        var w = world.Intelligence!;
        w.Pretexts.RemoveAll(p => p.Until <= world.Date);
        foreach (var (country, c) in w.Countries)
        {
            foreach (var op in c.Operations.Where(o => CovertOps.IsCovert(o) && o.Until <= world.Date).ToList())
            {
                c.Operations.Remove(op);
                if (world.Data.Operations.Operation(op.Kind) is { } record)
                    Finish(world, country, c, op, record);
            }
            Moles(world, country, c);
            Sponsored(world, country, c);
            foreach (var key in c.Cooldowns.Where(x => x.Value <= world.Date).Select(x => x.Key).ToList())
                c.Cooldowns.Remove(key);
        }
        DiplomacyModel.Flush(world);
    }

    static void Finish(World world, string country, CountryIntelligence c, IntelOperation op, OperationRecord record)
    {
        var target = op.Target;
        var name = world[target].Name;
        var player = country == world.PlayerCountry;
        c.Cooldowns[$"{op.Kind}:{target}"] = world.Date.AddMonths(world.Data.CovertBalance.CooldownMonths);
        // За месяцы операции всё могло измениться: выборы прошли, министр ушёл, технологию освоили сами.
        var choice = CovertOps.Choices(world, country, target, record).FirstOrDefault(x => x.Id == op.Choice);
        if (choice == null || (op.Kind == CovertOps.Bribe && world.Government![target].Ministers[op.Choice].Id != op.Person)
            || (op.Kind == CovertOps.Coup && target == world.PlayerCountry))
        {
            if (player)
                world.Log(country, "intelligence", $"{name}: операция «{record.Name}» свёрнута — обстоятельства изменились, она потеряла смысл.", NewsModel.None);
            return;
        }
        var r = IntelligenceModel.Rng(world, country, target, op.Kind);
        world.Intelligence!.Count(op.Kind, "finished");
        if (r.Chance(CovertOps.ExposeRisk(world, country, target, record)))
        {
            Expose(world, country, c, op, record);
            return;
        }
        if (!r.Chance(choice.Success))
        {
            if (player)
                world.Log(country, "intelligence", $"{name}: операция «{record.Name}» не удалась. Агентов не поймали, повторить можно через {Fmt.Plural(world.Data.CovertBalance.CooldownMonths, "месяц", "месяца", "месяцев")}.", NewsModel.None);
            return;
        }
        world.Intelligence.Count(op.Kind, "success");
        var result = Apply(world, country, c, op, r);
        if (player)
            world.Log(country, "intelligence", $"{name}: операция «{record.Name}» удалась. {result} О нашей роли никто не знает.", NewsModel.None);
    }

    /// <summary>
    /// Операцию раскрыли: сеть редеет, отношения с целью (а при перевороте — и с миром) хуже, цель отвечает санкциями,
    /// получает повод к войне; у себя дома глава теряет популярность. Если цель — игрок, отвечает он сам: приходит событие.
    /// </summary>
    static void Expose(World world, string country, CountryIntelligence c, IntelOperation op, OperationRecord record)
    {
        var b = world.Data.CovertBalance;
        var target = op.Target;
        var (us, them) = (world[country].Name, world[target].Name);
        var mine = country == world.PlayerCountry;
        world.Intelligence!.Count(op.Kind, "exposed");
        world.Intelligence[target].Caught.Add(new CaughtSpies(world.Date, country) { Operation = record.Name });
        c.Networks[target] = c.Network(target) * (1 - world.Data.IntelligenceBalance.ExposeLoss);
        var shifts = new List<(string, double)> { (target, -record.Relations) };
        if (op.Kind == CovertOps.Disinformation)
            shifts.Add((op.Choice, -b.DisinfoThird));
        if (record.WorldRelations > 0)
            shifts.AddRange(world.Countries.Where(x => x.Id != country && x.Id != target && !DiplomacyModel.Allies(world, country, x.Id)).Select(x => (x.Id, -record.WorldRelations)));
        var sanctions = target == world.PlayerCountry ? null : record.Sanctions;
        var imposed = DiplomacyModel.Covert(world, country, target, shifts, sanctions, record.BreakTreaties);
        if (record.Pretext)
        {
            world.Intelligence.Pretexts.RemoveAll(p => p.Victim == target && p.Culprit == country);
            world.Intelligence.Pretexts.Add(new WarPretext(target, country, world.Date.AddMonths(b.PretextMonths)));
        }
        if (record.Popularity != 0 && world[country].Regime != Regime.Authoritarian && world.Government?.Countries.GetValueOrDefault(country) is { } g)
            g.Leader.Popularity = Math.Clamp(g.Leader.Popularity + record.Popularity, 1, 99);
        // Министр, которого подкупали, уходит, даже если отказался: доверия к нему больше нет.
        if (op.Kind == CovertOps.Bribe)
        {
            Notice(world, target, "resignation", $"Министра подкупала чужая разведка ({us}). {op.ChoiceName} — отставка.");
            Dismiss(world, target, op.Choice, op.Person);
        }

        var answer = imposed switch { "full" => " Против нас введены жёсткие санкции.", "partial" => " Против нас введены частичные санкции.", _ => "" };
        if (mine)
            world.Log(country, "intelligence", $"{them}: наших агентов поймали, операция «{record.Name}» сорвана. Отношения {Fmt.Signed(-record.Relations, 0)}, " +
                $"сеть там теперь {Fmt.Number(c.Network(target), 0)} из 100.{answer}" + (record.BreakTreaties ? " Договоры разорваны." : "") +
                (record.Pretext ? " У этой страны теперь есть повод к войне против нас." : ""), NewsModel.None);
        NewsModel.Report(world, target, "spy_scandal", $"Шпионский скандал: {them} обвиняет страну «{us}» — {record.Scandal}" +
            (imposed != null ? $". В ответ введены {DiplomacyModel.SanctionName(imposed)} санкции." : "."), country);
        if (target == world.PlayerCountry && world.Data.Events.Event(record.Event) is { } e)
            EventModel.Fire(world, world[target], e, new EventInstance { Event = e.Id, Date = world.Date, Partner = country })
                ?.Why.Add($"Сорвана операция «{record.Name}»" + (op.ChoiceName.Length > 0 ? $" ({op.ChoiceName})" : "") + $"; отношения уже {Fmt.Signed(-record.Relations, 0)}");
    }

    /// <summary>Операция удалась: последствия. Возвращает итог словами (для журнала игрока).</summary>
    static string Apply(World world, string country, CountryIntelligence c, IntelOperation op, DeterministicRandom r)
    {
        var b = world.Data.CovertBalance;
        var target = op.Target;
        switch (op.Kind)
        {
            case CovertOps.StealTech:
            {
                var tech = world.Data.Science.Technologies.First(t => t.Id == op.Choice);
                var mine = world.Science![country];
                var cost = ScienceModel.Cost(world, world[country], tech);
                var before = mine.Progress.GetValueOrDefault(tech.Id);
                mine.Progress[tech.Id] = Math.Max(before, Math.Min(b.TechMax * cost, before + b.TechShare * cost));
                return $"Чертежи технологии «{tech.Name}» у наших учёных: сделано уже {Fmt.Number(mine.Progress[tech.Id] / cost * 100, 0)}% работы.";
            }
            case CovertOps.Disinformation:
                DiplomacyModel.Covert(world, target, op.Choice, [(op.Choice, -b.DisinfoRelations)], null, false);
                Notice(world, target, "diplomacy", $"В прессе появились документы, которые поссорили нас со страной «{world[op.Choice].Name}»: отношения {Fmt.Signed(-b.DisinfoRelations, 0)}. " +
                                                   "Похоже на фальшивку, но чью — неизвестно.");
                Notice(world, op.Choice, "diplomacy", $"В прессе появились документы, которые поссорили нас со страной «{world[target].Name}»: отношения {Fmt.Signed(-b.DisinfoRelations, 0)}. " +
                                                      "Похоже на фальшивку, но чью — неизвестно.");
                return $"Отношения с третьей страной ({world[op.Choice].Name}) у неё {Fmt.Signed(-b.DisinfoRelations, 0)}.";
            case CovertOps.Election:
            {
                var party = world.Politics![target].Party(op.Choice)!;
                party.Momentum += b.ElectionMomentum;
                c.Sponsored[target] = new SponsoredParty(party.Id, PoliticsModel.HeadParty(world, target) == party, world.Date, world.Date.AddMonths(b.SponsorMonths));
                return $"Партия {Fmt.Quote(party.Name)} получила деньги и эфир: её рейтинг пойдёт вверх.";
            }
            case CovertOps.Protests:
            {
                var s = world.Society![target];
                var k = Enumerable.Range(0, s.Radicalism.Length).Where(i => ProtestModel.CanProtest(world.Data, i) && s.Heads[i] > 0)
                    .OrderByDescending(i => s.Radicalism[i]).First();
                s.Radicalism[k] = Math.Min(100, s.Radicalism[k] + b.ProtestRadicalism);
                ProtestModel.Start(world, world[target], world.Politics![target], k, "foreign", b.ProtestStage);
                return $"На улицы вышли {ProtestModel.ClassName(world.Data, k).ToLowerInvariant()}.";
            }
            case CovertOps.Bribe:
            {
                var minister = world.Government![target].Ministers[op.Choice];
                c.Moles[target] = new Mole { Post = op.Choice, Person = minister.Id, Name = minister.Name, Since = world.Date };
                DiplomacyModel.Covert(world, country, target, [(target, b.MoleRelations)], null, false);
                return $"{op.ChoiceName} теперь работает на нас: досье будет обновляться само.";
            }
            case CovertOps.Sabotage:
                return Damage(world, target, op);
            default:
                return Overthrow(world, country, target, r);
        }
    }

    /// <summary>Во сколько раз слабее удар по большой экономике: одна диверсия не выключит её всю.</summary>
    static double Scale(World world, string target)
    {
        var b = world.Data.CovertBalance;
        return Math.Clamp(Math.Sqrt(b.SabotageGdp / Math.Max(1, world.Economy![target].GdpUsd)), b.SabotageMin, 1);
    }

    static string Damage(World world, string target, IntelOperation op)
    {
        var b = world.Data.CovertBalance;
        var scale = Scale(world, target);
        string done;
        if (op.Choice == CovertOps.PowerPlants)
        {
            var energy = world.Energy![target];
            for (var t = 0; t < energy.Capacity.Length; t++)
                energy.Capacity[t] *= 1 - b.SabotagePower * scale;
            done = $"электростанции потеряли {Fmt.Number(b.SabotagePower * scale * 100, 1)}% мощности";
        }
        else if (op.Choice == CovertOps.Projects)
        {
            foreach (var p in world.Infrastructure![target].Projects.Where(p => !p.Done))
                p.Ends = p.Ends.AddMonths(b.SabotageMonths);
            done = $"стройки задержатся на {Fmt.Plural(b.SabotageMonths, "месяц", "месяца", "месяцев")}";
        }
        else
        {
            var infra = world.Infrastructure![target];
            var t = world.Data.Infrastructure.Types.FindIndex(x => x.Id == op.Choice);
            infra.Condition[t] = Math.Max(world.Data.InfrastructureBalance.ConditionMin, infra.Condition[t] - b.SabotageInfra * scale);
            done = $"{op.ChoiceName.ToLowerInvariant()} — состояние хуже на {Fmt.Number(b.SabotageInfra * scale * 100, 1)}%";
        }
        Notice(world, target, "intelligence", $"Диверсия: {done}. Исполнители скрылись, заказчик неизвестен.");
        NewsModel.Report(world, target, "sabotage", $"{world[target].Name}: серия взрывов и аварий. Власти говорят о диверсии, виновных не нашли.");
        return char.ToUpperInvariant(done[0]) + done[1..] + ".";
    }

    /// <summary>Власть берут военные, если армия недовольна больше элит, иначе — свои же приближённые. Новая власть нам обязана.</summary>
    static string Overthrow(World world, string country, string target, DeterministicRandom r)
    {
        var place = world[target];
        var p = world.Politics![target];
        if (place.System != PoliticalSystem.MilitaryRegime && p.Security.ArmyLoyalty <= PowerModel.Elite(world, p) + 20 * (r.NextDouble() - 0.5))
            PowerModel.MilitaryCoup(world, place, p);
        else
            PowerModel.PalaceCoup(world, place, p);
        DiplomacyModel.Covert(world, country, target, [(target, world.Data.CovertBalance.CoupRelations)], null, false);
        return $"Власть сменилась: страну возглавил {world.Government![target].Leader.Name}. Отношения {Fmt.Signed(world.Data.CovertBalance.CoupRelations, 0)}.";
    }

    /// <summary>Подкупленные министры: сеть растёт, досье обновляется, контрразведка может раскрыть; ушёл с поста — связь потеряна.</summary>
    static void Moles(World world, string country, CountryIntelligence c)
    {
        var b = world.Data.CovertBalance;
        var player = country == world.PlayerCountry;
        foreach (var (target, mole) in c.Moles.ToList())
        {
            var name = world[target].Name;
            if (world.Government?.Countries.GetValueOrDefault(target)?.Minister(mole.Post)?.Id != mole.Person)
            {
                c.Moles.Remove(target);
                if (player)
                    world.Log(country, "intelligence", $"{name}: наш человек в правительстве, {mole.Name}, потерял пост. Связь оборвана.", NewsModel.None);
                continue;
            }
            if (mole.Since == world.Date)
                continue;
            if (IntelligenceModel.Rng(world, country, target, "mole").Chance(b.MoleExpose * world.Intelligence![target].Counter / 50))
            {
                c.Moles.Remove(target);
                world.Intelligence[target].Caught.Add(new CaughtSpies(world.Date, country) { Operation = "подкупленный министр" });
                DiplomacyModel.Covert(world, country, target, [(target, -b.MoleExposeRelations)], null, false);
                Dismiss(world, target, mole.Post, mole.Person);
                if (player)
                    world.Log(country, "intelligence", $"{name}: нашего человека в правительстве раскрыли. {mole.Name} в отставке, отношения {Fmt.Signed(-b.MoleExposeRelations, 0)}.", NewsModel.None);
                Notice(world, target, "intelligence", $"Контрразведка раскрыла предателя: {mole.Name} работал на страну «{world[country].Name}» и отправлен в отставку. Отношения {Fmt.Signed(-b.MoleExposeRelations, 0)}.");
                NewsModel.Report(world, target, "spy_scandal", $"Шпионский скандал: в правительстве страны «{name}» раскрыт министр, работавший на страну «{world[country].Name}».", country);
                continue;
            }
            c.Networks[target] = Math.Min(100, c.Network(target) + b.MoleNetwork);
            var months = (world.Date.Year - mole.Since.Year) * 12 + world.Date.Month - mole.Since.Month;
            if (player && months % b.MoleDossierMonths == 0)
                c.Dossiers[target] = DossierWriter.Write(world, country, target, Math.Max(c.Network(target), world.Data.IntelligenceBalance.DossierLevels[^1]));
        }
    }

    /// <summary>Партия, которой помогли, возглавила страну — отношения лучше; не успела за срок — забыто.</summary>
    static void Sponsored(World world, string country, CountryIntelligence c)
    {
        var b = world.Data.CovertBalance;
        foreach (var (target, x) in c.Sponsored.ToList())
        {
            var head = PoliticsModel.HeadParty(world, target);
            // Партия, которая уже была у власти, благодарна только за новую победу на выборах.
            var won = head?.Id == x.Party && (!x.WasHead || world.Politics![target].Elections.Any(e => e.Date > x.Since));
            if (!won && x.Until > world.Date)
                continue;
            c.Sponsored.Remove(target);
            if (!won)
                continue;
            DiplomacyModel.Covert(world, country, target, [(target, b.SponsorRelations)], null, false);
            if (country == world.PlayerCountry)
                world.Log(country, "intelligence", $"{world[target].Name}: партия {Fmt.Quote(head!.Name)}, которой мы помогли, у власти и помнит об этом. Отношения {Fmt.Signed(b.SponsorRelations, 0)}.", NewsModel.None);
        }
    }

    /// <summary>Раскрытый министр уходит; преемник — от генератора политики, как при смене кабинета.</summary>
    static void Dismiss(World world, string country, string post, int person)
    {
        var g = world.Government![country];
        if (g.Minister(post) is not { } minister || minister.Id != person)
            return;
        var successor = CharacterFactory.Create(world, world[country], world.Data.Government.Posts.First(p => p.Id == post), leader: false, PoliticsModel.Rng(world));
        PoliticsModel.Affiliate(world, country, successor, minister.Party);
        g.Ministers[post] = successor;
        g.Candidates.Remove(post);
        g.Version++;
    }

    /// <summary>Запись в журнал, если это страна игрока: он видит последствия чужой операции, но не знает, чья она.</summary>
    static void Notice(World world, string country, string kind, string text)
    {
        if (country == world.PlayerCountry)
            world.Log(country, kind, text, NewsModel.None);
    }
}
