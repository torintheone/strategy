using Politeconomy.Sim.Companies;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Diplomacy;
using Politeconomy.Sim.Industry;
using Politeconomy.Sim.Infrastructure;
using Politeconomy.Sim.Regions;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Ai;

/// <summary>
/// Хозяйство страны под управлением ИИ: договоры о поставках того, что она ввозит, национализация и продажа компаний по взглядам
/// правящей партии, управление крупнейшими государственными компаниями, заводы и электростанции, помощь своим регионам. Правила и цены — те же, что у игрока.
/// Случайность своя (<see cref="CompanyModel.Rng(Model.World, string, string)"/>), месяцы решений разнесены по странам. MODEL.md, «ИИ стран: хозяйство».
/// </summary>
public static class AiEconomy
{
    public static void Consider(AiTurn turn) => Consider(turn, turn.World.Data.AiEconomyBalance);

    public static void Consider(AiTurn turn, AiEconomyBalance b)
    {
        var world = turn.World;
        if (world.Industry == null || world.Companies == null || world.Infrastructure == null)
            return;
        var month = world.Date.Year * 12 + world.Date.Month + world.Diplomacy!.Index.GetValueOrDefault(turn.Id) * 7;
        // Решения о хозяйстве идут в список решений страны под своим видом, а не «дипломатией».
        var note = world.Diplomacy.OnNote;
        try
        {
            if (month % b.SupplyMonths == 0)
            {
                world.Diplomacy.OnNote = text => turn.Record("supply", text);
                Supply(turn, b);
            }
            if ((month + 3) % b.CompanyMonths == 0)
            {
                world.Diplomacy.OnNote = text => turn.Record("company", text);
                Deal(turn, b);
                Manage(turn, b);
            }
            if ((month + 5) % b.SiteMonths == 0)
            {
                world.Diplomacy.OnNote = text => turn.Record("project", text);
                Build(turn, b);
            }
            if ((month + 7) % b.RegionMonths == 0)
            {
                world.Diplomacy.OnNote = text => turn.Record("region", text);
                Regions(turn, b);
            }
        }
        finally
        {
            world.Diplomacy.OnNote = note;
        }
    }

    /// <summary>Поставки: товар, ввоз которого без договоров весит больше всего, — у страны с лучшими отношениями и достаточным запасом. С игроком ИИ сам не подписывает.</summary>
    static void Supply(AiTurn turn, AiEconomyBalance b)
    {
        var world = turn.World;
        var c = world.Industry![turn.Id];
        if (world.Industry.Deals.Count(d => d.Buyer == turn.Id) >= b.SupplyMax)
            return;
        var gdp = Math.Max(1e-9, world.Economy![turn.Id].RealGdp);
        var goods = world.Data.Chains.Goods;
        var needs = Enumerable.Range(0, goods.Count).Select(g => (Good: g, Weight: SupplyDeals.Open(world, turn.Id, g) * c.DemandGoods[g] / gdp))
            .Where(x => x.Weight >= b.SupplyNeed).OrderByDescending(x => x.Weight).ThenBy(x => x.Good).Take(3);
        foreach (var (g, weight) in needs)
        {
            var half = SupplyDeals.Open(world, turn.Id, g) * world.Data.SupplyDealsBalance.Sizes[1] * c.DemandGoods[g];
            var seller = world.Countries.Where(s => s.Id != turn.Id && s.Id != world.PlayerCountry && SupplyDeals.Spare(world, s.Id, g) >= half)
                .OrderByDescending(s => DiplomacyModel.Relations(world, turn.Id, s.Id) + 100 * DiplomacyModel.TradeShare(world, turn.Id, s.Id))
                .ThenBy(s => s.Id, StringComparer.Ordinal).FirstOrDefault();
            if (seller == null)
                continue;
            turn.Why = $"страна ввозит этот товар на {Fmt.Number(weight * 100, 1)}% ВВП, а обещаний нет; отношения {Fmt.Signed(DiplomacyModel.Relations(world, turn.Id, seller.Id), 0)}";
            if (SupplyDeals.Sign(world, turn.Id, seller.Id, turn.Id, goods[g].Industry, 1))
                return;
        }
    }

    /// <summary>Сделка с компанией: в долговом кризисе продают; правые продают, левые выкупают, левые недемократии могут и забрать.</summary>
    static void Deal(AiTurn turn, AiEconomyBalance b)
    {
        var world = turn.World;
        var country = turn.Country;
        var crisis = AiModel.Assess(world, country).DebtCrisis(turn.Balance);
        var view = (Politics.PoliticsModel.HeadParty(world, turn.Id)?.Position[0] ?? 0) / 100;
        var r = CompanyModel.Rng(world, turn.Id, "ai");
        var (act, side) = (r.NextDouble(), r.NextDouble());
        var sell = crisis || view > b.Lean;
        if (!sell && view > -b.Lean || act >= (crisis ? b.CrisisSale : b.DealChance * Math.Abs(view)))
            return;
        var take = !sell && view < -b.TakeLean && country.Regime != Model.Regime.Democracy && side < 0.5;
        var actions = sell ? new[] { side < 0.5 ? CompanyControl.SellHome : CompanyControl.SellAbroad, CompanyControl.SellHome } : [take ? CompanyControl.Take : CompanyControl.Buy];
        var tax = CompanyModel.TaxRate(world, country);
        var gdp = world.Economy![turn.Id].GdpUsd;
        var companies = world.Companies![turn.Id].List.Where(x => x.Ownership == Company.State == sell)
            .Select(x => (x, Value: CompanyDeals.Value(world, country, x, tax))).Where(x => sell || x.Value * world.Data.CompaniesBalance.BuyPremium <= b.BuyMax * gdp)
            .OrderByDescending(x => x.Value).ThenBy(x => x.x.Id).Take(5).ToList();
        if (companies.Count == 0)
            return;
        var chosen = companies[r.Next(0, companies.Count)].x;
        turn.Why = crisis ? "долг слишком дорог, нужны деньги" : sell ? "правящая партия за рынок и частных хозяев" : "правящая партия за государственную собственность";
        foreach (var action in actions)
            if (CompanyDeals.Make(world, turn.Id, chosen.Id, action))
                return;
    }

    /// <summary>Крупнейшие государственные компании: директор по вкусу правительства, цены и наём — по обстановке, вложения — если важен рост.</summary>
    static void Manage(AiTurn turn, AiEconomyBalance b)
    {
        var world = turn.World;
        var country = turn.Country;
        var s = AiModel.Assess(world, country);
        var crisis = s.DebtCrisis(turn.Balance);
        var price = crisis ? 1 : s.ElectionSoon && turn.Ai.Reelection > 0.3 ? -1 : 0;
        var hiring = crisis ? -1 : s.JobsCrisis(turn.Balance) ? 1 : 0;
        var invest = !crisis && turn.Ai.Growth >= b.InvestGrowth ? 1 : 0;
        var own = world.Companies![turn.Id].List.Where(x => x.Ownership == Company.State)
            .OrderByDescending(x => x.Share * world.Economy![turn.Id].Output[CompanyModel.Index(world.Data, x.Industry)]).ThenBy(x => x.Id).Take(b.Managed).ToList();
        foreach (var x in own)
        {
            // Все распоряжения одной компании — одна строка в списке решений; возврат к обычному порядку в него не пишется.
            var orders = new List<string>();
            world.Diplomacy!.OnNote = orders.Add;
            turn.Why = crisis ? "долг слишком дорог: компания должна зарабатывать" : hiring > 0 ? "безработица высока" : price < 0 ? "скоро выборы, людям нужны низкие цены" : $"приоритеты: {AiModel.Describe(turn.Ai)}";
            var changes = new List<string>();
            if (CompanyControl.SetPrice(world, turn.Id, x.Id, price) && price != 0)
                changes.Add(price < 0 ? "цены ниже обычных" : "цены выше обычных");
            if (CompanyControl.SetHiring(world, turn.Id, x.Id, hiring) && hiring != 0)
                changes.Add(hiring < 0 ? "часть работников сокращают" : "нанимают больше людей");
            if (CompanyControl.SetInvest(world, turn.Id, x.Id, invest) && invest > 0)
                changes.Add("строят новые мощности");
            if (changes.Count > 0)
                turn.Record("company", $"Государственная компания {Fmt.Quote(x.Name)}: {string.Join(", ", changes)}.");
            if (x.Director != null)
                continue;
            var loyal = turn.Ai.Power > turn.Ai.Growth;
            var director = CompanyControl.Candidates(world, country, x).MaxBy(d => loyal && d.Kind == "loyalist" ? 100 : d.Competence - 0.3 * d.Corruption)!;
            turn.Why = loyal ? "правительству важнее верность" : "правительству важнее дело";
            if (CompanyControl.Appoint(world, turn.Id, x.Id, director.Name) && orders.Count > 0)
                turn.Record("company", orders[^1]);
        }
    }

    /// <summary>Стройка: станция, если не хватает электричества, иначе завод там, где страна больше всего зависит от ввоза; место — самое дешёвое из людных областей.</summary>
    static void Build(AiTurn turn, AiEconomyBalance b)
    {
        var world = turn.World;
        var country = turn.Country;
        var c = world.Infrastructure![turn.Id];
        var e = world.Economy![turn.Id];
        if (turn.Ai.Growth < b.SiteGrowth || AiModel.Assess(world, country).DebtCrisis(turn.Balance) || c.Projects.Count(p => p.Region != null) >= b.SiteMax)
            return;
        var regions = world.Regions.Where(r => r.Owner == turn.Id && r.Controller == turn.Id).OrderByDescending(r => r.Info.Population).ThenBy(r => r.Id, StringComparer.Ordinal).Take(5).ToList();
        if (regions.Count == 0)
            return;
        var industry = world.Industry![turn.Id];
        var shortage = world.Energy?.Countries.GetValueOrDefault(turn.Id)?.Shortage ?? 0;
        var dark = shortage >= b.SiteShortage;
        double Need(ProjectRecord p) => SupplyDeals.Good(world.Data, p.Industry!) is >= 0 and var g ? (1 - industry.OwnGoods[g]) * industry.DemandGoods[g] / Math.Max(1e-9, e.RealGdp) : 0;
        var options = world.Data.Infrastructure.Projects.Where(p => dark ? p.Plant != null : p.Industry != null)
            .Select(p => (Record: p, Size: InfrastructureModel.Quote(world, country, p, null, 2).Cost <= b.SiteCost / 10 ? 2 : 1))
            .Select(x => (x.Record, x.Size, Offer: InfrastructureModel.Quote(world, country, x.Record, null, x.Size)))
            .Where(x => x.Offer.Unavailable == null && x.Offer.Cost <= b.SiteCost)
            // Станция — самая дешёвая за ту же выработку, завод — по весу ввоза его товара.
            .Select(x => (x.Record, x.Size, x.Offer, Score: dark ? -x.Offer.Cost / Math.Max(1e-9, x.Offer.Power) : Need(x.Record)))
            .Where(x => dark || x.Score > 0.001)
            .OrderByDescending(x => x.Score).ThenBy(x => x.Record.Id, StringComparer.Ordinal).ToList();
        if (options.Count == 0)
            return;
        // Два завода одного товара весят одинаково: выбирает своя случайность.
        var best = options.Where(x => x.Score >= options[0].Score).ToList();
        var (record, size, offer, _) = best[CompanyModel.Rng(world, turn.Id, "ai-site").Next(0, best.Count)];
        var region = regions.OrderBy(r => SiteModel.At(world.Data, record, r.Id, offer.Jobs).Cost).ThenByDescending(r => r.Info.Population).ThenBy(r => r.Id, StringComparer.Ordinal).First();
        var poor = e.Debt / Math.Max(1, e.NominalGdp) > b.SiteDebt;
        if (poor && !offer.PppAllowed)
            return;
        turn.Why = dark ? $"не хватает {Fmt.Number(shortage * 100, 0)}% электричества" : $"этого товара страна ввозит на {Fmt.Number(Need(record) * 100, 1)}% ВВП";
        InfrastructureModel.Start(world, turn.Id, record.Id, poor ? "ppp" : "budget", region: region.Id, size: size);
    }

    /// <summary>Помощь региону: сначала тому, где начался протест, потом самому недовольному. Чем помочь, решает его главная беда.</summary>
    static void Regions(AiTurn turn, AiEconomyBalance b)
    {
        var world = turn.World;
        var e = world.Economy![turn.Id];
        if (world.RegionLife is not { } all || all.Countries[turn.Id].Programs.Count >= b.RegionMax || e.Debt / Math.Max(1, e.NominalGdp) > b.RegionDebt)
            return;
        // Ход страны бывает и посреди месяца: регионы считаются заново, чтобы загрузка сохранения не меняла решение.
        RegionModel.Forget(world, turn.Id);
        var regions = RegionModel.Of(world, turn.Id);
        if (regions.Count < 3)
            return;
        var jobless = e.Unemployment * 100;
        var average = regions.Sum(r => r.Share * r.Mood);
        var protests = world.Politics?.Countries.GetValueOrDefault(turn.Id)?.Protests.Where(p => p is { Stage: >= 1, Regions.Count: > 0 }).Select(p => p.Regions[0]).ToHashSet(StringComparer.Ordinal) ?? [];
        bool Jobless(RegionLife r) => r.Unemployment > jobless * b.RegionJobs && r.Unemployment > jobless + b.RegionJobsGap;
        foreach (var r in regions.Where(r => protests.Contains(r.Id) || r.Mood < average - b.RegionMood || Jobless(r))
                     .OrderByDescending(r => protests.Contains(r.Id)).ThenBy(r => r.Mood).ThenBy(r => r.Id, StringComparer.Ordinal))
        {
            var work = Jobless(r);
            var id = work ? "jobs" : r.Income < 0.85 ? "roads" : protests.Contains(r.Id) ? "payments" : "services";
            var program = world.Data.RegionEconomy.Programs.First(p => p.Id == id);
            if (RegionActions.Cost(r, program) > b.RegionCost)
                continue;
            turn.Why = protests.Contains(r.Id) ? "здесь начался протест"
                : work ? $"безработица здесь {Fmt.Value("percent", r.Unemployment)}, а по стране {Fmt.Value("percent", jobless)}"
                : $"люди здесь злее, чем по стране: настроение {Fmt.Number(r.Mood, 0)} против {Fmt.Number(average, 0)}";
            if (RegionActions.Help(world, turn.Id, r.Id, id))
                return;
        }
    }
}
