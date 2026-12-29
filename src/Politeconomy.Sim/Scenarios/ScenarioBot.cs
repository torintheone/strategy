using Politeconomy.Sim.Ai;
using Politeconomy.Sim.Diplomacy;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Events;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Politics;

namespace Politeconomy.Sim.Scenarios;

/// <summary>
/// «Разумный игрок» для проверки, что сценарии проходимы (Politeconomy.Tools scenarios --player). Ведёт страну игрока
/// так же, как ИИ ведёт другие страны (законы, дипломатия, ответы на события по приоритетам), но с перевесом в пользу
/// цели сценария, и тратит очки предвыборного штаба: дебаты, поездки, агитация и обещания — что по оценке штаба
/// даёт больше голосов за очко. В сценарии роста проект бюджета на следующий год сдвигает в пользу образования,
/// науки, транспорта, энергетики и промышленности (+GrowthTilt), урезая госаппарат и культуру — при той же сумме.
/// MODEL.md, «Сценарии с целями».
/// </summary>
public static class ScenarioBot
{
    /// <summary>Сделать ход за игрока: вызывать каждый день после шага мира.</summary>
    public static void Day(World world)
    {
        if (world.PlayerCountry is not { } id || world.ById(id) is not { } country || world.Ai is null)
            return;
        AiModel.Ensure(world);
        var ai = world.Ai[id];
        if (world.Date.Day == 1)
        {
            AiModel.UpdatePriorities(world, country, ai);
            Focus(world, ai);
            var turn = new AiTurn(world, country, ai);
            DiplomacyModel.BeginTurn(world, id, text => turn.Record("diplomacy", text));
            try
            {
                // Игрок не ждёт срока, как ИИ: новый закон — как только прошлый прошёл парламент.
                ai.Last.Remove("law");
                if (GoalKind(world) == ScenarioGoals.Growth)
                    GrowthLaws(turn);
                else
                    AiLaws.Consider(turn);
                AiDiplomacy.Consider(turn);
            }
            finally
            {
                DiplomacyModel.EndTurn(world);
            }
            DiplomacyModel.Flush(world);
            if (world.Date.Month == world.Data.BudgetCycleBalance.DraftMonth)
                GrowthBudget(world, id);
            Intrigues(world, id);
        }
        if (world.Events?.Countries.GetValueOrDefault(id) is { } ce)
            foreach (var pending in ce.Pending.ToList())
                if (world.Data.Events.Event(pending.Event) is { } record)
                    EventModel.Decide(world, id, pending.Id, EventModel.Choose(world, country, record).Id);
        Campaign(world, country);
        if (world.Defeat != null)
            PoliticsActions.ContinueAfterDefeat(world);
    }

    /// <summary>Заговор разумный игрок не пускает на самотёк: расследует и разоблачает, когда улик достаточно.</summary>
    static void Intrigues(World world, string id)
    {
        if (Entourage.EntourageModel.Of(world)?.Intrigues.FirstOrDefault(x => x is { Kind: Entourage.Intrigue.Plot, Stage: > 0 }) is not { } plot)
            return;
        Entourage.IntrigueActions.Decide(world, id, plot.Id, "search");
        if (plot.Proof >= EnoughProof)
            Entourage.IntrigueActions.Decide(world, id, plot.Id, "expose");
    }

    const double EnoughProof = 70;

    static string? GoalKind(World world) =>
        world.Goal is { Active: true } goal ? world.Data.Scenarios.Scenario(goal.Scenario)?.Goal : null;

    /// <summary>
    /// Законы в сценарии роста: вариант, который сильнее всего ускоряет рост (оценка ИИ «рост»), если избиратели
    /// правящей партии не против (одобрение не ниже MinPartySupport) и парламент его примет.
    /// </summary>
    static void GrowthLaws(AiTurn turn)
    {
        var world = turn.World;
        if (world.Laws?.Countries.GetValueOrDefault(turn.Id) is not { } laws || laws.Bills.Count > 0)
            return;
        var context = AiLaws.Context.Of(turn);
        var best = world.Data.Laws.Laws
            .SelectMany(law => law.Variants.Where(v => v.Id != laws.Current[law.Id])
                .Select(v => (Law: law, Variant: v.Id, Score: AiLaws.Evaluate(turn, context, law, laws.Current[law.Id], v.Id))))
            .Where(c => c.Score.Scores[AiModel.Growth] > MinGrowthScore && c.Score.Party >= MinPartySupport)
            .OrderByDescending(c => c.Score.Scores[AiModel.Growth]);
        foreach (var c in best.Take(5))
            if (AiLaws.Passes(world, turn.Id, c.Law, laws.Current[c.Law.Id], c.Variant) && Laws.LawActions.Propose(world, turn.Id, c.Law.Id, c.Variant))
            {
                turn.Record("law", $"Вносит закон «{c.Law.Name}: {c.Law.Variant(c.Variant).Name.ToLowerInvariant()}».", AiLaws.Explain(turn, context, c.Score));
                return;
            }
    }

    const double MinGrowthScore = 0.05, MinPartySupport = 0.4;
    const double GrowthTilt = 0.25;
    static readonly string[] GrowthItems = ["education", "science", "transport", "energy", "industry"];
    static readonly string[] SpareItems = ["administration", "culture", "foreign"];

    /// <summary>Проект бюджета в сценарии роста: больше денег статьям роста за счёт аппарата, при той же сумме.</summary>
    static void GrowthBudget(World world, string id)
    {
        if (GoalKind(world) != ScenarioGoals.Growth || world.Budgets?.Countries.GetValueOrDefault(id) is not { HasDraft: true } p)
            return;
        var items = world.Data.Budget.Spending;
        var spending = p.Spending.ToArray();
        var total = spending.Sum();
        var added = 0.0;
        for (var k = 0; k < items.Count && k < spending.Length; k++)
            if (GrowthItems.Contains(items[k].Id))
            {
                added += spending[k] * GrowthTilt;
                spending[k] *= 1 + GrowthTilt;
            }
        var spare = Enumerable.Range(0, Math.Min(items.Count, spending.Length)).Where(k => SpareItems.Contains(items[k].Id)).Sum(k => spending[k]);
        var cut = Math.Min(0.4, added / Math.Max(spare, 1e-9));
        for (var k = 0; k < items.Count && k < spending.Length; k++)
            if (SpareItems.Contains(items[k].Id))
                spending[k] *= 1 - cut;
        if (spending.Sum() > 0)
            Budget.BudgetActions.Edit(world, id, spending.Select(x => x * total / spending.Sum()).ToArray(), p.Taxes);
    }

    /// <summary>Перевес приоритета, которому служит цель: рост — росту, выборы — переизбранию, долг — стабильности.</summary>
    static void Focus(World world, CountryAi ai)
    {
        if (world.Goal is not { Active: true } goal || world.Data.Scenarios.Scenario(goal.Scenario) is not { } record)
            return;
        var k = record.Goal switch
        {
            ScenarioGoals.Growth => AiModel.Growth,
            ScenarioGoals.Elections => AiModel.Reelection,
            _ => AiModel.Stability,
        };
        var w = ai.Priorities.ToArray();
        // Рост — дело долгое и непопулярное: тут игрок думает о росте почти всегда, но помнит о выборах.
        if (k == AiModel.Growth)
            w = [0.65, 0.1, 0, 0.25];
        else
            w[k] += 0.5;
        var sum = w.Sum();
        ai.Priorities = w.Select(x => x / sum).ToArray();
    }

    /// <summary>Штаб: лучший ответ на дебатах, затем очки — туда, где больше прибавки к доле за очко.</summary>
    static void Campaign(World world, Country country)
    {
        var b = world.Data.PoliticsBalance;
        if (CampaignModel.Estimate(world, country) is { DebateGain.Length: 3 } debate)
            PoliticsActions.AnswerDebate(world, country.Id, Array.IndexOf(debate.DebateGain, debate.DebateGain.Max()) - 1);
        for (var guard = 0; guard < 20; guard++)
        {
            if (CampaignModel.Estimate(world, country) is not { } o || world.Politics![country.Id].Campaign is not { } c)
                return;
            var promise = c.Points >= CampaignModel.PromiseCost(b, world.Politics[country.Id], c) ? o.Options.FirstOrDefault() : null;
            var trip = Array.IndexOf(o.TripGain, o.TripGain.DefaultIfEmpty(0).Max());
            var choices = new List<(double PerPoint, Func<bool> Act)>();
            if (c.Points >= b.TripCost && trip >= 0 && o.TripGain[trip] > 0)
                choices.Add((o.TripGain[trip] / b.TripCost, () => PoliticsActions.CampaignTrip(world, country.Id, trip)));
            if (c.Points >= b.MediaCost && o.MediaGain > 0)
                choices.Add((o.MediaGain / b.MediaCost, () => PoliticsActions.CampaignMedia(world, country.Id)));
            if (promise != null)
                choices.Add((promise.Gain / CampaignModel.PromiseCost(b, world.Politics[country.Id], c),
                    () => PoliticsActions.Pledge(world, country.Id, promise.Law, promise.Variant)));
            if (choices.Count == 0 || !choices.MaxBy(x => x.PerPoint).Act())
                return;
        }
    }
}
