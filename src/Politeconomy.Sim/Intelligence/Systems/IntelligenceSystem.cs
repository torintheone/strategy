using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Intelligence.Systems;

/// <summary>Месяц разведки: сила служб, контрразведка, рост и раскрытие сетей, итоги операций игрока, показатель для карты. MODEL.md, «Разведка».</summary>
public sealed class IntelligenceSystem : ISimSystem
{
    public string Name => "Разведка";
    public SimPhase Phase => SimPhase.Diplomacy;
    public SimFrequency Frequency => SimFrequency.Monthly;

    public void Run(World world) => IntelligenceModel.Month(world);
}
