namespace Politeconomy.Sim.Data;

public static partial class DataValidator
{
    /// <summary>Разведка (balance.json → intelligence): длины списков, порядок порогов, вероятности и сроки; показатель сети и пост директора есть в данных.</summary>
    static void ValidateIntelligence(GameData data, Action<string, string> add)
    {
        const string file = "balance.json";
        var b = data.IntelligenceBalance;
        if (b.Funding.Count != 4 || b.Funding.Any(f => f <= 0) || b.Funding[1] != 1 || !b.Funding.SequenceEqual(b.Funding.Order()))
            add(file, "intelligence.funding: нужны 4 положительных уровня по возрастанию, второй — 1 (обычный)");
        if (b.FocusNetworks.Count != 3 || b.FocusCounter.Count != 3)
            add(file, "intelligence.focus_networks и focus_counter: нужны 3 множителя (агенты, поровну, контрразведка)");
        if (b.DossierLevels.Count != 3 || !b.DossierLevels.SequenceEqual(b.DossierLevels.Order()) || b.DossierLevels[0] != b.CollectNetwork)
            add(file, "intelligence.dossier_levels: нужны 3 порога сети по возрастанию, первый — collect_network");
        if (!b.SlotService.SequenceEqual(b.SlotService.Order()))
            add(file, "intelligence.slot_service: пороги должны идти по возрастанию");
        if (b.BudgetLow <= 0 || b.BudgetHigh <= b.BudgetLow)
            add(file, "intelligence: budget_high должен быть больше budget_low, оба больше нуля");
        foreach (var (name, value) in new[]
                 {
                     ("tech_base", b.TechBase), ("counter_speed", b.CounterSpeed), ("counter_slow", b.CounterSlow), ("decay", b.Decay), ("catch", b.Catch),
                     ("catch_loss", b.CatchLoss), ("expose_min", b.ExposeMin), ("expose_max", b.ExposeMax), ("success_base", b.SuccessBase),
                     ("expose_loss", b.ExposeLoss), ("vet_base", b.VetBase), ("vet_leak", b.VetLeak),
                 })
            if (value is < 0 or > 1)
                add(file, $"intelligence.{name}: доля от 0 до 1");
        if (b.CollectMonths <= 0 || b.CollectMax <= 0 || b.DossierMonths <= 0 || b.VetMonths <= 0 || b.VetCooldown <= 0)
            add(file, "intelligence: сроки и collect_max должны быть больше нуля");
        if (data.Government.Posts.All(p => p.Id != Intelligence.IntelligenceModel.DirectorPost))
            add("government.json", $"нет поста директора разведки ({Intelligence.IntelligenceModel.DirectorPost})");
        if (data.Indicators.Indicators.All(i => i.Id != Intelligence.IntelligenceModel.NetworkStat))
            add("indicators.json", $"нет показателя {Intelligence.IntelligenceModel.NetworkStat}");
    }
}
