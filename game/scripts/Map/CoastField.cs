using Godot;
using Politeconomy.Sim.Geo;

namespace Politeconomy.Game.Map;

/// <summary>
/// Расстояние от каждой точки океана до берега — картинка, по которой шейдер океана рисует мягкий ореол вдоль побережья.
/// Широкая размытая линия по изрезанному берегу даёт «бахрому», а по расстоянию ореол ровный при любом масштабе (D-338).
/// </summary>
public static class CoastField
{
    /// <summary>Единиц карты в одной точке картинки.</summary>
    const float Cell = 4;
    /// <summary>Дальше этого расстояния (единиц карты) берег уже не чувствуется.</summary>
    public const float MaxDistance = 96;

    public static ImageTexture Build(WorldMap map)
    {
        var (w, h) = ((int)(map.Width / Cell), (int)(map.Height / Cell));
        var distance = new float[w * h];
        Array.Fill(distance, float.MaxValue);
        foreach (var region in map.Regions)
            foreach (var p in region.Polygons)
                for (var i = 0; i < p.Triangles.Length; i += 3)
                    FillTriangle(distance, w, h, Point(map, p, p.Triangles[i]), Point(map, p, p.Triangles[i + 1]), Point(map, p, p.Triangles[i + 2]));
        // Точное расстояние за два прохода одномерного преобразования: сначала по столбцам, потом по строкам.
        Parallel.For(0, w, x => Transform(distance, x, w, h));
        Parallel.For(0, h, y => Transform(distance, y * w, 1, w));
        var bytes = new byte[w * h];
        for (var i = 0; i < bytes.Length; i++)
            bytes[i] = (byte)(255 * Math.Min(1, MathF.Sqrt(distance[i]) * Cell / MaxDistance));
        return ImageTexture.CreateFromImage(Image.CreateFromData(w, h, false, Image.Format.L8, bytes));
    }

    static Vector2 Point(WorldMap map, MapPolygon p, int vertex) =>
        new((p.Vertices[vertex * 2] - map.MinX) / Cell - 0.5f, (p.Vertices[vertex * 2 + 1] - map.MinY) / Cell - 0.5f);

    /// <summary>Отмечает сушу: точки, центры которых внутри треугольника.</summary>
    static void FillTriangle(float[] land, int w, int h, Vector2 a, Vector2 b, Vector2 c)
    {
        var top = Math.Max(0, (int)MathF.Ceiling(Math.Min(a.Y, Math.Min(b.Y, c.Y))));
        var bottom = Math.Min(h - 1, (int)MathF.Floor(Math.Max(a.Y, Math.Max(b.Y, c.Y))));
        for (var y = top; y <= bottom; y++)
        {
            var (left, right) = (float.MaxValue, float.MinValue);
            Cross(a, b, y, ref left, ref right);
            Cross(b, c, y, ref left, ref right);
            Cross(c, a, y, ref left, ref right);
            for (var x = Math.Max(0, (int)MathF.Ceiling(left)); x <= Math.Min(w - 1, (int)MathF.Floor(right)); x++)
                land[y * w + x] = 0;
        }
    }

    static void Cross(Vector2 a, Vector2 b, float y, ref float left, ref float right)
    {
        if ((a.Y > y && b.Y > y) || (a.Y < y && b.Y < y) || a.Y == b.Y)
            return;
        var x = a.X + (y - a.Y) / (b.Y - a.Y) * (b.X - a.X);
        left = Math.Min(left, x);
        right = Math.Max(right, x);
    }

    /// <summary>Нижняя огибающая парабол (Фельценшвальб и Хуттенлохер) по одной строке или столбцу.</summary>
    static void Transform(float[] data, int start, int stride, int n)
    {
        var f = new float[n];
        for (var i = 0; i < n; i++)
            f[i] = data[start + i * stride];
        var centers = new int[n];
        var bounds = new float[n + 1];
        var k = -1;
        for (var q = 0; q < n; q++)
        {
            if (f[q] == float.MaxValue)
                continue;
            var s = float.NegativeInfinity;
            while (k >= 0)
            {
                var v = centers[k];
                s = (f[q] + (float)q * q - f[v] - (float)v * v) / (2f * (q - v));
                if (s > bounds[k])
                    break;
                k--;
                s = float.NegativeInfinity;
            }
            centers[++k] = q;
            bounds[k] = s;
            bounds[k + 1] = float.PositiveInfinity;
        }
        if (k < 0)
            return;
        for (int q = 0, j = 0; q < n; q++)
        {
            while (bounds[j + 1] < q)
                j++;
            var d = q - centers[j];
            data[start + q * stride] = d * d + f[centers[j]];
        }
    }
}
