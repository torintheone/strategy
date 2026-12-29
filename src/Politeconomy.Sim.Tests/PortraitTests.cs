using Politeconomy.Sim.Model;
using Politeconomy.Sim.Portraits;

namespace Politeconomy.Sim.Tests;

public class PortraitTests
{
    static Data.PortraitsFile File => TestData.Game.Portraits;
    static string Assets => Path.Combine(TestData.Game.Directory, "..", "game", "assets");

    [Fact]
    public void EveryListedPortraitAndEventImageHasFile()
    {
        Assert.True(File.Portraits.Count >= 50);
        foreach (var p in File.Portraits)
            Assert.True(System.IO.File.Exists(Path.Combine(Assets, "portraits", p.Id + ".webp")), p.Id);
        foreach (var e in TestData.Game.Events.Events.Where(e => e.Image != null))
            Assert.True(System.IO.File.Exists(Path.Combine(Assets, "events", e.Image + ".webp")), e.Id);
    }

    [Fact]
    public void PickMatchesRegionGenderAgeAndIsStable()
    {
        var id = PortraitModel.Pick(File, "DEU", PortraitRoles.Politician, female: true, age: 52, seed: 1234);
        Assert.NotNull(id);
        var p = File.Portraits.Single(x => x.Id == id);
        Assert.Equal(("nw_europe", "pol", "f", "mid"), (p.Region, p.Role, p.Gender, p.Age));
        Assert.Equal(id, PortraitModel.Pick(File, "DEU", PortraitRoles.Politician, true, 52, 1234));
        // Разные люди одного пола и возраста получают разные лица.
        var faces = Enumerable.Range(0, 40).Select(s => PortraitModel.Pick(File, "JPN", PortraitRoles.Politician, false, 50, s)).Distinct().Count();
        Assert.True(faces >= 3, $"лиц {faces}");
    }

    /// <summary>Номера в правительстве идут подряд, поэтому соседи по нему не должны быть на одно лицо (D-472).</summary>
    [Fact]
    public void NeighboursByNumberHaveDifferentFaces()
    {
        var count = File.Portraits.Count(p => (p.Region, p.Role, p.Gender, p.Age) == ("latin_america", "pol", "m", "mid"));
        foreach (var first in new[] { 1, 977, 2_000_000 })
            Assert.Equal(count, Enumerable.Range(first, count).Select(s => PortraitModel.Pick(File, "BRA", PortraitRoles.Politician, false, 50, s)).Distinct().Count());
    }

    [Fact]
    public void EveryCountryGetsPortraitForEveryRoleGenderAndAge()
    {
        foreach (var c in TestData.Game.Countries.Countries)
            foreach (var role in PortraitRoles.All)
                foreach (var female in new[] { false, true })
                    foreach (var age in new[] { 32, 50, 70 })
                        Assert.NotNull(PortraitModel.Pick(File, c.Id, role, female, age, c.Id.Length + age));
        Assert.Null(PortraitModel.Pick(File, "XXX", PortraitRoles.Politician, false, 50, 1));
    }

    [Fact]
    public void MilitaryOnlyInJuntaOnSecurityPosts()
    {
        Assert.Equal(PortraitRoles.Military, PortraitModel.Role(PoliticalSystem.MilitaryRegime, null));
        Assert.Equal(PortraitRoles.Military, PortraitModel.Role(PoliticalSystem.MilitaryRegime, "defense"));
        Assert.Equal(PortraitRoles.Politician, PortraitModel.Role(PoliticalSystem.MilitaryRegime, "finance"));
        Assert.Equal(PortraitRoles.Politician, PortraitModel.Role(PoliticalSystem.PresidentialRepublic, "defense"));
    }
}
