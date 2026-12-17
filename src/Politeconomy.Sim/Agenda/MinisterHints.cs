using Politeconomy.Sim.Data;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Agenda;

/// <summary>
/// Подсказки министров (MODEL.md, «Повестка и подсказки министров»): в дни подсказок министр замечает, что показатель
/// страны или мировая цена заметно сдвинулись с прошлой подсказки, и говорит одну строку — что это значит и что можно
/// сделать. Игра не останавливается. Сначала — напоминание о задаче повестки, у которой подходит срок.
/// Подсказки ничего не меняют в модели.
/// </summary>
public static class MinisterHints
{
    public static void Check(World world, WorldAgenda agenda, Country country)
    {
        var b = world.Data.AgendaBalance;
        var g = world.Government?.Countries.GetValueOrDefault(country.Id);
        if (g == null)
            return;
        // Напоминание о сроке задачи: от того, кто просил (если он ещё на посту).
        foreach (var task in agenda.Tasks)
        {
            if (task.Reminded || task.Party != null || task.Progress >= b.RemindProgress
                || task.Deadline.DayNumber - world.Date.DayNumber > b.RemindDays || world.Data.Agenda.Task(task.Template) is not { } record)
                continue;
            task.Reminded = true;
            if (g.Minister(task.Post) is not { } m || m.Id != task.PosterId)
                continue;
            var format = world.Data.Indicator(record.Stat).Format;
            Add(world, agenda, task.Post, $"Напоминаю: до {Fmt.Date(task.Deadline)} — {Fmt.Quote(record.Title)}. " +
                                          $"Сейчас {AgendaText.StatName(world.Data, record.Stat)} {AgendaText.Value(format, task.Value)}, нужно {Fmt.Value(format, task.Target)}.", "neutral");
            return;
        }
        // Выборы скоро: одна подсказка на выборы, раньше остальных.
        if (AgendaModel.NextElection(world, country.Id) is { } election)
            foreach (var rule in world.Data.Agenda.Hints)
            {
                if (rule.Election is not { } months || election > world.Date.AddMonths(months) || g.Minister(rule.Post) == null
                    || agenda.Marks.GetValueOrDefault(rule.Id) == election.DayNumber)
                    continue;
                agenda.Marks[rule.Id] = election.DayNumber;
                agenda.Hinted[rule.Id] = world.Date;
                var left = Math.Max(1, (election.Year - world.Date.Year) * 12 + election.Month - world.Date.Month);
                Add(world, agenda, rule.Post, rule.Text.Replace("{left}", ScenarioText.Duration(left)), rule.Tone);
                return;
            }
        var economy = world.Economy;
        AgendaHintRecord? best = null;
        double bestScore = 0, bestValue = 0, bestChange = 0;
        foreach (var rule in world.Data.Agenda.Hints)
        {
            if (rule.Election != null)
                continue;
            var value = rule.Price != null ? Price(economy, rule.Price) : AgendaModel.Stat(country, rule.Stat!);
            if (!double.IsFinite(value))
                continue;
            if (!agenda.Marks.TryGetValue(rule.Id, out var mark))
            {
                agenda.Marks[rule.Id] = value;
                continue;
            }
            // Отметка идёт за показателем в обратную сторону: рост считается от самой низкой точки после подсказки.
            if (rule.Up ? value < mark : value > mark)
                agenda.Marks[rule.Id] = mark = value;
            var change = rule.Up ? value - mark : mark - value;
            var need = rule.Price != null ? rule.Step * mark : Math.Max(rule.Step, rule.Relative * Math.Abs(mark));
            if (need <= 0 || change < need || value < rule.Min || value > rule.Max)
                continue;
            if (rule.If is { } cond && (AgendaModel.Stat(country, cond.Stat) is var c && (!double.IsFinite(c) || c < cond.Min || c > cond.Max)))
                continue;
            if (agenda.Hinted.TryGetValue(rule.Id, out var last) && last.AddMonths(b.HintCooldownMonths) > world.Date)
                continue;
            if (g.Minister(rule.Post) == null)
                continue;
            var score = change / need;
            if (score > bestScore)
                (best, bestScore, bestValue, bestChange) = (rule, score, value, rule.Price != null ? change / mark : change);
        }
        if (best == null)
            return;
        agenda.Marks[best.Id] = bestValue;
        agenda.Hinted[best.Id] = world.Date;
        Add(world, agenda, best.Post, Fill(world.Data, best, bestValue, bestChange), best.Tone);
    }

    static double Price(Economy.WorldEconomy? economy, string price) => economy == null ? double.NaN : price switch
    {
        "oil_price" => economy.OilPrice,
        "ores_price" => economy.OresPrice,
        "food_price" => economy.FoodPrice,
        _ => double.NaN,
    };

    /// <summary>Текст подсказки: {value} — сейчас, {change} — насколько изменилось (у цены — в процентах).</summary>
    public static string Fill(GameData data, AgendaHintRecord rule, double value, double change)
    {
        if (rule.Price != null)
            return rule.Text.Replace("{change}", Fmt.Number(change * 100, 0) + "%");
        var format = data.Indicator(rule.Stat!).Format;
        var plain = format.Replace("_signed", "");
        return rule.Text.Replace("{value}", Fmt.Value(format, value)).Replace("{change}", Fmt.Value(plain, change));
    }

    /// <summary>Подсказка от поста (дымовой тест и кадры скриншотов кладут свою).</summary>
    public static void Say(World world, string post, string text, string tone = "neutral")
    {
        AgendaModel.Ensure(world);
        Add(world, world.Agenda!, post, text, tone);
    }

    static void Add(World world, WorldAgenda agenda, string post, string text, string tone)
    {
        agenda.Hints.Add(new AgendaHint(agenda.NextId++, world.Date, post, text, tone));
        var keep = world.Data.AgendaBalance.KeepHints;
        if (agenda.Hints.Count > keep)
            agenda.Hints.RemoveRange(0, agenda.Hints.Count - keep);
        agenda.Version++;
    }
}
