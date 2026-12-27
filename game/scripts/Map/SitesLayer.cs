using Godot;
using Politeconomy.Game.UI;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Geo;

namespace Politeconomy.Game.Map;

/// <summary>
/// Заводы, шахты и электростанции на карте: свои — всегда, чужие — бледнее и только вблизи, поверх подписей: круглый значок над названием области. У стройки вокруг значка
/// растёт кольцо, готовый объект закрашен. Издалека вместо значков — точки. Размер на экране постоянный.
/// </summary>
public partial class SitesLayer : Control
{
    const float Radius = 15;
    const float DotRadius = 4;
    const float Step = 2 * Radius + 5;
    /// <summary>С какого масштаба видны значки, а не точки: примерно когда на экране одна большая страна.</summary>
    const float IconZoom = 0.55f;
    static Color Ink => UiTheme.TextPrimary;
    /// <summary>Насколько значок выше точки подписи области, чтобы не закрывать название.</summary>
    const float Lift = 30;

    sealed record Site(Vector2 At, float Shift, string Icon, float Progress, bool Done, bool Stopped, bool Own);

    IReadOnlyList<Site> _sites = [];
    WorldMap _map = null!;
    Transform2D _shown;

    /// <summary>Сколько своих объектов на карте — для дымового теста.</summary>
    public int Count => _sites.Count(s => s.Own);

    public void Setup(WorldMap map)
    {
        _map = map;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    public void Show(WorldSnapshot snapshot)
    {
        var sites = new List<Site>();
        foreach (var country in snapshot.Countries.Values.OrderBy(c => c.Id == snapshot.PlayerCountry))
        foreach (var group in (country.Infrastructure?.Projects ?? []).Where(p => p.Region != null).GroupBy(p => p.Region!))
        {
            if (_map.Region(group.Key) is not { Country: { } home } region)
                continue;
            var stopped = snapshot.ControllerOf(region.Id, home) != country.Id;
            var list = group.OrderBy(p => p.Id).ToList();
            for (var i = 0; i < list.Count; i++)
                sites.Add(new Site(new Vector2(region.LabelX, region.LabelY), i - (list.Count - 1) / 2f, list[i].Icon ?? "factory",
                    (float)list[i].Progress(snapshot.Date), list[i].Done, stopped, country.Id == snapshot.PlayerCountry));
        }
        if (sites.Count == 0 && _sites.Count == 0)
            return;
        _sites = sites;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        var xf = GetViewport().CanvasTransform;
        if (_sites.Count == 0 || xf == _shown)
            return;
        _shown = xf;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var xf = GetViewport().CanvasTransform;
        var near = xf.Scale.X >= IconZoom;
        var screen = GetViewportRect().Grow(60);
        foreach (var site in _sites)
        {
            if (!near && !site.Own)
                continue;
            var p = xf * site.At + (near ? new Vector2(site.Shift * Step, -Lift) : new Vector2(site.Shift * DotRadius * 2.5f, 0));
            if (!screen.HasPoint(p))
                continue;
            var color = site.Stopped ? UiTheme.Critical : site.Own ? Ink : UiTheme.TextMuted;
            if (!near)
            {
                DrawCircle(p, DotRadius + 1.5f, UiTheme.Panel, true, -1, true);
                DrawCircle(p, DotRadius, new Color(color, site.Done ? 1 : 0.55f), true, -1, true);
                continue;
            }
            DrawCircle(p, Radius + 2, UiTheme.Panel, true, -1, true);
            if (site.Done)
                DrawCircle(p, Radius, color, true, -1, true);
            else
            {
                DrawArc(p, Radius, 0, Mathf.Tau, 48, UiTheme.Track, 3, true);
                DrawArc(p, Radius, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * Mathf.Max(0.02f, site.Progress), 48, color, 3, true);
            }
            DrawSetTransform(p, 0, new Vector2(0.72f, 0.72f));
            Glyphs.Draw(this, site.Icon, Vector2.Zero, site.Done ? UiTheme.Panel : site.Own ? Ink : UiTheme.TextMuted);
            DrawSetTransform(Vector2.Zero);
        }
    }
}
