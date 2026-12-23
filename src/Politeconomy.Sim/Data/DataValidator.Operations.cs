using Politeconomy.Sim.Diplomacy;
using Politeconomy.Sim.Intelligence;

namespace Politeconomy.Sim.Data;

public static partial class DataValidator
{
    /// <summary>Тайные операции (operations.json и balance.json → covert): модель знает каждую операцию, числа в своих пределах, события есть и помечены chain.</summary>
    static void ValidateOperations(GameData data, Action<string, string> add)
    {
        const string file = "operations.json";
        var ids = data.Operations.Operations.Select(o => o.Id).ToList();
        foreach (var id in CovertOps.Kinds.Except(ids))
            add(file, $"нет операции «{id}»");
        foreach (var id in ids.Except(CovertOps.Kinds))
            add(file, $"операцию «{id}» модель не умеет проводить");
        if (ids.Distinct().Count() != ids.Count)
            add(file, "id операций повторяются");
        foreach (var o in data.Operations.Operations)
        {
            var where = $"операция {o.Id}";
            if (new[] { o.Name, o.Text, o.Danger, o.Scandal }.Any(string.IsNullOrWhiteSpace))
                add(file, $"{where}: нужны name, text, danger и scandal");
            if (o.Network is < 1 or > 100)
                add(file, $"{where}: network — от 1 до 100");
            if (o.Months is < 1 or > 36)
                add(file, $"{where}: months — от 1 до 36");
            if (o.Success is < 0 or > 1)
                add(file, $"{where}: success — доля от 0 до 1");
            if (o.Cost is < 0 or > 1 || o.Risk <= 0 || o.Relations < 0 || o.WorldRelations < 0 || o.AiWeight < 0)
                add(file, $"{where}: cost — от 0 до 1% ВВП, risk больше нуля, relations, world_relations и ai_weight не меньше нуля");
            if (o.Sanctions != null && !DiplomacyModel.SanctionLevels.Contains(o.Sanctions))
                add(file, $"{where}: sanctions — partial или full");
            if (data.Events.Event(o.Event) is not { Chain: true })
                add(file, $"{where}: события «{o.Event}» нет в events.json или оно не помечено chain: true");
        }
        var b = data.CovertBalance;
        if (!b.SlotService.SequenceEqual(b.SlotService.Order()))
            add("balance.json", "covert.slot_service: пороги должны идти по возрастанию");
        foreach (var (name, value) in new[]
                 {
                     ("success_max", b.SuccessMax), ("expose_max", b.ExposeMax), ("tech_share", b.TechShare), ("tech_max", b.TechMax), ("sabotage_power", b.SabotagePower),
                     ("sabotage_infra", b.SabotageInfra), ("sabotage_min", b.SabotageMin), ("mole_expose", b.MoleExpose), ("coup_min", b.CoupMin), ("ai_rate", b.AiRate),
                 })
            if (value is < 0 or > 1)
                add("balance.json", $"covert.{name}: доля от 0 до 1");
        if (b.CooldownMonths < 1 || b.MoleDossierMonths < 1 || b.ElectionMonths < 1 || b.PretextMonths < 1 || b.SabotageGdp <= 0)
            add("balance.json", "covert: сроки и sabotage_gdp должны быть больше нуля");
        if (b.ProtestStage is < 0 or > 4)
            add("balance.json", "covert.protest_stage: стадия протеста — от 0 до 4");
    }
}
