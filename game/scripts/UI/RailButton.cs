using Godot;

namespace Politeconomy.Game.UI;

/// <summary>Круглая кнопка экрана в левой колонке: значок рисуется линиями, подпись — во всплывающей подсказке.</summary>
public partial class RailButton : Button
{
    public string Glyph { get; set; } = "";

    public RailButton()
    {
        CustomMinimumSize = new Vector2(44, 44);
        FocusMode = FocusModeEnum.None;
        ToggleMode = true;
    }

    public override void _Draw()
    {
        var color = ButtonPressed ? UiTheme.Accent : IsHovered() ? UiTheme.TextPrimary : UiTheme.TextSecondary;
        var c = Size / 2;
        const float w = 1.6f;
        switch (Glyph)
        {
            case "government":
                // Здание с колоннами: крыша, три колонны, основание.
                DrawPolyline([c + new Vector2(-11, -4), c + new Vector2(0, -11), c + new Vector2(11, -4), c + new Vector2(-11, -4)], color, w, true);
                for (var i = -1; i <= 1; i++)
                    DrawLine(c + new Vector2(i * 7, -1), c + new Vector2(i * 7, 8), color, w + 0.6f, true);
                DrawLine(c + new Vector2(-12, 11), c + new Vector2(12, 11), color, w, true);
                break;
            case "ministries":
                // Портфель: корпус, ручка, полоса с застёжкой.
                DrawPolyline([c + new Vector2(-11, -5), c + new Vector2(11, -5), c + new Vector2(11, 10), c + new Vector2(-11, 10),
                    c + new Vector2(-11, -5)], color, w, true);
                DrawPolyline([c + new Vector2(-4, -5), c + new Vector2(-4, -9), c + new Vector2(4, -9), c + new Vector2(4, -5)], color, w, true);
                DrawLine(c + new Vector2(-11, 1), c + new Vector2(11, 1), color, w, true);
                DrawRect(new Rect2(c + new Vector2(-2.5f, -0.5f), new Vector2(5, 4)), color);
                break;
            case "politics":
                // Урна для голосования: ящик с прорезью и бюллетень над ней.
                DrawPolyline([c + new Vector2(-11, -2), c + new Vector2(11, -2), c + new Vector2(11, 11), c + new Vector2(-11, 11),
                    c + new Vector2(-11, -2)], color, w, true);
                DrawLine(c + new Vector2(-5, 3), c + new Vector2(5, 3), color, w + 0.6f, true);
                DrawPolyline([c + new Vector2(-4, 1), c + new Vector2(-4, -11), c + new Vector2(4, -11), c + new Vector2(4, 1)], color, w, true);
                DrawLine(c + new Vector2(-1.5f, -7), c + new Vector2(1.5f, -4), color, w, true);
                DrawLine(c + new Vector2(1.5f, -4), c + new Vector2(3, -8), color, w, true);
                break;
            case "laws":
                // Документ с загнутым углом и строками.
                DrawPolyline([c + new Vector2(-8, -11), c + new Vector2(4, -11), c + new Vector2(9, -6), c + new Vector2(9, 11),
                    c + new Vector2(-8, 11), c + new Vector2(-8, -11)], color, w, true);
                DrawPolyline([c + new Vector2(4, -11), c + new Vector2(4, -6), c + new Vector2(9, -6)], color, w, true);
                for (var i = 0; i < 3; i++)
                    DrawLine(c + new Vector2(-4, -2 + i * 5), c + new Vector2(5, -2 + i * 5), color, w, true);
                break;
            case "budget":
                // Круговая диаграмма с выделенным сектором.
                DrawArc(c + new Vector2(-1, 1), 10, 0, Mathf.Tau, 40, color, w, true);
                DrawLine(c + new Vector2(-1, 1), c + new Vector2(-1, -9), color, w, true);
                DrawLine(c + new Vector2(-1, 1), c + new Vector2(8, 5), color, w, true);
                DrawColoredPolygon(Sector(c + new Vector2(2, -2), 9, -Mathf.Pi / 2, 0.36f), color);
                break;
            case "diplomacy":
                // Глобус: круг, меридиан-эллипс и две параллели.
                DrawArc(c, 11, 0, Mathf.Tau, 40, color, w, true);
                DrawPolyline(Ellipse(c, 5, 11), color, w, true);
                DrawLine(c + new Vector2(-11, 0), c + new Vector2(11, 0), color, w, true);
                DrawLine(c + new Vector2(-9, -6), c + new Vector2(9, -6), color, w, true);
                DrawLine(c + new Vector2(-9, 6), c + new Vector2(9, 6), color, w, true);
                break;
            case "science":
                // Колба: горлышко, расширяющееся дно, уровень жидкости и пузырьки.
                DrawPolyline([c + new Vector2(-4, -11), c + new Vector2(-4, -3), c + new Vector2(-11, 10), c + new Vector2(11, 10),
                    c + new Vector2(4, -3), c + new Vector2(4, -11)], color, w, true);
                DrawLine(c + new Vector2(-6, -11), c + new Vector2(6, -11), color, w, true);
                DrawLine(c + new Vector2(-8, 4), c + new Vector2(8, 4), color, w, true);
                DrawArc(c + new Vector2(-2, 7), 1.4f, 0, Mathf.Tau, 12, color, w, true);
                DrawArc(c + new Vector2(3, 6.5f), 1.1f, 0, Mathf.Tau, 12, color, w, true);
                break;
            case "statistics":
                // Столбчатая диаграмма: ось и три столбца разной высоты.
                DrawPolyline([c + new Vector2(-11, -11), c + new Vector2(-11, 11), c + new Vector2(11, 11)], color, w, true);
                foreach (var (x, h) in new[] { (-6f, 8f), (0f, 15f), (6f, 11f) })
                    DrawRect(new Rect2(c + new Vector2(x - 1.8f, 8 - h), new Vector2(3.6f, h)), color);
                break;
            case "characters":
                // Карточка персонажа: рамка, голова с плечами слева, две строки справа.
                DrawPolyline([c + new Vector2(-12, -9), c + new Vector2(12, -9), c + new Vector2(12, 9), c + new Vector2(-12, 9),
                    c + new Vector2(-12, -9)], color, w, true);
                DrawArc(c + new Vector2(-5, -2), 3, 0, Mathf.Tau, 20, color, w, true);
                DrawArc(c + new Vector2(-5, 8), 6, Mathf.Pi, Mathf.Tau, 20, color, w, true);
                DrawLine(c + new Vector2(3, -3), c + new Vector2(9, -3), color, w, true);
                DrawLine(c + new Vector2(3, 2), c + new Vector2(9, 2), color, w, true);
                break;
            case "war":
                // Два скрещённых меча: клинки, гарды и навершия.
                foreach (var sign in new[] { -1f, 1f })
                {
                    DrawLine(c + new Vector2(-10 * sign, 10), c + new Vector2(9 * sign, -9), color, w + 0.4f, true);
                    DrawLine(c + new Vector2(9 * sign, -9), c + new Vector2(11 * sign, -11), color, w, true);
                    DrawLine(c + new Vector2(-10 * sign, 4), c + new Vector2(-4 * sign, 10), color, w + 0.4f, true);
                    DrawArc(c + new Vector2(-11 * sign, 11), 1.6f, 0, Mathf.Tau, 12, color, w, true);
                }
                break;
            case "intelligence":
                // Глаз: веки, радужка и зрачок.
                DrawArc(c + new Vector2(0, 9), 15, Mathf.Pi * 1.21f, Mathf.Pi * 1.79f, 28, color, w, true);
                DrawArc(c + new Vector2(0, -9), 15, Mathf.Pi * 0.21f, Mathf.Pi * 0.79f, 28, color, w, true);
                DrawArc(c, 4.2f, 0, Mathf.Tau, 24, color, w, true);
                DrawCircle(c, 1.6f, color);
                break;
            case "society":
                // Три фигуры: люди.
                foreach (var (dx, r) in new[] { (-8f, 3.2f), (8f, 3.2f), (0f, 4f) })
                {
                    var head = c + new Vector2(dx, dx == 0 ? -5 : -3);
                    DrawArc(head, r, 0, Mathf.Tau, 24, color, w, true);
                    DrawArc(head + new Vector2(0, r + 8), r + 3.5f, Mathf.Pi, Mathf.Tau, 24, color, w, true);
                }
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

    public override void _Notification(int what)
    {
        if (what is (int)NotificationMouseEnter or (int)NotificationMouseExit)
            QueueRedraw();
    }
}
