using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Agenda.Systems;

/// <summary>Повестка и подсказки министров страны игрока: каждый день, после событий. MODEL.md, «Повестка и подсказки министров».</summary>
public sealed class AgendaSystem : ISimSystem
{
    public string Name => "Повестка";
    public SimPhase Phase => SimPhase.Events;
    public SimFrequency Frequency => SimFrequency.Daily;

    public void Run(World world) => AgendaModel.Day(world);
}
