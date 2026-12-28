using Politeconomy.Sim.Model;
using Politeconomy.Sim.Regions;

namespace Politeconomy.Sim.Engine;

/// <summary>
/// Губернатор в снимке: просьба и её срок, выборы, доля помощи, которая при нём доходит до людей, шанс остаться после выборов, почему нельзя
/// сменить и почему нельзя поговорить (по id разговора; null — можно), кандидаты на замену с их долей помощи.
/// </summary>
public sealed record GovernorSnapshot(string Region, CharacterSnapshot Person, bool Rebel, double Quality, GovernorWish? Wish, DateOnly? Election, double StayChance,
    string? WhyNoReplace, double Upset, IReadOnlyDictionary<string, string?> WhyNoTalk, IReadOnlyList<(CharacterSnapshot Person, double Quality)> Candidates)
{
    public static IReadOnlyDictionary<string, GovernorSnapshot> Capture(World world, string country)
    {
        var b = world.Data.GovernorsBalance;
        return world.RegionLife!.Countries[country].Governors.ToDictionary(x => x.Key, x => new GovernorSnapshot(x.Key, CharacterSnapshot.Of(x.Value.Person, world.Date),
            x.Value.Rebel, GovernorModel.Quality(b, x.Value.Person, x.Value.Rebel), x.Value.Wish, x.Value.Election, GovernorModel.StayChance(b, x.Value),
            GovernorActions.WhyNoReplace(world, x.Value), GovernorActions.Upset(b, x.Value.Person.Popularity),
            world.Data.Governors.Talks.ToDictionary(t => t.Id, t => GovernorActions.WhyNoTalk(world, x.Value, t), StringComparer.Ordinal),
            x.Value.Candidates.Select(p => (CharacterSnapshot.Of(p, world.Date), GovernorModel.Quality(b, p, false))).ToList()), StringComparer.Ordinal);
    }
}
