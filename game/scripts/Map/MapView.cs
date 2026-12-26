using Godot;
using Politeconomy.Game.UI;
using Politeconomy.Sim.Geo;

namespace Politeconomy.Game.Map;

/// <summary>
/// Карта в мировых координатах: океан внутри контура проекции, сетка меридианов, ореол побережья,
/// заливка регионов и сглаженные линии границ. Каждый регион — отдельная сетка треугольников, цвет меняется
/// через Modulate и плавно перетекает при смене режима карты или захвате региона.
/// </summary>
public partial class MapView : Node2D
{
    const float ColorFadeSeconds = 0.35f;

    readonly Dictionary<string, MeshInstance2D> _fills = new(StringComparer.Ordinal);
    readonly Dictionary<string, (Color From, Color To, float T)> _fades = new(StringComparer.Ordinal);
    readonly List<MapLines> _lines = [];
    MapHighlight _highlight = null!;
    WorldMap _map = null!;
    MapTopology? _topology;
    MapLines _regionBorders = null!;
    MapLines _countryBorders = null!;
    string _ownersKey = "";
    ShaderMaterial _ocean = null!;
    float _borderFlash;
    Node2D _front = null!;
    readonly Dictionary<string, MeshInstance2D> _frontFills = new(StringComparer.Ordinal);
    float _frontTime;

    /// <summary>Сколько регионов сейчас мерцает как зона боёв — для дымового теста.</summary>
    public int FrontRegions => _frontFills.Count;
    /// <summary>Сколько раз границы перерисовывались по новым владельцам — для дымового теста.</summary>
    public int BorderRebuilds { get; private set; }

    public void Build(WorldMap map)
    {
        _map = map;
        var outline = EqualEarth.Outline(map.Scale);
        var ocean = new MeshInstance2D { Name = "Ocean", Mesh = FanMesh(outline) };
        _ocean = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/map_ocean.gdshader") };
        _ocean.SetShaderParameter("center_color", UiTheme.Palette.SeaCenter);
        _ocean.SetShaderParameter("edge_color", UiTheme.Palette.SeaEdge);
        _ocean.SetShaderParameter("coast_color", UiTheme.Palette.CoastGlow);
        _ocean.SetShaderParameter("coast", CoastField.Build(map));
        _ocean.SetShaderParameter("max_distance", CoastField.MaxDistance);
        _ocean.SetShaderParameter("half_size", new Vector2(map.Width / 2, map.Height / 2));
        ocean.Material = _ocean;
        AddChild(ocean);

        AddLines(MapLines.Create("Graticule", EqualEarth.Graticule(map.Scale), 1f, 1f, UiTheme.Palette.Graticule));
        AddLines(MapLines.Create("Rim", [outline], 1.2f, 1f, UiTheme.Palette.Rim, rings: true));

        var land = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/map_land.gdshader") };
        land.SetShaderParameter("map_height", map.Height);
        var fills = new Node2D { Name = "Regions" };
        AddChild(fills);
        foreach (var region in map.Regions)
        {
            // Прозрачный до первой раскраски: первый цвет ставится сразу, следующие — плавным переходом.
            var fill = new MeshInstance2D { Mesh = FillMesh(region), Name = region.Id, Material = land, Modulate = new Color(1, 1, 1, 0) };
            fills.AddChild(fill);
            _fills[region.Id] = fill;
        }

        // Границы регионов проявляются при приближении; поверх — побережье и границы стран.
        // Зона боёв — красное мерцание поверх заливки, под границами.
        _front = new Node2D { Name = "Front" };
        AddChild(_front);

        _regionBorders = MapLines.Create("RegionBorders", map.InternalLines, 0.8f, 0.9f, UiTheme.Palette.RegionBorder, fadeFrom: 0.3f, fadeTo: 0.75f);
        AddLines(_regionBorders);
        AddLines(MapLines.Create("Coast", map.CoastLines, 1.1f, 0.9f, UiTheme.Palette.Border));
        _countryBorders = MapLines.Create("CountryBorders", map.BorderLines, 1.5f, 1f, UiTheme.Palette.Border);
        AddLines(_countryBorders);

        _highlight = new MapHighlight { Name = "Highlight" };
        AddChild(_highlight);
        _highlight.Setup(id => _fills.TryGetValue(id, out var f) ? f.Mesh : null);
        _highlight.ZIndex = 1;
    }

    void AddLines(MapLines layer)
    {
        AddChild(layer);
        _lines.Add(layer);
    }

    /// <summary>Новый цвет региона: плавный переход за доли секунды или сразу.</summary>
    public void SetColor(string regionId, Color color, bool animate = true)
    {
        if (!_fills.TryGetValue(regionId, out var fill))
            return;
        if (!animate || fill.Modulate.A == 0)
        {
            _fades.Remove(regionId);
            fill.Modulate = color;
            return;
        }
        _fades[regionId] = (fill.Modulate, color, 0);
    }

    /// <summary>
    /// Границы по текущим владельцам: если регион перешёл к другой стране по договору, граница стран и линии регионов
    /// собираются заново из общих рёбер регионов (D-169, D-243), новая граница на миг подсвечивается.
    /// </summary>
    public void SetOwners(Func<MapRegion, string?> ownerOf, bool animate = true)
    {
        var key = string.Join(";", _map.Regions.Where(r => r.Country != null && ownerOf(r) != r.Country).Select(r => r.Id + ">" + ownerOf(r)));
        if (key == _ownersKey)
            return;
        _ownersKey = key;
        _topology ??= MapTopology.Build(_map);
        var (borders, inner) = _topology.Lines(ownerOf);
        _countryBorders.Mesh = LineMesh.Build(borders);
        _regionBorders.Mesh = LineMesh.Build(inner);
        _borderFlash = animate ? 1 : 0;
        if (!animate)
        {
            _countryBorders.SetColor(UiTheme.Palette.Border);
            _countryBorders.SetWidth(1.5f);
        }
        BorderRebuilds++;
    }

    /// <summary>Регионы, где идут бои: мерцают красным.</summary>
    public void SetFront(IReadOnlySet<string> regions)
    {
        foreach (var id in _frontFills.Keys.Where(id => !regions.Contains(id)).ToList())
        {
            _frontFills[id].QueueFree();
            _frontFills.Remove(id);
        }
        foreach (var id in regions)
            if (!_frontFills.ContainsKey(id) && _fills.TryGetValue(id, out var fill))
            {
                var flicker = new MeshInstance2D { Mesh = fill.Mesh, Name = id, Modulate = new Color(FrontColor, 0) };
                _front.AddChild(flicker);
                _frontFills[id] = flicker;
            }
    }

    static Color FrontColor => UiTheme.Palette.Front;

    public void SetZoom(float zoom)
    {
        foreach (var layer in _lines)
            layer.SetZoom(zoom);
        _ocean.SetShaderParameter("zoom", zoom);
        _highlight.SetZoom(zoom);
    }

    public void SetHighlight(MapRegion? hoveredRegion, MapCountry? hoveredCountry, MapRegion? selectedRegion, MapCountry? selectedCountry) =>
        _highlight.Set(hoveredRegion, hoveredCountry, selectedRegion, selectedCountry);

    public override void _Process(double delta)
    {
        if (_frontFills.Count > 0)
        {
            // Неровное мерцание: два синуса разной частоты, у каждого региона свой сдвиг.
            _frontTime += (float)delta;
            var i = 0;
            foreach (var flicker in _frontFills.Values)
            {
                var phase = i++ * 1.7f;
                var wave = 0.5f + 0.35f * Mathf.Sin(_frontTime * 3.1f + phase) + 0.15f * Mathf.Sin(_frontTime * 7.3f + phase * 2);
                flicker.Modulate = new Color(FrontColor, 0.12f + 0.26f * wave);
            }
        }
        if (_borderFlash > 0)
        {
            _borderFlash = Mathf.Max(0, _borderFlash - (float)delta / 1.5f);
            _countryBorders.SetColor(UiTheme.Palette.Border.Lerp(UiTheme.AccentStrong, _borderFlash * _borderFlash));
            _countryBorders.SetWidth(1.5f + 1.5f * _borderFlash);
        }
        if (_fades.Count == 0)
            return;
        foreach (var id in _fades.Keys.ToList())
        {
            var (from, to, t) = _fades[id];
            t = Mathf.Min(1, t + (float)delta / ColorFadeSeconds);
            var eased = 1 - (1 - t) * (1 - t) * (1 - t);
            _fills[id].Modulate = from.Lerp(to, eased);
            if (t >= 1)
                _fades.Remove(id);
            else
                _fades[id] = (from, to, t);
        }
    }

    static ArrayMesh FillMesh(MapRegion region)
    {
        var vertexCount = region.Polygons.Sum(p => p.Vertices.Length / 2);
        var indexCount = region.Polygons.Sum(p => p.Triangles.Length);
        var vertices = new Vector2[vertexCount];
        var indices = new int[indexCount];
        int v = 0, k = 0;
        foreach (var p in region.Polygons)
        {
            var offset = v;
            for (var i = 0; i < p.Vertices.Length; i += 2)
                vertices[v++] = new Vector2(p.Vertices[i], p.Vertices[i + 1]);
            foreach (var t in p.Triangles)
                indices[k++] = offset + t;
        }
        return BuildMesh(vertices, indices);
    }

    /// <summary>Выпуклый контур проекции — веером треугольников от центра.</summary>
    static ArrayMesh FanMesh(float[] ring)
    {
        var n = ring.Length / 2;
        var vertices = new Vector2[n + 1];
        vertices[0] = Vector2.Zero;
        for (var i = 0; i < n; i++)
            vertices[i + 1] = new Vector2(ring[i * 2], ring[i * 2 + 1]);
        var indices = new List<int>();
        for (var i = 1; i <= n; i++)
        {
            indices.Add(0);
            indices.Add(i);
            indices.Add(i % n + 1);
        }
        return BuildMesh(vertices, indices.ToArray());
    }

    static ArrayMesh BuildMesh(Vector2[] vertices, int[] indices)
    {
        var colors = new Color[vertices.Length];
        Array.Fill(colors, Colors.White);
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
