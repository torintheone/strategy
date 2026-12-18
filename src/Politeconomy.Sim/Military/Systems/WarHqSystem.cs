using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Military.Systems;

/// <summary>Сводка ставки по понедельникам, пока страна игрока воюет. MODEL.md, «Решения на войне».</summary>
public sealed class WarHqSystem : ISimSystem
{
    public string Name => "Сводка ставки";
    public SimPhase Phase => SimPhase.Events;
    public SimFrequency Frequency => SimFrequency.Daily;

    public void Run(World world) => WarHq.Day(world);
}
