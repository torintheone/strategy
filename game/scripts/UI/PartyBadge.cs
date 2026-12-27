using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;

namespace Politeconomy.Game.UI;

/// <summary>
/// Эмблема партии: скруглённый квадрат её цвета и рисунок семейства (звезда у коммунистов, лист у зелёных, колос у аграриев…;
/// поле emblem в data/parties.json). По ней партию узнают в списках, парламенте, выборах и досье.
/// </summary>
public partial class PartyBadge : Control
{
    readonly string _color;
    readonly string _emblem;

    /// <summary>Семейства партий; задаёт Main после загрузки данных.</summary>
    public static GameData? Data { get; set; }

    /// <summary>Рисунки, которые умеет эмблема (для дымового теста: у каждого семейства должен быть свой).</summary>
    public static readonly IReadOnlySet<string> Emblems = new HashSet<string>
    {
        "star", "flag", "rings", "leaf", "sun", "scales", "column", "flame", "shield", "wheat", "megaphone", "capitol",
    };

    public PartyBadge(PartySnapshot party, float size = 34)
    {
        (_color, _emblem) = (party.Color, EmblemOf(party));
        CustomMinimumSize = new Vector2(size, size);
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    static string EmblemOf(PartySnapshot party) => Data?.Family(party.Family).Emblem ?? "";

    public override void _Draw() => Paint(this, Size / 2, Mathf.Min(Size.X, Size.Y), UiTheme.Hex(_color), _emblem);

    /// <summary>Нарисовать эмблему партии на другом элементе (схема партий).</summary>
    public static void Paint(CanvasItem on, Vector2 center, float size, PartySnapshot party) =>
        Paint(on, center, size, UiTheme.Hex(party.Color), EmblemOf(party));

    static void Paint(CanvasItem on, Vector2 center, float size, Color color, string emblem)
    {
        var box = UiTheme.Box(color, null, (int)(size * 0.28f), 0, 0);
        on.DrawStyleBox(box, new Rect2(center - new Vector2(size, size) / 2, new Vector2(size, size)));
        // Рисунок задан в клетке 24×24; на светлых цветах он тёмный, иначе белый на жёлтом не виден.
        var k = size / 34;
        var ink = color.Luminance > 0.55f ? new Color("#22303a") : Colors.White;
        Vector2 P(float x, float y) => center + new Vector2(x, y) * k;
        void Line(float width, params Vector2[] points) => on.DrawPolyline(points, ink, width * k, true);
        void Fill(params Vector2[] points)
        {
            on.DrawColoredPolygon(points, ink);
            on.DrawPolyline([.. points, points[0]], ink, 0.8f * k, true);
        }
        void Disc(float x, float y, float r) => on.DrawCircle(P(x, y), r * k, ink, true, -1, true);
        void Ring(float x, float y, float r, float width) => on.DrawArc(P(x, y), r * k, 0, Mathf.Tau, 32, ink, width * k, true);
        switch (emblem)
        {
            case "star":
                Fill(Enumerable.Range(0, 10).Select(i =>
                {
                    var a = -Mathf.Pi / 2 + i * Mathf.Pi / 5;
                    var r = i % 2 == 0 ? 11.5f : 4.6f;
                    return P(Mathf.Cos(a) * r, Mathf.Sin(a) * r + 0.8f);
                }).ToArray());
                break;
            case "flag":
                Line(2.2f, P(-7, -10.5f), P(-7, 11));
                Fill(P(-6, -10), P(-1, -8), P(4, -10), P(10, -8.5f), P(10, 1), P(4, -0.5f), P(-1, 1.5f), P(-6, 0));
                break;
            case "rings":
                // Два сцепленных кольца — солидарность.
                Ring(-4.4f, 0, 6.2f, 2.6f);
                Ring(4.4f, 0, 6.2f, 2.6f);
                break;
            case "leaf":
                Fill(P(9.5f, -9.5f), P(9, 0), P(5, 6.5f), P(-1, 8), P(-6, 5), P(-7.5f, -0.5f), P(-4.5f, -6), P(1.5f, -9));
                on.DrawPolyline([P(5, -5), P(-4, 4), P(-10, 10.5f)], color, 1.5f * k, true);
                Line(1.8f, P(-6, 5.8f), P(-10, 10.5f));
                break;
            case "sun":
                Disc(0, 0, 4.8f);
                for (var i = 0; i < 8; i++)
                {
                    var a = i * Mathf.Pi / 4;
                    Line(2.1f, P(Mathf.Cos(a) * 7.6f, Mathf.Sin(a) * 7.6f), P(Mathf.Cos(a) * 11.4f, Mathf.Sin(a) * 11.4f));
                }
                break;
            case "scales":
                Line(2, P(0, -10), P(0, 9.5f));
                Line(2, P(-9, -6.5f), P(9, -6.5f));
                Line(2.2f, P(-5, 10), P(5, 10));
                foreach (var x in new[] { -8f, 8f })
                {
                    Line(1.2f, P(x - 3.6f, 2), P(x, -6), P(x + 3.6f, 2));
                    Fill(P(x - 4, 2), P(x + 4, 2), P(x + 2.2f, 5), P(x - 2.2f, 5));
                }
                break;
            case "column":
                Fill(P(-9, -10.5f), P(9, -10.5f), P(9, -7.5f), P(-9, -7.5f));
                Fill(P(-9, 7.5f), P(9, 7.5f), P(9, 10.5f), P(-9, 10.5f));
                foreach (var x in new[] { -4.6f, 0, 4.6f })
                    Line(2.4f, P(x, -7), P(x, 7));
                break;
            case "flame":
                Fill(P(0.5f, -12), P(4, -6.5f), P(7, -2), P(7.6f, 3.2f), P(5.2f, 8), P(0, 10.6f), P(-5.2f, 8), P(-7.4f, 3.2f), P(-6, -1.8f), P(-3.2f, -4.6f), P(-1, -7.5f));
                on.DrawCircle(P(0, 5.2f), 3 * k, color, true, -1, true);
                break;
            case "shield":
                Fill(P(0, -11.5f), P(9, -8.5f), P(9, 0), P(6.5f, 6), P(0, 11.5f), P(-6.5f, 6), P(-9, 0), P(-9, -8.5f));
                on.DrawLine(P(0, -8), P(0, 8), color, 1.8f * k, true);
                on.DrawLine(P(-6.2f, -2), P(6.2f, -2), color, 1.8f * k, true);
                break;
            case "wheat":
                Line(1.8f, P(0, 11.5f), P(0, -5));
                Fill(P(0, -12), P(2.4f, -8), P(0, -4.4f), P(-2.4f, -8));
                for (var i = 0; i < 3; i++)
                    foreach (var side in new[] { -1f, 1f })
                    {
                        var y = -3.5f + i * 4.6f;
                        Fill(P(side * 0.8f, y + 3), P(side * 2.2f, y - 1.8f), P(side * 7, y - 4), P(side * 5.8f, y + 1.2f));
                    }
                break;
            case "megaphone":
                Fill(P(-10, -3.5f), P(-4, -3.5f), P(5.5f, -9), P(5.5f, 8), P(-4, 3), P(-10, 3));
                Line(2.6f, P(-6, 3), P(-4, 10));
                Line(1.8f, P(8.5f, -4.5f), P(10.2f, -0.5f), P(8.5f, 3.5f));
                break;
            case "capitol":
                Fill(P(0, -11.5f), P(11, -5), P(-11, -5));
                foreach (var x in new[] { -7.5f, -2.5f, 2.5f, 7.5f })
                    Line(2.2f, P(x, -3.5f), P(x, 6));
                Fill(P(-11, 7.5f), P(11, 7.5f), P(11, 10.5f), P(-11, 10.5f));
                break;
        }
    }

    /// <summary>Кнопка-ссылка на партию: эмблема и полное название; щелчок открывает её страницу.</summary>
    public static CardButton Link(PartySnapshot party, Action pressed)
    {
        var link = new CardButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, TooltipText = "Открыть страницу партии" };
        link.Setup(padH: 0, padV: 5, radius: 10, flat: true);
        var line = Kit.Row(10);
        link.Body.AddChild(line);
        line.AddChild(new PartyBadge(party, 28));
        line.AddChild(Kit.Line(party.Name, Kit.Body, null, UiTheme.Medium));
        link.PassMouse();
        link.Pressed += () => Kit.Later(pressed);
        return link;
    }
}
