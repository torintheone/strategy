using Godot;
using Politeconomy.Game.UI;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Geo;

namespace Politeconomy.Game.Map;

/// <summary>
/// Заводы, шахты и электростанции на карте: свои — всегда, чужие — бледнее и только вблизи, поверх подписей: круглый значок над названием области. У стройки вокруг значка
/// растёт кольцо, готовый объект закрашен. Рядом — красные значки: завод, который хотят закрыть, и протест (большой — где начался, точка — куда дошёл). Издалека вместо значков — точки. Размер на экране постоянный.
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

    sealed record Site(Vector2 At, float Shift, string Icon, float Progress, bool Done, bool Stopped, bool Own, bool Trouble = false, bool Small = false);

    IReadOnlyList<Site> _sites = [];
    WorldMap _map = null!;
    Transform2D _shown;

    /// <summary>Сколько своих объектов на карте — для дымового теста.</summary>
    public int Count => _sites.Count(s => s is { Own: true, Trouble: false });
    public int Troubles => _sites.Count(s => s is { Own: true, Trouble: true });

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
        {
            var own = country.Id == snapshot.PlayerCountry;
            var projects = (country.Infrastructure?.Projects ?? []).Where(p => p.Region != null).ToLookup(p => p.Region!);
            var closures = (own ? snapshot.Regions?.Closures ?? [] : []).Where(x => x.Decision == null).ToLookup(x => x.Region);
            // У других стран видно только крупное: массовые протесты и сильнее.
            var protests = (country.Politics?.Protests ?? []).Where(p => own || p.Stage >= 2).SelectMany(p => p.Regions.Select((r, i) => (Region: r, Start: i == 0))).ToLookup(x => x.Region, x => x.Start);
            foreach (var id in projects.Select(g => g.Key).Concat(closures.Select(g => g.Key)).Concat(protests.Select(g => g.Key)).Distinct())
            {
                if (_map.Region(id) is not { Country: { } home } region)
                    continue;
                var stopped = snapshot.ControllerOf(id, home) != country.Id;
                var at = new Vector2(region.LabelX, region.LabelY);
                var row = projects[id].OrderBy(p => p.Id).Select(p => new Site(at, 0, p.Icon ?? "factory", (float)p.Progress(snapshot.Date), p.Done, stopped, own))
                    .Concat(closures[id].Select(_ => new Site(at, 0, "factory", 0, true, false, own, Trouble: true))).ToList();
                if (protests.Contains(id))
                    row.Add(new Site(at, 0, "protest", 0, true, false, own, Trouble: true, Small: !protests[id].Any(start => start)));
                for (var i = 0; i < row.Count; i++)
                    sites.Add(row[i] with { Shift = i - (row.Count - 1) / 2f });
            }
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
            var color = site.Stopped || site.Trouble ? UiTheme.Critical : site.Own ? Ink : UiTheme.TextMuted;
            if (!near || site.Small)
            {
                DrawCircle(p, DotRadius + (site.Trouble ? 3.5f : 1.5f), UiTheme.Panel, true, -1, true);
                DrawCircle(p, DotRadius, new Color(color, site.Done ? 1 : 0.55f), true, -1, true);
                continue;
            }
            DrawCircle(p, Radius + 2, UiTheme.Panel, true, -1, true);
            // Беда — красным по светлому: своя страна на карте тоже красная.
            if (site.Trouble)
                DrawArc(p, Radius - 1, 0, Mathf.Tau, 48, color, 3, true);
            else if (site.Done)
                DrawCircle(p, Radius, color, true, -1, true);
            else
            {
                DrawArc(p, Radius, 0, Mathf.Tau, 48, UiTheme.Track, 3, true);
                DrawArc(p, Radius, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * Mathf.Max(0.02f, site.Progress), 48, color, 3, true);
            }
            DrawSetTransform(p, 0, new Vector2(0.72f, 0.72f));
            Glyphs.Draw(this, site.Icon, Vector2.Zero, site.Trouble ? color : site.Done ? UiTheme.Panel : site.Own ? Ink : UiTheme.TextMuted);
            DrawSetTransform(Vector2.Zero);
        }
    }
}
