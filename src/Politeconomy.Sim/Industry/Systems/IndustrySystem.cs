using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Industry.Systems;

/// <summary>Месяц отраслей: спрос на сырьё и детали, импорт, нехватка, цены, поддержка. MODEL.md, «Отрасли и цепочки поставок».</summary>
public sealed class IndustrySystem : ISimSystem
{
    public string Name => "Отрасли";
    public SimPhase Phase => SimPhase.Economy;
    public SimFrequency Frequency => SimFrequency.Monthly;

    public void Run(World world)
    {
        if (world.Industry == null)
            throw new InvalidOperationException("Отрасли не созданы: вызовите IndustryModel.Setup");
        IndustryModel.Update(world);
    }
}
