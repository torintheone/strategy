using Politeconomy.Sim.Data;
using Politeconomy.Sim.Demography;
using Politeconomy.Sim.Economy;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Government;
using Politeconomy.Sim.Laws;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Save;
using Politeconomy.Sim.Society;

namespace Politeconomy.Sim;

/// <summary>Новая партия или загрузка: мир, экономика, население, классы, разогрев и все системы модели.</summary>
public static class GameSetup
{
    public sealed record Start(Simulation Simulation, WarmupReport? Warmup);

    public static Start NewGame(GameData data, ulong? seed = null)
    {
        var world = WorldFactory.Create(data, seed);
        DemographyModel.Setup(world);
        EconomyModel.Setup(world);
        WarmupReport? report = null;
        if (data.Scenario.WarmupMonths > 0)
        {
            // В разогреве живёт и население (рабочая сила растёт, как в данных), потом и оно возвращается к данным.
            report = EconomyModel.Warmup(world, data.Scenario.WarmupMonths, [.. EconomyModel.Systems(), .. DemographyModel.Systems()]);
            var economy = world.Economy;
            DemographyModel.Setup(world);
            world.Economy = economy;
        }
        Education.EducationModel.Setup(world);
        SocietyModel.Setup(world);
        GovernmentModel.Setup(world);
        Politics.PoliticsModel.Setup(world);
        LawModel.Setup(world);
        Health.HealthModel.Setup(world);
        Living.LivingModel.Setup(world);
        Energy.EnergyModel.Setup(world);
        Infrastructure.InfrastructureModel.Setup(world);
        Industry.IndustryModel.Setup(world);
        Science.ScienceModel.Setup(world);
        Military.WarModel.Setup(world);
        Diplomacy.DiplomacyModel.Setup(world);
        Ai.AiModel.Setup(world);
        Companies.CompanyModel.Setup(world);
        Intelligence.IntelligenceModel.Setup(world);
        Events.EventModel.Setup(world);
        News.NewsModel.Setup(world);
        Agenda.AgendaModel.Setup(world);
        Politics.InterestGroupsModel.Setup(world);
        Politics.ProtestModel.Setup(world);
        world.Budgets = new Budget.WorldBudgets();
        Budget.SocialPayments.Ensure(world);
        Regions.RegionModel.Setup(world);
        History.HistoryModel.Setup(world);
        return new Start(new Simulation(world, Systems()), report);
    }

    /// <summary>Все системы модели: законы, экономика, демография, классы, правительство, политика (порядок внутри месяца — по фазам).</summary>
    public static IReadOnlyList<ISimSystem> Systems() =>
        [.. LawModel.Systems(), .. EconomyModel.Systems(), .. Industry.IndustryModel.Systems(), .. Energy.EnergyModel.Systems(), .. Infrastructure.InfrastructureModel.Systems(), .. Science.ScienceModel.Systems(), .. Companies.CompanyModel.Systems(), .. Diplomacy.DiplomacyModel.Systems(), .. Military.WarModel.Systems(), .. Intelligence.IntelligenceModel.Systems(), new Budget.Systems.BudgetCycleSystem(), .. DemographyModel.Systems(),
            .. Education.EducationModel.Systems(), .. Health.HealthModel.Systems(), .. Living.LivingModel.Systems(),
            .. SocietyModel.Systems(), .. Regions.RegionModel.Systems(), .. GovernmentModel.Systems(), .. Politics.PoliticsModel.Systems(),
            .. Ai.AiModel.Systems(), .. History.HistoryModel.Systems(), .. News.NewsModel.Systems(), .. Events.EventModel.Systems(),
            .. Agenda.AgendaModel.Systems(), .. Scenarios.ScenarioModel.Systems()];

    /// <summary>Подключить системы модели к миру из сохранения.</summary>
    public static Simulation Resume(World world)
    {
        world.Budgets ??= new Budget.WorldBudgets();
        LawModel.Ensure(world);
        Industry.IndustryModel.Ensure(world);
        Budget.SocialPayments.Ensure(world);
        IncomeDetails.Ensure(world);
        Diplomacy.DiplomacyModel.Ensure(world);
        Military.WarModel.Ensure(world);
        Ai.AiModel.Ensure(world);
        Companies.CompanyModel.Ensure(world);
        Intelligence.IntelligenceModel.Ensure(world);
        Events.EventModel.Ensure(world);
        News.NewsModel.Ensure(world);
        Agenda.AgendaModel.Ensure(world);
        Regions.RegionModel.Ensure(world);
        History.HistoryModel.Ensure(world);
        return new(world, Systems());
    }

    public static Simulation Load(GameData data, string path) => Resume(SaveGame.Read(data, path));
}
