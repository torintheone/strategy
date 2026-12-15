using Godot;
using Politeconomy.Game.UI;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Portraits;

namespace Politeconomy.Game;

/// <summary>Портреты и иллюстрации событий (часть 8.1): дымовая проверка.</summary>
public partial class Main
{
    /// <summary>
    /// Дымовой тест: глава России получает портрет из Восточной Европы, ведущий США — портрет ведущего, без страны — силуэт;
    /// у всех иллюстраций событий есть картинка.
    /// </summary>
    bool SmokePortraits(WorldSnapshot snapshot)
    {
        var portrait = new Portrait();
        portrait.Show(snapshot, "RUS", snapshot.Countries["RUS"].Government!.Leader);
        var leader = portrait.PictureId?.StartsWith("p_east_europe_pol_") == true;
        portrait.Show("USA", PortraitRoles.Anchor, true, 40, 3);
        var anchor = portrait.PictureId?.StartsWith("p_north_america_oceania_tv_f_") == true;
        portrait.Show(false, 50, 1);
        var silhouette = portrait.PictureId == null;
        portrait.Free();
        var images = _data.Events.Events.Where(e => e.Image != null).ToList();
        var events = images.Count >= 50 && images.All(e => ResourceLoader.Exists($"res://assets/events/{e.Image}.webp"));
        return leader && anchor && silhouette && events;
    }
}
