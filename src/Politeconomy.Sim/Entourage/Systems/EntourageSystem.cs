using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Entourage.Systems;

/// <summary>Месяц окружения игрока: лояльность, ссоры, уходы и обиды. MODEL.md, «Окружение».</summary>
public sealed class EntourageSystem : ISimSystem
{
    public string Name => "Окружение";
    public SimPhase Phase => SimPhase.Politics;
    public SimFrequency Frequency => SimFrequency.Monthly;

    public void Run(World world) => EntourageModel.Month(world);
}
