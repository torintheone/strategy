using Politeconomy.Sim.Model;
using Politeconomy.Sim.Regions;

namespace Politeconomy.Sim.Engine;

/// <summary>
/// Предприятие, которое хотят закрыть или которому уже помогают: сколько людей и на сколько вырастет безработица региона, срок ответа,
/// что решено и до какого дня платим; Price — цена выкупа компании, долл.; WhyNot — почему так решить нельзя (по id решения; null — можно).
/// </summary>
public sealed record ClosureSnapshot(int Id, string Region, string Name, string Industry, string Kind, string Object, double Jobs, double Points, double Wages,
    DateOnly Announced, DateOnly Deadline, string? Decision, DateOnly? Until, double Cost, double? Price, IReadOnlyDictionary<string, string?> WhyNot)
{
    public static IReadOnlyList<ClosureSnapshot> Capture(World world, string country) =>
        world.RegionLife!.Countries[country].Closures.Select(x => new ClosureSnapshot(x.Id, x.Region, x.Name, x.Industry, ClosureModel.Kind(world.Data, x.Industry), ClosureModel.Object(world.Data, x.Industry),
            x.Jobs, x.Points, x.Wages, x.Announced, x.Deadline, x.Decision, x.Until, x.Cost, x.Decision == null ? ClosureModel.Price(world, country, x) : null,
            world.Data.RegionEconomy.Closures.Choices.ToDictionary(c => c.Id, c => ClosureModel.WhyNot(world, country, x, c.Id), StringComparer.Ordinal))).ToList();
}
