using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Scenarios.Systems;

/// <summary>Цель сценария: каждый день, после всех расчётов, — достигнута ли, провалена ли. MODEL.md, «Сценарии с целями».</summary>
public sealed class ScenarioSystem : ISimSystem
{
    public string Name => "Цель сценария";
    public SimPhase Phase => SimPhase.Events;
    public SimFrequency Frequency => SimFrequency.Daily;

    public void Run(World world) => ScenarioModel.Day(world);
}
