using Godot;

namespace Politeconomy.Game.UI;

/// <summary>Значки интерфейса: рисуются линиями, поэтому чёткие при любом масштабе и берут цвет стиля.</summary>
public static class Glyphs
{
    /// <summary>Нарисовать значок примерно 24×24 с центром в точке c.</summary>
    public static void Draw(CanvasItem on, string glyph, Vector2 c, Color color)
    {
        const float w = 1.7f;
        switch (glyph)
        {
            case "government":
                // Здание с колоннами: крыша, три колонны, основание.
                on.DrawPolyline([c + new Vector2(-11, -4), c + new Vector2(0, -11), c + new Vector2(11, -4), c + new Vector2(-11, -4)], color, w, true);
                for (var i = -1; i <= 1; i++)
                    on.DrawLine(c + new Vector2(i * 7, -1), c + new Vector2(i * 7, 8), color, w + 0.6f, true);
                on.DrawLine(c + new Vector2(-12, 11), c + new Vector2(12, 11), color, w, true);
                break;
            case "ministries":
                // Портфель: корпус, ручка, полоса с застёжкой.
                on.DrawPolyline([c + new Vector2(-11, -5), c + new Vector2(11, -5), c + new Vector2(11, 10), c + new Vector2(-11, 10),
                    c + new Vector2(-11, -5)], color, w, true);
                on.DrawPolyline([c + new Vector2(-4, -5), c + new Vector2(-4, -9), c + new Vector2(4, -9), c + new Vector2(4, -5)], color, w, true);
                on.DrawLine(c + new Vector2(-11, 1), c + new Vector2(11, 1), color, w, true);
                on.DrawRect(new Rect2(c + new Vector2(-2.5f, -0.5f), new Vector2(5, 4)), color);
                break;
            case "politics":
                // Урна для голосования: ящик с прорезью и бюллетень над ней.
                on.DrawPolyline([c + new Vector2(-11, -2), c + new Vector2(11, -2), c + new Vector2(11, 11), c + new Vector2(-11, 11),
                    c + new Vector2(-11, -2)], color, w, true);
                on.DrawLine(c + new Vector2(-5, 3), c + new Vector2(5, 3), color, w + 0.6f, true);
                on.DrawPolyline([c + new Vector2(-4, 1), c + new Vector2(-4, -11), c + new Vector2(4, -11), c + new Vector2(4, 1)], color, w, true);
                on.DrawLine(c + new Vector2(-1.5f, -7), c + new Vector2(1.5f, -4), color, w, true);
                on.DrawLine(c + new Vector2(1.5f, -4), c + new Vector2(3, -8), color, w, true);
                break;
            case "laws":
                // Документ с загнутым углом и строками.
                on.DrawPolyline([c + new Vector2(-8, -11), c + new Vector2(4, -11), c + new Vector2(9, -6), c + new Vector2(9, 11),
                    c + new Vector2(-8, 11), c + new Vector2(-8, -11)], color, w, true);
                on.DrawPolyline([c + new Vector2(4, -11), c + new Vector2(4, -6), c + new Vector2(9, -6)], color, w, true);
                for (var i = 0; i < 3; i++)
                    on.DrawLine(c + new Vector2(-4, -2 + i * 5), c + new Vector2(5, -2 + i * 5), color, w, true);
                break;
            case "factory":
                // Завод: труба и пилообразная крыша.
                on.DrawPolyline([c + new Vector2(-11, 10), c + new Vector2(-11, -10), c + new Vector2(-6, -10), c + new Vector2(-6, 0), c + new Vector2(2, -5),
                    c + new Vector2(2, 0), c + new Vector2(11, -5), c + new Vector2(11, 10), c + new Vector2(-11, 10)], color, w, true);
                on.DrawLine(c + new Vector2(-5, 5), c + new Vector2(6, 5), color, w, true);
                break;
            case "mine":
                // Кирка: изогнутая головка и рукоять.
                on.DrawArc(c + new Vector2(-5, 7), 15, -Mathf.Pi * 0.48f, -Mathf.Pi * 0.02f, 20, color, w + 0.8f, true);
                on.DrawLine(c + new Vector2(6, -4), c + new Vector2(-9, 11), color, w + 0.8f, true);
                break;
            case "oil":
                // Капля нефти.
                on.DrawPolyline([c + new Vector2(-6.2f, 0.5f), c + new Vector2(0, -11), c + new Vector2(6.2f, 0.5f)], color, w, true);
                on.DrawArc(c + new Vector2(0, 4), 7.1f, -0.52f, Mathf.Pi + 0.52f, 28, color, w, true);
                break;
            case "power":
                // Молния.
                on.DrawPolyline([c + new Vector2(3, -11), c + new Vector2(-7, 2), c + new Vector2(0, 2), c + new Vector2(-3, 11), c + new Vector2(7, -3),
                    c + new Vector2(0, -3), c + new Vector2(3, -11)], color, w, true);
                break;
            case "atom":
                // Атом: ядро и три орбиты.
                on.DrawCircle(c, 2, color, true, -1, true);
                for (var i = 0; i < 3; i++)
                {
                    var turn = i * Mathf.Pi / 3;
                    on.DrawPolyline(Ellipse(Vector2.Zero, 11, 4.2f).Select(p => c + p.Rotated(turn)).ToArray(), color, w - 0.3f, true);
                }
                break;
            case "dam":
                // Плотина: наклонная стена и волны.
                on.DrawPolyline([c + new Vector2(-2, -10), c + new Vector2(3, -10), c + new Vector2(9, 10), c + new Vector2(-2, 10), c + new Vector2(-2, -10)], color, w, true);
                for (var i = 0; i < 3; i++)
                    on.DrawLine(c + new Vector2(-11, -5 + i * 6), c + new Vector2(-5, -5 + i * 6), color, w, true);
                break;
            case "wind":
                // Ветряк: мачта и три лопасти.
                on.DrawLine(c + new Vector2(0, -2), c + new Vector2(0, 11), color, w, true);
                for (var i = 0; i < 3; i++)
                    on.DrawLine(c + new Vector2(0, -2), c + new Vector2(0, -2) + Vector2.Up.Rotated(i * Mathf.Tau / 3) * 9.5f, color, w + 0.6f, true);
                break;
            case "budget":
                // Круговая диаграмма с выделенным сектором.
                on.DrawArc(c + new Vector2(-1, 1), 10, 0, Mathf.Tau, 40, color, w, true);
                on.DrawLine(c + new Vector2(-1, 1), c + new Vector2(-1, -9), color, w, true);
                on.DrawLine(c + new Vector2(-1, 1), c + new Vector2(8, 5), color, w, true);
                on.DrawColoredPolygon(Sector(c + new Vector2(2, -2), 9, -Mathf.Pi / 2, 0.36f), color);
                break;
            case "diplomacy":
                // Глобус: круг, меридиан-эллипс и две параллели.
                on.DrawArc(c, 11, 0, Mathf.Tau, 40, color, w, true);
                on.DrawPolyline(Ellipse(c, 5, 11), color, w, true);
                on.DrawLine(c + new Vector2(-11, 0), c + new Vector2(11, 0), color, w, true);
                on.DrawLine(c + new Vector2(-9, -6), c + new Vector2(9, -6), color, w, true);
                on.DrawLine(c + new Vector2(-9, 6), c + new Vector2(9, 6), color, w, true);
                break;
            case "science":
                // Колба: горлышко, расширяющееся дно, уровень жидкости и пузырьки.
                on.DrawPolyline([c + new Vector2(-4, -11), c + new Vector2(-4, -3), c + new Vector2(-11, 10), c + new Vector2(11, 10),
                    c + new Vector2(4, -3), c + new Vector2(4, -11)], color, w, true);
                on.DrawLine(c + new Vector2(-6, -11), c + new Vector2(6, -11), color, w, true);
                on.DrawLine(c + new Vector2(-8, 4), c + new Vector2(8, 4), color, w, true);
                on.DrawArc(c + new Vector2(-2, 7), 1.4f, 0, Mathf.Tau, 12, color, w, true);
                on.DrawArc(c + new Vector2(3, 6.5f), 1.1f, 0, Mathf.Tau, 12, color, w, true);
                break;
            case "statistics":
                // Столбчатая диаграмма: ось и три столбца разной высоты.
                on.DrawPolyline([c + new Vector2(-11, -11), c + new Vector2(-11, 11), c + new Vector2(11, 11)], color, w, true);
                foreach (var (x, h) in new[] { (-6f, 8f), (0f, 15f), (6f, 11f) })
                    on.DrawRect(new Rect2(c + new Vector2(x - 1.8f, 8 - h), new Vector2(3.6f, h)), color);
                break;
            case "characters":
                // Карточка персонажа: рамка, голова с плечами слева, две строки справа.
                on.DrawPolyline([c + new Vector2(-12, -9), c + new Vector2(12, -9), c + new Vector2(12, 9), c + new Vector2(-12, 9),
                    c + new Vector2(-12, -9)], color, w, true);
                on.DrawArc(c + new Vector2(-5, -2), 3, 0, Mathf.Tau, 20, color, w, true);
                on.DrawArc(c + new Vector2(-5, 8), 6, Mathf.Pi, Mathf.Tau, 20, color, w, true);
                on.DrawLine(c + new Vector2(3, -3), c + new Vector2(9, -3), color, w, true);
                on.DrawLine(c + new Vector2(3, 2), c + new Vector2(9, 2), color, w, true);
                break;
            case "war":
                // Два скрещённых меча: клинки, гарды и навершия.
                foreach (var sign in new[] { -1f, 1f })
                {
                    on.DrawLine(c + new Vector2(-10 * sign, 10), c + new Vector2(9 * sign, -9), color, w + 0.4f, true);
                    on.DrawLine(c + new Vector2(9 * sign, -9), c + new Vector2(11 * sign, -11), color, w, true);
                    on.DrawLine(c + new Vector2(-10 * sign, 4), c + new Vector2(-4 * sign, 10), color, w + 0.4f, true);
                    on.DrawArc(c + new Vector2(-11 * sign, 11), 1.6f, 0, Mathf.Tau, 12, color, w, true);
                }
                break;
            case "intelligence":
                // Глаз: веки, радужка и зрачок.
                on.DrawArc(c + new Vector2(0, 9), 15, Mathf.Pi * 1.21f, Mathf.Pi * 1.79f, 28, color, w, true);
                on.DrawArc(c + new Vector2(0, -9), 15, Mathf.Pi * 0.21f, Mathf.Pi * 0.79f, 28, color, w, true);
                on.DrawArc(c, 4.2f, 0, Mathf.Tau, 24, color, w, true);
                on.DrawCircle(c, 1.6f, color);
                break;
            case "society":
                // Три фигуры: люди.
                foreach (var (dx, r) in new[] { (-8f, 3.2f), (8f, 3.2f), (0f, 4f) })
                {
                    var head = c + new Vector2(dx, dx == 0 ? -5 : -3);
                    on.DrawArc(head, r, 0, Mathf.Tau, 24, color, w, true);
                    on.DrawArc(head + new Vector2(0, r + 8), r + 3.5f, Mathf.Pi, Mathf.Tau, 24, color, w, true);
                }
                break;
            case "protest":
                // Рупор.
                on.DrawPolyline([c + new Vector2(-9, -3), c + new Vector2(-4, -3), c + new Vector2(6, -9), c + new Vector2(6, 9), c + new Vector2(-4, 3), c + new Vector2(-9, 3), c + new Vector2(-9, -3)], color, w, true);
                on.DrawPolyline([c + new Vector2(-6, 3), c + new Vector2(-5, 9), c + new Vector2(-2, 9), c + new Vector2(-3, 4)], color, w, true);
                on.DrawArc(c + new Vector2(6, 0), 5, -0.9f, 0.9f, 12, color, w, true);
                break;
            case "menu":
                for (var i = -1; i <= 1; i++)
                    on.DrawLine(c + new Vector2(-9, i * 6), c + new Vector2(9, i * 6), color, w + 0.3f, true);
                break;
            case "close":
                on.DrawLine(c + new Vector2(-6, -6), c + new Vector2(6, 6), color, w, true);
                on.DrawLine(c + new Vector2(6, -6), c + new Vector2(-6, 6), color, w, true);
                break;
            case "down":
                on.DrawPolyline([c + new Vector2(-5, -2.5f), c + new Vector2(0, 2.5f), c + new Vector2(5, -2.5f)], color, w, true);
                break;
            case "up":
                on.DrawPolyline([c + new Vector2(-5, 2.5f), c + new Vector2(0, -2.5f), c + new Vector2(5, 2.5f)], color, w, true);
                break;
            case "right":
                on.DrawPolyline([c + new Vector2(-2.5f, -5), c + new Vector2(2.5f, 0), c + new Vector2(-2.5f, 5)], color, w, true);
                break;
            case "left":
                on.DrawPolyline([c + new Vector2(2.5f, -5), c + new Vector2(-2.5f, 0), c + new Vector2(2.5f, 5)], color, w, true);
                break;
            case "layers":
                // Стопка листов карты.
                on.DrawPolyline([c + new Vector2(0, -10), c + new Vector2(11, -4), c + new Vector2(0, 2), c + new Vector2(-11, -4), c + new Vector2(0, -10)], color, w, true);
                on.DrawPolyline([c + new Vector2(-11, 1), c + new Vector2(0, 7), c + new Vector2(11, 1)], color, w, true);
                on.DrawPolyline([c + new Vector2(-11, 6), c + new Vector2(0, 12), c + new Vector2(11, 6)], color, w, true);
                break;
            case "news":
                // Газетный лист: рамка, снимок и строки.
                on.DrawPolyline([c + new Vector2(-11, -9), c + new Vector2(11, -9), c + new Vector2(11, 9), c + new Vector2(-11, 9), c + new Vector2(-11, -9)], color, w, true);
                on.DrawRect(new Rect2(c + new Vector2(-7, -5), new Vector2(6, 6)), color);
                on.DrawLine(c + new Vector2(2, -4), c + new Vector2(7, -4), color, w, true);
                on.DrawLine(c + new Vector2(2, 0), c + new Vector2(7, 0), color, w, true);
                on.DrawLine(c + new Vector2(-7, 5), c + new Vector2(7, 5), color, w, true);
                break;
        }
    }

    static Vector2[] Ellipse(Vector2 center, float rx, float ry)
    {
        var points = new Vector2[33];
        for (var i = 0; i <= 32; i++)
        {
            var a = Mathf.Tau * i / 32;
            points[i] = center + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry);
        }
        return points;
    }

    static Vector2[] Sector(Vector2 center, float radius, float from, float to)
    {
        var points = new List<Vector2> { center };
        const int steps = 12;
        for (var i = 0; i <= steps; i++)
        {
            var a = from + (to - from) * i / steps;
            points.Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
        }
        return points.ToArray();
    }
}

/// <summary>Значок как отдельный элемент раскладки.</summary>
public partial class GlyphIcon : Control
{
    readonly string _glyph;
    Color _color;

    public GlyphIcon(string glyph, Color color, float size = 26)
    {
        (_glyph, _color) = (glyph, color);
        CustomMinimumSize = new Vector2(size, size);
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void SetColor(Color color)
    {
        _color = color;
        QueueRedraw();
    }

    public override void _Draw() => Glyphs.Draw(this, _glyph, Size / 2, _color);
}
