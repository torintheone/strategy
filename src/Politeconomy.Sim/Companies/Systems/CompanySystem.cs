using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Companies.Systems;

/// <summary>Месяц компаний: продажи и прибыль; в январе — итоги года, доли рынка, разорения. MODEL.md, «Компании».</summary>
public sealed class CompanySystem : ISimSystem
{
    public string Name => "Компании";
    public SimPhase Phase => SimPhase.Economy;
    public SimFrequency Frequency => SimFrequency.Monthly;

    public void Run(World world)
    {
        if (world.Companies == null)
            throw new InvalidOperationException("Компании не созданы: вызовите CompanyModel.Setup");
        CompanyModel.Update(world);
    }
}
