using Politeconomy.Sim.Companies;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Regions;
using Politeconomy.Sim.Society;

namespace Politeconomy.Sim.Politics;

/// <summary>
/// Где идёт протест: начинается в одном регионе — там, где людям хуже всего, — и с каждой стадией расходится по соседям, а стихая,
/// возвращается туда, где начался. На силу протеста места не влияют; влияет помощь региону, с которого всё началось (<see cref="Ease"/>).
/// Случайность своя: ход протестов в стране от мест не меняется. MODEL.md, «Протесты: где начинаются и куда идут».
/// </summary>
public static class ProtestPlaces
{
    /// <summary>Протест начался: region — где именно, если известно (закрылся завод), иначе регион выбирается.</summary>
    public static void Begin(World world, Country country, Protest protest, string? region)
    {
        if (world.RegionLife == null)
            return;
        // Протест может начаться и посреди месяца: регионы считаются заново, чтобы загрузка сохранения не меняла выбор.
        RegionModel.Forget(world, country.Id);
        if (region == null && protest.Regions.Count == 0)
        {
            var regions = RegionModel.Of(world, country.Id);
            if (regions.Count == 0)
                return;
            region = Pick(Rng(world, country, protest), regions, r => Weight(world, r, protest.Class)).Id;
        }
        if (region != null && !protest.Regions.Contains(region))
            protest.Regions.Add(region);
        RegionModel.Forget(world, country.Id);
    }

    /// <summary>Месяц: протест доходит до новых регионов или уходит из дальних — сколько людей ими охвачено, решает стадия.</summary>
    public static void Month(World world, Country country, CountryPolitics p)
    {
        if (world.RegionLife == null || p.Protests.Count == 0)
            return;
        var b = world.Data.RegionTroubleBalance;
        // Как и в начале протеста: выбор регионов зависит только от состояния мира, а не от того, когда их считали в последний раз.
        RegionModel.Forget(world, country.Id);
        var regions = RegionModel.Of(world, country.Id);
        if (regions.Count == 0)
            return;
        var life = regions.ToDictionary(r => r.Id, StringComparer.Ordinal);
        var map = world.War is { } war ? Military.WarModel.MapOf(world, war) : null;
        var changed = false;
        foreach (var protest in p.Protests)
        {
            // Регион заняла другая страна.
            changed |= protest.Regions.RemoveAll(r => !life.ContainsKey(r)) > 0;
            if (protest.Regions.Count == 0)
            {
                Begin(world, country, protest, null);
                changed = true;
            }
            var goal = b.Reach[Math.Clamp(protest.Stage, 0, b.Reach.Count - 1)];
            var covered = protest.Regions.Sum(r => life[r].Share);
            var rng = Rng(world, country, protest);
            for (var step = Math.Max(1, regions.Count / b.SpreadSteps); step > 0 && covered < goal; step--)
            {
                var near = protest.Regions.SelectMany(r => map?.Neighbors(r) ?? []).Select(n => n.Id).ToHashSet(StringComparer.Ordinal);
                var free = regions.Where(r => !protest.Regions.Contains(r.Id)).ToList();
                if (free.Count == 0)
                    break;
                var next = Pick(rng, free, r => Weight(world, r, protest.Class) * (near.Contains(r.Id) ? b.Neighbor : 1));
                protest.Regions.Add(next.Id);
                covered += next.Share;
                changed = true;
            }
            while (protest.Regions.Count > 1 && covered - life[protest.Regions[^1]].Share >= goal)
            {
                covered -= life[protest.Regions[^1]].Share;
                protest.Regions.RemoveAt(protest.Regions.Count - 1);
                changed = true;
            }
        }
        if (changed)
            RegionModel.Forget(world, country.Id);
    }

    /// <summary>
    /// Региону помогли: протест, который начался именно там, остывает. Другие регионы вышли за компанию, поэтому помощь им его не трогает.
    /// </summary>
    internal static void Ease(World world, string country, string region, double calm)
    {
        foreach (var protest in world.Politics?.Countries.GetValueOrDefault(country)?.Protests ?? [])
            if (protest.Regions.Count > 0 && protest.Regions[0] == region)
                protest.Calm += calm;
    }

    /// <summary>Настроение региона, через который идут протесты, пункты.</summary>
    internal static double Mood(World world, string country, string region)
    {
        var mood = world.Data.RegionTroubleBalance.StreetMood;
        return -(world.Politics?.Countries.GetValueOrDefault(country)?.Protests.Where(x => x.Regions.Contains(region)).Sum(x => mood * (x.Stage + 1)) ?? 0);
    }

    /// <summary>Насколько вероятно, что класс выйдет именно здесь: людей много, они злы, и таких, как он, здесь больше.</summary>
    static double Weight(World world, RegionLife r, int k)
    {
        var b = world.Data.RegionTroubleBalance;
        var e = world.Economy![r.Country];
        var total = Math.Max(1e-9, e.Output.Sum());
        double Local(params string[] ids)
        {
            var at = ids.Select(id => CompanyModel.Index(world.Data, id)).ToList();
            return at.Sum(i => r.Industries[i]) / Math.Max(0.005, at.Sum(i => e.Output[i]) / total);
        }
        var kin = k switch
        {
            ClassIds.Farmers => Local("agriculture"),
            ClassIds.Skilled => Local("coal_ores", "metallurgy", "machinery", "chemicals", "electronics", "light"),
            ClassIds.Unemployed => r.Unemployment / Math.Max(0.1, e.Unemployment * 100),
            ClassIds.Professionals => Local("it_comm", "finance", "education"),
            _ => 1,
        };
        return r.Share * Math.Exp((50 - r.Mood) / b.MoodScale) * Math.Clamp(kin, 0.1, 5);
    }

    /// <summary>Случайный регион: чем больше вес, тем вероятнее.</summary>
    internal static RegionLife Pick(DeterministicRandom rng, IReadOnlyList<RegionLife> regions, Func<RegionLife, double> weight)
    {
        var weights = regions.Select(weight).ToArray();
        var roll = rng.NextDouble() * weights.Sum();
        for (var i = 0; i < weights.Length; i++)
            if ((roll -= weights[i]) < 0)
                return regions[i];
        return regions[^1];
    }

    static DeterministicRandom Rng(World world, Country country, Protest protest) => CompanyModel.Rng(world, country.Id, "protest:" + protest.Id);
}
