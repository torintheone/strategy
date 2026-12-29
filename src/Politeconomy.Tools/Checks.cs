using System.Diagnostics;
using Politeconomy.Sim;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Economy;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Government;
using Politeconomy.Sim.Infrastructure;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Text;

namespace Politeconomy.Tools;

/// <summary>Проверки правдоподобия для команды check: каждая печатает итог и возвращает число нарушений.</summary>
static class Checks
{
    // ТЗ, этап 6: без игрока за 50 лет не меньше 90% стран не впадают в коллапс (Politeconomy.Sim.Ai.Collapse).
    public static int CollapseCheck(World world)
    {
        var collapsed = world.Countries.Select(c => (c.Id, Reasons: Politeconomy.Sim.Ai.Collapse.Reasons(world, c))).Where(x => x.Reasons.Count > 0).ToList();
        var share = 1 - collapsed.Count / (double)world.Countries.Count;
        Console.WriteLine($"Без коллапса {share:P0} стран (нужно не меньше 90%); в коллапсе {collapsed.Count}: " +
                          string.Join("; ", collapsed.Select(x => $"{x.Id} ({string.Join(", ", x.Reasons)})")));
        if (share >= 0.9)
            return 0;
        Console.Error.WriteLine("ОШИБКА в коллапсе больше 10% стран");
        return 1;
    }

    // ИИ стран: решения есть у каждой страны и у каждого — причина; законы меняются в меру (в среднем не больше одного
    // в 4 года на страну), санкций не стало вдвое больше или меньше, чем на старте.
    public static int AiCheck(World world, int years)
    {
        var ai = world.Ai!;
        var silent = ai.Countries.Where(kv => kv.Key != world.PlayerCountry && kv.Value.Decisions.Count == 0).Select(kv => kv.Key).ToList();
        var unexplained = ai.Countries.Values.SelectMany(c => c.Decisions).Count(d => string.IsNullOrWhiteSpace(d.Why));
        var laws = ai.Counts.GetValueOrDefault("law");
        var perCountry = laws / (double)Math.Max(1, ai.Countries.Count) / Math.Max(1, years) * 4;
        var sanctions = world.Diplomacy!.Sanctions.Count;
        var start = world.Data.Diplomacy.Sanctions.Sum(s => s.By.Count);
        Console.WriteLine("ИИ: решений " + string.Join(", ", ai.Counts.Select(kv => $"{kv.Key} {kv.Value}")) +
                          $"; законов на страну за 4 года {perCountry:F2}; санкций {sanctions} (на старте {start}); договоров {world.Diplomacy.Treaties.Count}; " +
                          $"резолюций {world.Diplomacy.Resolutions.Count}; без решений {silent.Count}, без причины {unexplained}.");
        if (silent.Count == 0 && unexplained == 0 && perCountry <= 1 && sanctions >= start / 2 && sanctions <= start * 2)
            return 0;
        Console.Error.WriteLine("ОШИБКА ИИ ведёт себя странно: молчит, не объясняет решений или слишком часто меняет законы и санкции");
        return 1;
    }

    // Наука в конце прогона: открыто от 4 до 16 технологий, которых на старте не знал никто; у типичной страны
    // технологический уровень — от 30 до 100%.
    public static int ScienceCheck(World world)
    {
        var discoveries = world.Science!.Discoveries;
        var levels = world.Countries.Select(c => c.Stat("technology_level_pct")).OrderBy(x => x).ToList();
        var median = levels[levels.Count / 2];
        Console.WriteLine($"Наука: открыто нового {discoveries.Count} (" + string.Join(", ", discoveries.OrderBy(kv => kv.Value.Date)
            .Select(kv => $"{kv.Key} — {kv.Value.Country} {kv.Value.Date.Year}")) + $"); технологический уровень типичной страны {median:F0}%.");
        if (discoveries.Count is < 4 or > 16 || median is < 30 or > 100)
        {
            Console.WriteLine("  НАРУШЕНИЕ: наука идёт слишком быстро или слишком медленно");
            return 1;
        }
        return 0;
    }

    /// <summary>Доля выпуска страны, которую режет перегрузка инфраструктуры (потери отраслей, взвешенные по выпуску).</summary>
    static double OutputLoss(World world, string id, CountryInfrastructure c)
    {
        var output = world.Economy![id].Output;
        double total = 0, lost = 0;
        for (var i = 0; i < output.Length && i < c.Cut.Length; i++)
        {
            total += output[i];
            lost += output[i] * c.Cut[i];
        }
        return total > 0 ? lost / total : 0;
    }

    /// <summary>Перегрузка инфраструктуры на 1 января: какую долю выпуска она режет, по странам.</summary>
    public static void RecordOverload(World world, Dictionary<string, List<double>> overload)
    {
        if (world.Infrastructure is null)
            return;
        foreach (var (id, c) in world.Infrastructure.Countries)
        {
            if (!overload.TryGetValue(id, out var list))
                overload[id] = list = [];
            list.Add(OutputLoss(world, id, c));
        }
    }

    // Инфраструктура в конце прогона: перегрузка, которая режет больше OverloadLoss выпуска страны в среднем за последние
    // OverloadYears лет, — не больше чем у двадцатой части стран; среднее состояние — от 55 до 95%. Доля всего выпуска, а не
    // самой задетой отрасли (у крошечной отрасли с большим весом вида потеря выходит до cut_max от 2% нехватки), и среднее за
    // несколько лет, а не один день: нагрузка портов идёт за торговлей и скачет вместе с ценой нефти (D-315).
    const int OverloadYears = 5;
    const double OverloadLoss = 0.02;

    public static int InfrastructureCheck(World world, IReadOnlyDictionary<string, List<double>>? overload = null)
    {
        var all = world.Infrastructure!.Countries;
        double Overload(string id, CountryInfrastructure c)
        {
            if (overload?.GetValueOrDefault(id) is not { Count: > 0 } years)
                return OutputLoss(world, id, c);
            return years.Skip(Math.Max(0, years.Count - OverloadYears)).Average();
        }
        var losses = all.ToDictionary(kv => kv.Key, kv => Overload(kv.Key, kv.Value));
        var choked = losses.Where(kv => kv.Value > OverloadLoss).Select(kv => kv.Key).ToList();
        var condition = world.Countries.Average(c => c.Stat("infrastructure_condition_pct"));
        Console.WriteLine($"Инфраструктура: перегрузка режет больше {100 * OverloadLoss:F0}% выпуска (в среднем за {OverloadYears} лет) у {choked.Count} стран{(choked.Count > 0 ? " (" + string.Join(", ", choked.Take(10)) + ")" : "")}, " +
                          $"состояние в среднем {condition:F0}%; больше всего теряют " +
                          string.Join(", ", losses.OrderByDescending(kv => kv.Value).Take(5).Select(kv => $"{kv.Key} {100 * kv.Value:F1}%")) + ".");
        if (choked.Count > all.Count / 20 || condition is < 55 or > 95)
        {
            Console.WriteLine("  НАРУШЕНИЕ: инфраструктура ушла слишком далеко от старта");
            return 1;
        }
        return 0;
    }

    // Энергетика в конце прогона: отключения (нехватка больше 5%) — не больше чем у двадцатой части стран, цена
    // электричества в среднем — от 50 до 200 к старту.
    public static int EnergyCheck(World world)
    {
        var all = world.Energy!.Countries;
        var blackouts = all.Where(kv => kv.Value.Shortage > 0.05).Select(kv => kv.Key).ToList();
        var price = all.Values.Average(c => c.Price);
        var lowCarbon = world.Countries.Average(c => c.Stat("low_carbon_power_pct"));
        Console.WriteLine($"Энергетика: отключения (нехватка больше 5%) у {blackouts.Count} стран{(blackouts.Count > 0 ? " (" + string.Join(", ", blackouts.Take(10)) + ")" : "")}, " +
                          $"цена электричества в среднем {price:F0} к старту, чистое электричество {lowCarbon:F0}% в среднем по странам.");
        if (blackouts.Count > all.Count / 20 || price is < 50 or > 200)
        {
            Console.WriteLine("  НАРУШЕНИЕ: энергетика ушла слишком далеко от старта");
            return 1;
        }
        return 0;
    }

    // Жильё, преступность, загрязнение в конце прогона: острая нехватка жилья (больше 30%) — не больше чем у десятой части
    // стран, преступность и загрязнение в среднем не уходят от старта дальше чем на 15 пунктов.
    public static int LivingCheck(World world)
    {
        var all = world.Living!.Countries.Values.ToList();
        var shortage = all.Count(c => c.Housing < c.Desired * 0.7);
        var crime = all.Average(c => c.Crime - c.Crime0);
        var pollution = all.Average(c => c.Pollution - c.Pollution0);
        Console.WriteLine($"Условия жизни: острая нехватка жилья у {shortage} стран из {all.Count}; преступность в среднем {crime:+0.0;-0.0} к старту, " +
                          $"загрязнение {pollution:+0.0;-0.0}. Больше всего выросла преступность: " +
                          string.Join(", ", world.Living.Countries.OrderByDescending(kv => kv.Value.Crime - kv.Value.Crime0).Take(5).Select(kv => $"{kv.Key} {kv.Value.Crime0:F0}→{kv.Value.Crime:F0}")) +
                          "; загрязнение: " +
                          string.Join(", ", world.Living.Countries.OrderByDescending(kv => kv.Value.Pollution - kv.Value.Pollution0).Take(5).Select(kv => $"{kv.Key} {kv.Value.Pollution0:F0}→{kv.Value.Pollution:F0}")));
        if (shortage > all.Count / 10 || Math.Abs(crime) > 15 || Math.Abs(pollution) > 15)
        {
            Console.WriteLine("  НАРУШЕНИЕ: условия жизни ушли слишком далеко от старта");
            return 1;
        }
        return 0;
    }

    // Смена власти без выборов за прогон: сколько каких событий; режимы не должны массово рушиться.
    public static int PowerCheck(World world, Dictionary<string, (PoliticalSystem System, Regime Regime)> start, bool randomLaws = false)
    {
        var changes = world.Politics!.Countries.SelectMany(kv => kv.Value.Changes.Select(c => (Country: kv.Key, Change: c))).ToList();
        var kinds = changes.GroupBy(x => x.Change.Kind).ToDictionary(g => g.Key, g => g.Count());
        string[] order = ["no_confidence", "impeachment", "palace_coup", "military_coup", "handover", "revolution", "plot"];
        string[] names = ["вотумов недоверия", "импичментов", "дворцовых переворотов", "военных переворотов", "передач власти хунтой", "революций"];
        Console.WriteLine("Смена власти без выборов: " + string.Join(", ", order.Select((k, i) => $"{names[i]} {kinds.GetValueOrDefault(k)}")) + ".");
        var military = world.Countries.Count(c => c.System == PoliticalSystem.MilitaryRegime);
        var militaryStart = start.Values.Count(x => x.System == PoliticalSystem.MilitaryRegime);
        var democracies = world.Countries.Count(c => c.Regime == Regime.Democracy);
        var democraciesStart = start.Values.Count(x => x.Regime == Regime.Democracy);
        Console.WriteLine($"  военных режимов: было {militaryStart}, стало {military}; демократий: было {democraciesStart}, стало {democracies}. " +
                          "Чаще всего: " + string.Join(", ", changes.GroupBy(x => x.Country).OrderByDescending(g => g.Count()).Take(8).Select(g => $"{g.Key} {g.Count()}")));
        var failures = 0;
        if (military > militaryStart + 25 || democracies < democraciesStart * 0.8 || kinds.GetValueOrDefault("military_coup") > 150)
        {
            // Со случайными законами хунты — ожидаемое следствие (запреты, цензура и призыв в случайных странах), а не поломка (D-277).
            Console.WriteLine(randomLaws ? "  для сведения: со случайными законами переворотов больше нормы" : "  НАРУШЕНИЕ: перевороты слишком часты");
            failures += randomLaws ? 0 : 1;
        }
        return failures;
    }

    // Протесты: массовые идут в 0,1–15% стран-месяцев (в кризисных странах), восстания — не больше 2%.
    public static int ProtestsCheck((int Months, int Any, int Mass, int Uprising) u)
    {
        double Share(int n) => u.Months > 0 ? (double)n / u.Months : 0;
        Console.WriteLine($"Протесты: хоть какие-то — в {Share(u.Any):P1} стран-месяцев, массовые и сильнее — в {Share(u.Mass):P1}, восстания — в {Share(u.Uprising):P2}.");
        if (Share(u.Mass) is < 0.001 or > 0.15 || Share(u.Uprising) > 0.02)
        {
            Console.WriteLine("  НАРУШЕНИЕ: протестов слишком мало или слишком много");
            return 1;
        }
        return 0;
    }

    // Группы интересов в конце прогона: одобрение не сваливается в крайности (враждебных — меньше четверти, у групп
    // в среднем 35–65), давление групп на рост и ставки умеренное.
    public static int GroupsCheck(World world, GameData data, bool randomLaws = false)
    {
        var approvals = world.Politics!.Countries.Values.SelectMany(p => p.Groups.Select(g => g.Approval)).ToList();
        var hostile = approvals.Count(a => a < 25) / (double)approvals.Count;
        var happy = approvals.Count(a => a > 75) / (double)approvals.Count;
        var growth = world.Politics.Countries.Values.Select(p => p.GroupEffects.GetValueOrDefault("potential_growth")).ToList();
        var spread = world.Politics.Countries.Values.Select(p => p.GroupEffects.GetValueOrDefault("spread")).ToList();
        var byGroup = data.InterestGroups.Groups.Select((r, i) => $"{r.Name} {world.Politics.Countries.Values.Where(p => p.Groups.Count > i).Average(p => p.Groups[i].Approval):F0}");
        Console.WriteLine($"Группы интересов: одобрение в среднем {approvals.Average():F1}, враждебных (<25) {hostile:P0}, восторженных (>75) {happy:P0}; " +
                          $"давление на рост от {growth.Min():F2} до {growth.Max():F2} п. п., на ставки от {spread.Min():F2} до {spread.Max():F2} п. п.");
        Console.WriteLine("  по группам: " + string.Join(", ", byGroup));
        var failures = 0;
        if (hostile > 0.25 || happy > 0.25)
        {
            Console.WriteLine("  НАРУШЕНИЕ: слишком много групп в крайностях");
            failures++;
        }
        var means = data.InterestGroups.Groups.Select((_, i) => world.Politics.Countries.Values.Where(p => p.Groups.Count > i).Average(p => p.Groups[i].Approval)).ToList();
        if (means.Any(m => m is < 35 or > 65))
        {
            // Со случайными законами группа, которой не нравится большинство вариантов, законно недовольна (D-277).
            Console.WriteLine(randomLaws ? "  для сведения: со случайными законами у какой-то группы среднее одобрение вне 35–65"
                : "  НАРУШЕНИЕ: у какой-то группы среднее одобрение по миру вне 35–65");
            failures += randomLaws ? 0 : 1;
        }
        if (growth.Min() < -1.5 || spread.Max() > 3)
        {
            Console.WriteLine("  НАРУШЕНИЕ: давление групп слишком сильное");
            failures++;
        }
        return failures;
    }

    // Выборы правдоподобны (критерий этапа 4): в демократиях власть иногда меняется, но не всегда; явка в разумных
    // пределах; на выборах парламента ни одна партия в демократии не набирает больше 70%.
    public static int ElectionCheck(List<(string Country, Regime Regime, Politeconomy.Sim.Politics.ElectionResult Result)> elections, int years)
    {
        if (elections.Count == 0)
            return 0;
        Console.WriteLine();
        var democratic = elections.Where(e => e.Regime == Regime.Democracy).ToList();
        var changes = democratic.Count(e => e.Result.PowerChanged);
        var changeShare = democratic.Count > 0 ? (double)changes / democratic.Count : 0;
        var turnouts = elections.Select(e => e.Result.Turnout).OrderBy(t => t).ToList();
        var landslides = democratic.Where(e => e.Result.Kind == "parliament" && e.Result.Votes.Values.DefaultIfEmpty(0).Max() > 0.7).ToList();
        var dictators = elections.Where(e => e.Regime == Regime.Authoritarian && e.Result.PowerChanged).ToList();
        Console.WriteLine($"Выборы за {years} лет: {elections.Count}, в демократиях {democratic.Count}; власть сменилась в {changeShare:P0} демократических выборов " +
                          $"(норма 18–70%); явка от {turnouts[0]:P0} до {turnouts[^1]:P0}, медиана {turnouts[turnouts.Count / 2]:P0}; " +
                          $"разгромов больше 70% в демократиях: {landslides.Count}; смен власти на выборах при авторитарном режиме: {dictators.Count}.");
        var failures = 0;
        void Fail(string text)
        {
            Console.Error.WriteLine("ОШИБКА " + text);
            failures++;
        }
        if (democratic.Count > 0 && changeShare is < 0.18 or > 0.7)
            Fail($"в демократиях власть меняется в {changeShare:P0} выборов — вне 18…70%");
        if (turnouts[0] < 0.25 || turnouts[^1] > 0.95)
            Fail($"явка от {turnouts[0]:P0} до {turnouts[^1]:P0} — вне 25…95%");
        if (landslides.Count > democratic.Count / 50)
            Fail($"в демократиях слишком много разгромов: {string.Join(", ", landslides.Take(5).Select(e => $"{e.Country} {e.Result.Date:yyyy}"))}");
        return failures;
    }

    // Разогрев не должен уводить показатели далеко от данных: в норме страны с 90% мирового ВВП и 80% стран.
    public static int WarmupCheck(WarmupReport report, bool strict)
    {
        Console.WriteLine($"Разогрев {report.Months} мес.: в пределах 10% от данных — {report.CountryShareWithinTolerance:P0} стран, {report.GdpShareWithinTolerance:P0} мирового ВВП.");
        foreach (var (id, _, gated) in WarmupReport.Checked)
        {
            var items = report.Deviations.Where(d => d.Indicator == id).ToList();
            var ok = items.Count(d => d.WithinTolerance);
            var worst = items.OrderByDescending(d => Math.Abs(d.Warmed - d.Start)).Take(3)
                .Select(d => $"{d.Country} {d.Start:F1}→{d.Warmed:F1}");
            Console.WriteLine($"  {id,-26} в норме {ok,3} из {items.Count}; сильнее всего: {string.Join(", ", worst)}{(gated ? "" : " (только для сведения)")}");
        }
        var failed = report.GdpShareWithinTolerance < 0.9 || report.CountryShareWithinTolerance < 0.8;
        if (failed && strict)
            Console.Error.WriteLine("ОШИБКА разогрев уводит показатели от данных больше чем на 10%");
        return failed && strict ? 1 : 0;
    }

    // Население 10 крупнейших стран к 2050 году в пределах ±15% от прогноза ООН (критерий этапа 2).
    public static int PopulationCheck(List<(int Year, double WorldGdp, Dictionary<string, Dictionary<string, double>> Stats)> history, GameData data)
    {
        const int year = 2050;
        var at = history.FirstOrDefault(h => h.Year == year);
        if (at.Stats is null || data.Benchmarks is null)
            return 0;
        var start = history[0];
        var top = start.Stats.OrderByDescending(kv => kv.Value["population"]).Take(10).Select(kv => kv.Key).ToList();
        Console.WriteLine();
        Console.WriteLine($"Население в {year} году: модель и прогноз ООН, млн человек");
        var failures = 0;
        double modelWorld = 0, unWorld = 0;
        foreach (var (id, years) in data.Benchmarks.Population)
        {
            if (!years.TryGetValue(year.ToString(), out var un) || !at.Stats.TryGetValue(id, out var s))
                continue;
            modelWorld += s["population"];
            unWorld += un;
        }
        foreach (var id in top)
        {
            if (!data.Benchmarks.Population.TryGetValue(id, out var years) || !years.TryGetValue(year.ToString(), out var un))
                continue;
            var model = at.Stats[id]["population"];
            var deviation = model / un - 1;
            var ok = Math.Abs(deviation) <= 0.15;
            if (!ok)
                failures++;
            Console.WriteLine($"  {id}  модель {model / 1e6,7:F0}  ООН {un / 1e6,7:F0}  отклонение {deviation,6:P1}{(ok ? "" : "  ВНЕ ±15%")}");
        }
        Console.WriteLine($"  Мир (страны с прогнозом): модель {modelWorld / 1e9:F2} млрд, ООН {unWorld / 1e9:F2} млрд, отклонение {modelWorld / unWorld - 1:P1}");
        if (failures > 0)
            Console.Error.WriteLine($"ОШИБКА население {failures} из 10 крупнейших стран к {year} году отличается от прогноза ООН больше чем на 15%");
        return failures > 0 ? 1 : 0;
    }

    // Мировой рост в среднем 1–5% в год (реальный ВВП в ценах и курсах старта).
    public static int GrowthCheck(List<(int Year, double WorldGdp, Dictionary<string, Dictionary<string, double>> Stats)> history)
    {
        var first = history[0];
        var last = history[^1];
        var span = last.Year - first.Year;
        if (span <= 0)
            return 0;
        var average = Math.Pow(last.WorldGdp / first.WorldGdp, 1.0 / span) - 1;
        Console.WriteLine($"Мировой рост в среднем за {span} лет: {average:P2} в год.");
        if (average is >= 0.01 and <= 0.05)
            return 0;
        Console.Error.WriteLine("ОШИБКА мировой рост вне 1–5% в год");
        return 1;
    }

    // Диапазоны те же, что для входных данных; суммы в долларах сравниваются в ценах старта (без инфляции доллара).
    public static int RangeCheck(World world)
    {
        var failures = 0;
        var dollar = Politeconomy.Sim.Economy.Systems.EconomySystem.Reference(world.Economy!).Price;
        string[] money = ["gdp_usd", "gdp_per_capita_usd", "gdp_ppp_per_capita"];
        foreach (var country in world.Countries)
        {
            foreach (var (key, stat) in country.Stats)
            {
                var value = money.Contains(key) ? stat.Value / dollar : stat.Value;
                if (double.IsNaN(value) || double.IsInfinity(value))
                {
                    Console.Error.WriteLine($"ОШИБКА {country.Id}.{key}: значение не число");
                    failures++;
                }
                else if (DataValidator.Ranges.TryGetValue(key, out var r) && (value < r.Min || value > r.Max))
                {
                    Console.Error.WriteLine($"ОШИБКА {country.Id}.{key} = {value:F2} вне {r.Min}…{r.Max}");
                    failures++;
                }
            }
        }
        Console.WriteLine(failures == 0 ? "Диапазоны показателей в норме, бесконечностей и NaN нет." : $"Выходов за диапазоны: {failures}");
        return failures;
    }

    public static double WorldRealGdp(World world) =>
        world.Economy!.Countries.Values.Sum(e => e.RealGdp);

    // Крайние значения за весь прогон — чтобы сразу видеть страны, где модель уходит в разнос.
    public static void PrintExtremes(List<(int Year, double WorldGdp, Dictionary<string, Dictionary<string, double>> Stats)> history)
    {
        Console.WriteLine();
        var ids = history[0].Stats.Keys.ToList();
        void Top(string title, Func<string, double> score, string format, bool ascending = false)
        {
            var valid = ids.Select(id => (id, v: score(id))).Where(t => !double.IsNaN(t.v));
            var top = (ascending ? valid.OrderBy(t => t.v) : valid.OrderByDescending(t => t.v)).Take(6);
            Console.WriteLine($"{title}: {string.Join(", ", top.Select(t => $"{t.id} {t.v.ToString(format)}"))}");
        }
        double Max(string id, string key) => history.Max(h => h.Stats[id].GetValueOrDefault(key, double.NaN));
        double Min(string id, string key) => history.Min(h => h.Stats[id].GetValueOrDefault(key, double.NaN));
        double Growth(string id) =>
            Math.Pow(history[^1].Stats[id]["gdp_ppp_per_capita"] / history[0].Stats[id]["gdp_ppp_per_capita"], 1.0 / (history.Count - 1)) - 1;
        Top("Наибольший долг, % ВВП", id => Max(id, "gov_debt_pct_gdp"), "F0");
        Top("Наибольшая инфляция, %", id => Max(id, "inflation_pct"), "F0");
        Top("Наибольшая безработица, %", id => Max(id, "unemployment_pct"), "F0");
        Top("Наибольший дефицит, % ВВП", id => -Min(id, "budget_balance_pct_gdp"), "F0");
        Top("Самый глубокий спад, %", id => -Min(id, "gdp_growth_pct"), "F0");
        Top("Самая высокая ставка ЦБ, %", id => Max(id, "policy_rate_pct"), "F0");
        Top("Быстрее всех растёт ВВП на душу по ППС (в текущих долларах), в год", Growth, "P1");
        Top("Медленнее всех", Growth, "P1", ascending: true);
        Top("Дефолтов за прогон", id => history[^1].Stats[id].GetValueOrDefault("defaults", 0), "F0");
    }

    public static void PrintWorld(List<(int Year, double WorldGdp, Dictionary<string, Dictionary<string, double>> Stats)> history)
    {
        Console.WriteLine();
        Console.WriteLine("Год   Рост мира  Инфляция(медиана)  Безработица(медиана)  Долг(медиана)  Сальдо(медиана)");
        for (var i = 0; i < history.Count; i += Math.Max(1, history.Count / 12))
        {
            var h = history[i];
            var growth = i > 0 ? h.WorldGdp / history[i - 1].WorldGdp - 1 : double.NaN;
            double Median(string key)
            {
                var values = h.Stats.Values.Select(s => s.GetValueOrDefault(key, double.NaN)).Where(v => !double.IsNaN(v)).OrderBy(v => v).ToList();
                return values.Count > 0 ? values[values.Count / 2] : double.NaN;
            }
            Console.WriteLine($"{h.Year}  {growth,8:P1}  {Median("inflation_pct"),12:F1}%  {Median("unemployment_pct"),16:F1}%  {Median("gov_debt_pct_gdp"),10:F1}%  {Median("budget_balance_pct_gdp"),12:F1}%");
        }
    }

    public static void PrintCountry(List<(int Year, double WorldGdp, Dictionary<string, Dictionary<string, double>> Stats)> history, string id)
    {
        Console.WriteLine();
        Console.WriteLine($"{id}: год, рост, инфляция, безработица, ставка ЦБ, долг, сальдо, тек. счёт, курс за год, рейтинг");
        for (var i = 0; i < history.Count; i += Math.Max(1, history.Count / 12))
        {
            var s = history[i].Stats[id];
            double V(string k) => s.GetValueOrDefault(k, double.NaN);
            Console.WriteLine($"  {history[i].Year} {V("gdp_growth_pct"),6:F1} {V("inflation_pct"),6:F1} {V("unemployment_pct"),5:F1} {V("policy_rate_pct"),6:F1} {V("gov_debt_pct_gdp"),6:F0} {V("budget_balance_pct_gdp"),6:F1} {V("current_account_pct_gdp"),6:F1} {V("exchange_rate_change_pct"),6:F1} {Fmt.Rating(V("credit_rating")),5}");
        }
    }

    // Настроение мира: средние по населению уровень жизни, удовлетворённость и радикализм; самые недовольные страны.
    public static void PrintSociety(List<(int Year, double WorldGdp, Dictionary<string, Dictionary<string, double>> Stats)> history)
    {
        Console.WriteLine();
        Console.WriteLine("Год   Уровень жизни  Удовлетворённость  Радикализм  (средние по населению мира)");
        for (var i = 0; i < history.Count; i += Math.Max(1, history.Count / 12))
        {
            var h = history[i];
            double Mean(string key)
            {
                var weight = h.Stats.Values.Sum(s => s.GetValueOrDefault("population"));
                return h.Stats.Values.Sum(s => s.GetValueOrDefault(key) * s.GetValueOrDefault("population")) / weight;
            }
            Console.WriteLine($"{h.Year}  {Mean("standard_of_living"),12:F1}  {Mean("satisfaction"),16:F1}  {Mean("radicalism"),10:F1}");
        }
        var ids = history[0].Stats.Keys.ToList();
        var lowest = ids.Select(id => (id, v: history.Min(h => h.Stats[id].GetValueOrDefault("satisfaction", double.NaN)))).OrderBy(t => t.v).Take(6);
        var radical = ids.Select(id => (id, v: history.Max(h => h.Stats[id].GetValueOrDefault("radicalism", double.NaN)))).OrderByDescending(t => t.v).Take(6);
        Console.WriteLine($"Самая низкая удовлетворённость: {string.Join(", ", lowest.Select(t => $"{t.id} {t.v:F0}"))}");
        Console.WriteLine($"Самый высокий радикализм: {string.Join(", ", radical.Select(t => $"{t.id} {t.v:F0}"))}");
    }

    // Классы стран на старте и (с --years N) через N лет.

    // Макроэкономика в конце прогона (часть 9.4): у типичной страны инфляция 1–8%, безработица 3–12%, госдолг 25–130%
    // ВВП, продолжительность жизни 62–88 лет, неравенство (Джини) 25–50; в крайностях — гиперинфляция выше 40%,
    // безработица выше 25%, долг выше 200% ВВП — не больше 5% стран каждое; дефолтов за прогон — не больше 2 в год по миру.
    public static int MacroCheck(List<(int Year, double WorldGdp, Dictionary<string, Dictionary<string, double>> Stats)> history, int years)
    {
        var first = history[0].Stats;
        var last = history[^1].Stats;
        double Median(string key)
        {
            var values = last.Values.Select(s => s.GetValueOrDefault(key, double.NaN)).Where(double.IsFinite).OrderBy(x => x).ToList();
            return values.Count == 0 ? double.NaN : values[values.Count / 2];
        }
        List<string> Above(string key, double limit) =>
            last.Where(kv => kv.Value.GetValueOrDefault(key, double.NaN) > limit).Select(kv => kv.Key).ToList();
        var defaults = last.Sum(kv => kv.Value.GetValueOrDefault("defaults") - (first.GetValueOrDefault(kv.Key)?.GetValueOrDefault("defaults") ?? 0));
        var medians = new (string Key, string Name, double Min, double Max)[]
        {
            ("inflation_pct", "инфляция", 1, 8), ("unemployment_pct", "безработица", 3, 12), ("gov_debt_pct_gdp", "госдолг", 25, 130),
            ("life_expectancy", "жизнь", 62, 88), ("gini", "Джини", 25, 50),
        };
        var tails = new (string Key, string Name, double Limit)[]
        {
            ("inflation_pct", "инфляция выше 40%", 40), ("unemployment_pct", "безработица выше 25%", 25), ("gov_debt_pct_gdp", "долг выше 200% ВВП", 200),
        };
        Console.WriteLine("Макроэкономика в конце: " + string.Join(", ", medians.Select(m => $"{m.Name} {Median(m.Key):F1} (норма {m.Min}–{m.Max})")) +
                          $"; дефолтов за прогон {defaults:F0} (не больше {2 * years}).");
        var failures = 0;
        foreach (var m in medians.Where(m => Median(m.Key) is var v && (v < m.Min || v > m.Max)))
        {
            Console.Error.WriteLine($"ОШИБКА у типичной страны {m.Name} {Median(m.Key):F1} — вне {m.Min}…{m.Max}");
            failures++;
        }
        foreach (var t in tails)
        {
            var above = Above(t.Key, t.Limit);
            Console.WriteLine($"  {t.Name}: {above.Count} стран{(above.Count > 0 ? " (" + string.Join(", ", above.Take(8)) + ")" : "")}");
            if (above.Count > last.Count / 20)
            {
                Console.Error.WriteLine($"ОШИБКА {t.Name} больше чем у 5% стран");
                failures++;
            }
        }
        if (defaults > 2 * years)
        {
            Console.Error.WriteLine($"ОШИБКА дефолтов за {years} лет: {defaults:F0}");
            failures++;
        }
        return failures;
    }
}
