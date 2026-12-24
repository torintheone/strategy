using Politeconomy.Sim;
using Politeconomy.Sim.Diplomacy;
using Politeconomy.Sim.Military;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Text;

namespace Politeconomy.Tools;

/// <summary>
/// Войны, разведка и события в прогоне check: собирает их по дням (мир помнит только последние) и в конце печатает по
/// десятилетиям и проверяет, что их не слишком мало и не слишком много. MODEL.md, «Проверки правдоподобия».
/// </summary>
sealed class ConflictChecks
{
    readonly World _world;
    readonly DateOnly _start;
    readonly Dictionary<string, int> _events = new(StringComparer.Ordinal);
    readonly List<int> _eventsByDecade = [];
    readonly List<(DateOnly Date, int Operations, double Relations, int Hostile, int Friendly, int Sanctions)> _marks = [];
    readonly HashSet<string> _fought = new(StringComparer.Ordinal);
    int _seen;
    int _urgent;
    int _months;
    int _atWar;

    public ConflictChecks(World world)
    {
        _world = world;
        _start = world.Date;
        _seen = world.Events!.Counts.Values.Sum();
        Mark();
    }

    int Decade(DateOnly date) => (date.Year - _start.Year) / 10;

    void Mark()
    {
        var relations = _world.Countries.SelectMany(a => _world.Countries.Where(b => string.CompareOrdinal(a.Id, b.Id) < 0)
            .Select(b => DiplomacyModel.Relations(_world, a.Id, b.Id))).ToList();
        var operations = _world.Intelligence!.Counts.Where(kv => kv.Key.EndsWith(":finished", StringComparison.Ordinal)).Sum(kv => kv.Value);
        _marks.Add((_world.Date, operations, relations.Average(), relations.Count(r => r < -30), relations.Count(r => r > 30), _world.Diplomacy!.Sanctions.Count));
    }

    /// <summary>Вызывать после каждого дня прогона.</summary>
    public void Day()
    {
        var events = _world.Events!;
        var total = events.Counts.Values.Sum();
        if (total > _seen)
        {
            foreach (var news in events.Recent.TakeLast(Math.Min(events.Recent.Count, total - _seen)))
            {
                _events[news.Country] = _events.GetValueOrDefault(news.Country) + 1;
                if (_world.Data.Events.Event(news.Event) is { } record && _world.Data.Events.IsUrgent(record))
                    _urgent++;
            }
            while (_eventsByDecade.Count <= Decade(_world.Date))
                _eventsByDecade.Add(0);
            _eventsByDecade[Decade(_world.Date)] += total - _seen;
            _seen = total;
        }
        if (_world.Date.Day != 1)
            return;
        _months++;
        foreach (var war in _world.War!.Wars)
            foreach (var country in war.Attackers.Concat(war.Defenders))
                _fought.Add(country);
        _atWar += _world.Countries.Count(c => WarModel.AtWar(_world, c.Id));
        if (_world.Date.Month == 1 && (_world.Date.Year - _start.Year) % 10 == 0)
            Mark();
    }

    /// <summary>Печатает итоги и возвращает число нарушений.</summary>
    public int Report(int years)
    {
        var failures = 0;
        void Fail(string text)
        {
            Console.WriteLine("  НАРУШЕНИЕ: " + text);
            failures++;
        }
        var decades = Math.Max(1, (int)Math.Ceiling(years / 10.0));
        string ByDecade(IEnumerable<DateOnly> dates)
        {
            var list = dates.ToList();
            return string.Join(" / ", Enumerable.Range(0, decades).Select(d => list.Count(x => Decade(x) == d)));
        }

        var w = _world.War!;
        var starts = w.History.Select(h => (h.Start, h.Attacker, h.Defender)).Concat(w.Wars.Select(x => (x.Start, x.Attacker, x.Defender))).Where(x => x.Start >= _start).ToList();
        var lengths = w.History.Where(h => h.Start >= _start).Select(h => (h.End.DayNumber - h.Start.DayNumber) / 30.4).OrderBy(x => x).ToList();
        var annexed = _world.Regions.Count(r => r.Owner != r.Info.Country);
        var occupied = _world.Regions.Count(r => r.Owner != r.Controller);
        Console.WriteLine();
        Console.WriteLine($"Войны: начато {starts.Count}, по десятилетиям {ByDecade(starts.Select(x => x.Start))}; воевали {_fought.Count} стран, в среднем одновременно {(double)_atWar / Math.Max(1, _months):F1}; " +
                          (lengths.Count > 0 ? $"длятся месяцев: обычно {lengths[lengths.Count / 2]:F0}, самая долгая {lengths[^1]:F0}; " : "") +
                          $"сменили владельца {annexed} регионов из {_world.Regions.Count}, под чужим контролем {occupied}; мирных договоров {w.Treaties.Count}.");
        Console.WriteLine("  чаще нападают: " + string.Join(", ", starts.GroupBy(x => x.Attacker).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Take(8).Select(g => $"{g.Key} {g.Count()}")) +
                          "; пары: " + string.Join(", ", starts.GroupBy(x => $"{x.Attacker}→{x.Defender}").OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Take(8).Select(g => $"{g.Key} {g.Count()}")));
        foreach (var h in w.History.Where(h => h.Start >= _start))
            Console.WriteLine($"    {h.Start:yyyy-MM}–{h.End:yyyy-MM} {h.Attacker}→{h.Defender}: регионов {h.Regions}, потери {h.AttackerLosses / 1000:F0}/{h.DefenderLosses / 1000:F0} тыс.; {h.Result}");

        var counts = _world.Intelligence!.Counts;
        int Sum(string result) => counts.Where(kv => kv.Key.EndsWith(":" + result, StringComparison.Ordinal)).Sum(kv => kv.Value);
        var finished = Sum("finished");
        var steps = _marks.Zip(_marks.Skip(1), (a, b) => $"{(b.Operations - a.Operations) * 365.25 / Math.Max(1, b.Date.DayNumber - a.Date.DayNumber):F0}");
        Console.WriteLine($"Тайные операции: {(double)finished / years:F0} в год (по десятилетиям {string.Join(" / ", steps)}), удались {Percent(Sum("success"), finished)}, раскрыты {Percent(Sum("exposed"), finished)}; " +
                          string.Join(", ", _world.Data.Operations.Operations.Select(o => $"{o.Id} {counts.GetValueOrDefault(o.Id + ":finished")}")));
        Console.WriteLine("Отношения стран (средние; вражда ниже −30 / дружба выше 30, пар; санкции): " +
                          string.Join("; ", _marks.Select(m => $"{m.Date.Year}: {m.Relations:F1}, {m.Hostile} / {m.Friendly}, {m.Sanctions}")));

        var rates = _world.Countries.Select(c => _events.GetValueOrDefault(c.Id) / (double)years).OrderBy(x => x).ToList();
        var countryYears = (double)years * rates.Count;
        var never = _world.Data.Events.Events.Where(e => e.Weight > 0 && !_world.Events!.Counts.ContainsKey(e.Id)).Select(e => e.Id).ToList();
        Console.WriteLine($"События: в стране за год {rates.Average():F1} (у десятой части меньше {rates[rates.Count / 10]:F1}, у десятой части больше {rates[rates.Count * 9 / 10]:F1}), срочных {_urgent / countryYears:F1}; " +
                          $"по десятилетиям {string.Join(" / ", _eventsByDecade.Take(decades).Select(n => $"{n / 10.0 / rates.Count:F1}"))}; ни разу не случились {never.Count}: {string.Join(", ", never)}");
        Console.WriteLine("  чаще всего: " + string.Join(", ", _world.Events!.Counts.OrderByDescending(kv => kv.Value).Take(15).Select(kv => $"{kv.Key} {kv.Value}")));

        // Нормы (D-330): войны редки, но случаются, и не между одной и той же парой; разведка заметна, но не правит миром;
        // события приходят раз в месяц-полтора, и ни одно не повторяется чаще раза в три года.
        var perDecade = starts.Count * 10.0 / years;
        if (perDecade is < 0.6 or > 8)
            Fail($"войн {perDecade:F1} за десятилетие — вне 0,6–8");
        if (years >= 50 && starts.Select(x => x.Attacker).Distinct().Count() < 3)
            Fail("воюют одни и те же: нападавших меньше трёх");
        if ((double)_atWar / Math.Max(1, _months) > 10)
            Fail("в среднем воюет больше 10 стран сразу");
        if (annexed + occupied > _world.Regions.Count / 20)
            Fail("больше двадцатой части регионов мира сменили хозяина");
        if ((double)finished / years is < 15 or > 120)
            Fail("тайных операций в год — вне 15–120");
        if (rates.Average() is < 7 or > 14 || _urgent / countryYears > 2)
            Fail("событий на страну в год — вне 7–14, или срочных больше двух");
        if (_world.Events.Counts.Where(kv => kv.Value / countryYears > 0.34).Select(kv => kv.Key).ToList() is { Count: > 0 } often)
            Fail("слишком частые события: " + string.Join(", ", often));
        return failures;
    }

    static string Percent(int part, int all) => all > 0 ? $"{(double)part / all:P0}" : "—";
}
