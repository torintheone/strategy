using Godot;
using Politeconomy.Game.UI;
using Politeconomy.Sim.Views;

namespace Politeconomy.Game.Map;

/// <summary>
/// Анимации поверх карты в экранных координатах (под подписями): круги, расходящиеся от места новости, и дуги торговли
/// страны игрока с бегущими по ним огоньками. Размеры постоянны на экране при любом масштабе.
/// </summary>
public partial class MapEffectsLayer : Control
{
    const float PulseSeconds = 2.4f;
    const float PulseRadius = 34f;
    const float FlowSpeed = 0.22f;
    const int FlowDots = 3;

    static readonly Color Good = Color.FromHtml("#5cc48a");
    static readonly Color Bad = UiTheme.Critical;
    static readonly Color Neutral = UiTheme.AccentLight;
    static readonly Color Trade = Color.FromHtml("#8fc3f5");

    readonly List<(MapPulse Pulse, float Age, float Delay)> _pulses = [];
    IReadOnlyList<TradeRoute> _routes = [];
    float _flow;
    float _routesAlpha;
    bool _routesShown;

    /// <summary>Сколько импульсов сейчас на экране — для дымового теста.</summary>
    public int ActivePulses => _pulses.Count;
    /// <summary>Сколько импульсов было за игру — для дымового теста.</summary>
    public int TotalPulses { get; private set; }
    /// <summary>Сколько линий торговли видно — для дымового теста.</summary>
    public int VisibleRoutes => _routesShown ? _routes.Count : 0;

    public void Setup()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    /// <summary>Новые импульсы: расходятся друг за другом с небольшим сдвигом, чтобы порция новостей не вспыхнула разом.</summary>
    public void AddPulses(IReadOnlyList<MapPulse> pulses)
    {
        for (var i = 0; i < pulses.Count; i++)
            _pulses.Add((pulses[i], 0, i * 0.25f));
        TotalPulses += pulses.Count;
    }

    public void SetRoutes(IReadOnlyList<TradeRoute> routes, bool shown)
    {
        _routes = routes;
        _routesShown = shown && routes.Count > 0;
    }

    public override void _Process(double delta)
    {
        var dt = (float)delta;
        for (var i = _pulses.Count - 1; i >= 0; i--)
        {
            var (pulse, age, wait) = _pulses[i];
            if (wait > 0)
                _pulses[i] = (pulse, age, wait - dt);
            else if (age + dt >= PulseSeconds)
                _pulses.RemoveAt(i);
            else
                _pulses[i] = (pulse, age + dt, 0);
        }
        _flow = (_flow + dt * FlowSpeed) % 1;
        _routesAlpha = Mathf.MoveToward(_routesAlpha, _routesShown ? 1 : 0, dt / 0.3f);
        if (_pulses.Count > 0 || _routesAlpha > 0)
            QueueRedraw();
    }

    public override void _Draw()
    {
        var xf = GetViewport().CanvasTransform;
        var screen = GetViewportRect().Grow(60);
        if (_routesAlpha > 0)
            foreach (var route in _routes)
                DrawRoute(xf, route, _routesAlpha);
        foreach (var (pulse, age, wait) in _pulses)
        {
            if (wait > 0)
                continue;
            var p = xf * new Vector2(pulse.X, pulse.Y);
            if (screen.HasPoint(p))
                DrawPulse(p, pulse, age / PulseSeconds);
        }
    }

    void DrawPulse(Vector2 p, MapPulse pulse, float t)
    {
        var color = pulse.Tone switch { "good" => Good, "bad" => Bad, _ => Neutral };
        // Важная новость — крупнее; своя — с двумя кругами.
        var size = PulseRadius * Mathf.Clamp(0.6f + pulse.Weight / 150f, 0.6f, 1.3f);
        var eased = 1 - (1 - t) * (1 - t);
        var fade = 1 - t;
        DrawCircle(p, 3.5f, new Color(color, 0.9f * fade), true, -1, true);
        DrawArc(p, 4 + size * eased, 0, Mathf.Tau, 48, new Color(color, 0.85f * fade), pulse.Home ? 2.2f : 1.6f, true);
        if (pulse.Home && t > 0.2f)
        {
            var t2 = (t - 0.2f) / 0.8f;
            DrawArc(p, 4 + size * (1 - (1 - t2) * (1 - t2)), 0, Mathf.Tau, 48, new Color(color, 0.6f * (1 - t2)), 1.4f, true);
        }
    }

    void DrawRoute(Transform2D xf, TradeRoute route, float alpha)
    {
        var a = xf * new Vector2(route.FromX, route.FromY);
        var b = xf * new Vector2(route.ToX, route.ToY);
        var length = a.DistanceTo(b);
        if (length < 8)
            return;
        // Дуга изогнута вверх (к северу), как маршрут на глобусе.
        var mid = (a + b) / 2;
        var normal = new Vector2(-(b - a).Y, (b - a).X).Normalized();
        if (normal.Y > 0)
            normal = -normal;
        var control = mid + normal * length * 0.22f;
        const int steps = 40;
        var points = new Vector2[steps + 1];
        for (var i = 0; i <= steps; i++)
            points[i] = Bezier(a, control, b, i / (float)steps);
        var width = 1.2f + 2.3f * route.Strength;
        DrawPolyline(points, new Color(UiTheme.Ocean, 0.5f * alpha), width + 2, true);
        DrawPolyline(points, new Color(Trade, (0.35f + 0.35f * route.Strength) * alpha), width, true);
        for (var k = 0; k < FlowDots; k++)
        {
            var t = (_flow + k / (float)FlowDots) % 1;
            var fade = Mathf.Sin(t * Mathf.Pi);
            DrawCircle(Bezier(a, control, b, t), 1.6f + width * 0.6f, new Color(Colors.White, 0.85f * fade * alpha), true, -1, true);
        }
        DrawCircle(b, 2.5f + route.Strength * 2, new Color(Trade, 0.9f * alpha), true, -1, true);
    }

    static Vector2 Bezier(Vector2 a, Vector2 c, Vector2 b, float t)
    {
        var u = 1 - t;
        return u * u * a + 2 * u * t * c + t * t * b;
    }
}
