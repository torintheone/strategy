namespace Politeconomy.Sim.Geo;

/// <summary>
/// Общие рёбра регионов карты. Соседние регионы делят вершины точно (карта собрана из одной топологии), поэтому ребро,
/// которое встречается у двух регионов, — их общая граница, а ребро одного региона — берег. Из этого по текущим владельцам
/// заново собираются границы стран и линии между регионами одной страны, когда регион переходит к другой стране (D-243).
/// </summary>
public sealed class MapTopology
{
    readonly record struct Edge(float Ax, float Ay, float Bx, float By, int Left, int Right);

    readonly IReadOnlyList<MapRegion> _regions;
    readonly List<Edge> _edges = [];

    MapTopology(IReadOnlyList<MapRegion> regions) => _regions = regions;

    /// <summary>Сколько общих рёбер между двумя регионами нашлось на карте.</summary>
    public int SharedEdges => _edges.Count;

    public static MapTopology Build(WorldMap map)
    {
        var topology = new MapTopology(map.Regions);
        var open = new Dictionary<(long, long), (float, float, float, float, int)>();
        for (var r = 0; r < map.Regions.Count; r++)
            foreach (var polygon in map.Regions[r].Polygons)
                for (var k = 0; k < polygon.RingCount; k++)
                {
                    var ring = polygon.Ring(k);
                    var n = ring.Length / 2;
                    for (var i = 0; i < n; i++)
                    {
                        var j = (i + 1) % n;
                        float ax = ring[i * 2], ay = ring[i * 2 + 1], bx = ring[j * 2], by = ring[j * 2 + 1];
                        var a = Key(ax, ay);
                        var b = Key(bx, by);
                        if (a == b)
                            continue;
                        var key = a < b ? (a, b) : (b, a);
                        if (open.Remove(key, out var other))
                        {
                            if (other.Item5 != r)
                                topology._edges.Add(new Edge(other.Item1, other.Item2, other.Item3, other.Item4, other.Item5, r));
                        }
                        else
                            open[key] = (ax, ay, bx, by, r);
                    }
                }
        return topology;
    }

    /// <summary>
    /// Границы стран и границы регионов внутри стран при владельцах <paramref name="ownerOf"/> (регион → страна;
    /// у нейтральных территорий — null, они отделены от всех). Линии — цепочки рёбер, как линии в данных карты.
    /// </summary>
    public (List<float[]> Borders, List<float[]> Internal) Lines(Func<MapRegion, string?> ownerOf)
    {
        var owners = _regions.Select(r => ownerOf(r) ?? "\u0000" + r.Id).ToArray();
        var borders = new List<Edge>();
        var inner = new List<Edge>();
        foreach (var e in _edges)
            (string.Equals(owners[e.Left], owners[e.Right], StringComparison.Ordinal) ? inner : borders).Add(e);
        return (Chain(borders), Chain(inner));
    }

    static long Key(float x, float y) => ((long)BitConverter.SingleToInt32Bits(x) << 32) | (uint)BitConverter.SingleToInt32Bits(y);

    /// <summary>Склеивает рёбра в ломаные: от концов и развилок, затем оставшиеся замкнутые кольца.</summary>
    static List<float[]> Chain(List<Edge> edges)
    {
        var at = new Dictionary<long, List<int>>();
        void Add(long v, int e)
        {
            if (!at.TryGetValue(v, out var list))
                at[v] = list = [];
            list.Add(e);
        }
        for (var i = 0; i < edges.Count; i++)
        {
            Add(Key(edges[i].Ax, edges[i].Ay), i);
            Add(Key(edges[i].Bx, edges[i].By), i);
        }
        var used = new bool[edges.Count];
        var lines = new List<float[]>();
        var points = new List<float>();

        void Walk(int start, bool fromA)
        {
            points.Clear();
            var e = edges[start];
            var (x, y) = fromA ? (e.Ax, e.Ay) : (e.Bx, e.By);
            points.Add(x);
            points.Add(y);
            var current = start;
            while (true)
            {
                used[current] = true;
                var c = edges[current];
                var atA = Key(c.Ax, c.Ay) == Key(x, y);
                (x, y) = atA ? (c.Bx, c.By) : (c.Ax, c.Ay);
                points.Add(x);
                points.Add(y);
                var list = at[Key(x, y)];
                if (list.Count != 2)
                    break; // конец линии или развилка
                var next = list[0] == current ? list[1] : list[0];
                if (used[next])
                    break; // кольцо замкнулось
                current = next;
            }
            lines.Add(points.ToArray());
        }

        for (var i = 0; i < edges.Count; i++)
        {
            if (used[i])
                continue;
            var e = edges[i];
            if (at[Key(e.Ax, e.Ay)].Count != 2)
                Walk(i, fromA: true);
            else if (at[Key(e.Bx, e.By)].Count != 2)
                Walk(i, fromA: false);
        }
        // Ребро у развилки могло остаться: обходим заново, пока все не пройдены (кольца и хвосты от развилок).
        for (var i = 0; i < edges.Count; i++)
            if (!used[i])
                Walk(i, fromA: true);
        return lines;
    }
}
