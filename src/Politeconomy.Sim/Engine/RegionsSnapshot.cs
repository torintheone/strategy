using Politeconomy.Sim.Model;
using Politeconomy.Sim.Regions;

namespace Politeconomy.Sim.Engine;

/// <summary>
/// Регионы страны игрока: действующее правило помощи бедным и почему его нельзя сменить, почему нельзя поехать, идущие программы,
/// история каждого региона по январям, губернаторы, предприятия под угрозой закрытия.
/// </summary>
public sealed record RegionsSnapshot(string Country, string Support, string? WhyNoSupport, string? WhyNoVisit, IReadOnlyList<RegionProgram> Programs,
    IReadOnlyDictionary<string, IReadOnlyList<RegionYear>> History, IReadOnlyDictionary<string, GovernorSnapshot> Governors,
    IReadOnlyList<ClosureSnapshot> Closures)
{
    public static RegionsSnapshot? Capture(World world)
    {
        if (world.PlayerCountry is not { } me || world.RegionLife?.Countries.GetValueOrDefault(me) is not { } c)
            return null;
        var regions = RegionModel.Of(world, me);
        return new RegionsSnapshot(me, RegionActions.Support(world, me).Id, RegionActions.WhyNoSupport(world, me),
            regions.Count > 0 ? RegionActions.WhyNoVisit(world, me, null) : "Нет своих регионов.", c.Programs.ToList(),
            regions.Where(r => world.RegionLife.History.ContainsKey(r.Id))
                .ToDictionary(r => r.Id, r => (IReadOnlyList<RegionYear>)world.RegionLife.History[r.Id].ToList(), StringComparer.Ordinal), GovernorSnapshot.Capture(world, me), ClosureSnapshot.Capture(world, me));
    }

    /// <summary>Почему помощь этому региону начать нельзя; null — можно.</summary>
    public string? WhyNoProgram(Data.GameData data, string region, string program) => RegionActions.WhyNoProgram(data, Programs, region, program);
}
