using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Regions.Systems;

/// <summary>Месяц регионов: тренды отраслей, помощь игрока, доход, безработица и настроение. MODEL.md, «Регионы: доход, работа, настроение».</summary>
public sealed class RegionSystem : ISimSystem
{
    public string Name => "Регионы";
    public SimPhase Phase => SimPhase.SocialSphere;
    public SimFrequency Frequency => SimFrequency.Monthly;

    public void Run(World world) => RegionModel.Month(world);
}
