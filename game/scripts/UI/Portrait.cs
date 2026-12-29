using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Portraits;

namespace Politeconomy.Game.UI;

/// <summary>
/// Портрет персонажа (MODEL.md, «Портреты»): картинка из game/assets/portraits, подобранная по стране, роли, полу и возрасту
/// (<see cref="PortraitModel.Pick"/>). Если картинки нет — силуэт по пояс на мягком фоне: женский с длинными волосами,
/// у людей старше 60 — седина, цвет фона слегка разный у разных людей.
/// </summary>
public partial class Portrait : Control
{
    const string Folder = "res://assets/portraits/";

    /// <summary>Список портретов; задаёт Main после загрузки данных. Без него — только силуэты.</summary>
    public static PortraitsFile? Data { get; set; }

    static readonly Dictionary<string, Texture2D?> Cache = new(StringComparer.Ordinal);

    bool _female;
    int _age = 50;
    int _seed;
    Texture2D? _texture;

    /// <summary>Id показанной картинки; null — силуэт (для дымового теста).</summary>
    public string? PictureId { get; private set; }

    public Portrait()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ClipContents = true;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
    }

    /// <summary>Силуэт без картинки.</summary>
    public void Show(bool female, int age, int seed) => Show(null, PortraitRoles.Politician, female, age, seed);

    /// <summary>Портрет человека из страны <paramref name="country"/>; роль — <see cref="PortraitRoles"/>.</summary>
    public void Show(string? country, string role, bool female, int age, int seed)
    {
        (_female, _age, _seed) = (female, age, seed);
        PictureId = country != null && Data != null ? PortraitModel.Pick(Data, country, role, female, age, seed) : null;
        _texture = PictureId != null ? Load(PictureId) : null;
        if (_texture == null)
            PictureId = null;
        QueueRedraw();
    }

    /// <summary>Член правительства (или кандидат): роль — по строю страны и посту (null — глава страны).</summary>
    public void Show(string country, PoliticalSystem system, string? post, CharacterSnapshot person) =>
        Show(country, PortraitModel.Role(system, post), person.Female, person.Age, person.Id);

    /// <summary>Человек из страны <paramref name="country"/>: пост (и роль портрета) ищется в правительстве по снимку.</summary>
    public void Show(WorldSnapshot snapshot, string country, CharacterSnapshot person)
    {
        var c = snapshot.Countries.GetValueOrDefault(country);
        var post = "";
        if (c?.Government is { } g)
            post = g.Leader.Id == person.Id ? null : g.Ministers.FirstOrDefault(m => m.Person.Id == person.Id)?.Post ?? "";
        Show(country, c?.System ?? PoliticalSystem.ParliamentaryRepublic, post, person);
    }

    static Texture2D? Load(string id)
    {
        if (Cache.TryGetValue(id, out var cached))
            return cached;
        var path = Folder + id + ".webp";
        var texture = ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
        Cache[id] = texture;
        return texture;
    }

    public override void _Draw()
    {
        var s = Size;
        if (_texture != null)
        {
            // Заполнить рамку, сохранив пропорции: лишнее срезается по краям и снизу (лицо — в верхней части).
            var t = _texture.GetSize();
            var scale = Mathf.Max(s.X / t.X, s.Y / t.Y);
            var src = new Vector2(s.X / scale, s.Y / scale);
            var region = new Rect2((t.X - src.X) / 2, Mathf.Min((t.Y - src.Y) * 0.3f, t.Y - src.Y), src);
            // Скруглённые углы — как у карточек вокруг; тонкая линия сглаживает край.
            var points = Rounded(s, Mathf.Min(s.X, s.Y) * 0.12f);
            DrawPolygon(points, [Colors.White], points.Select(p => (region.Position + p / scale) / t).ToArray(), _texture);
            DrawPolyline([.. points, points[0]], new Color(0, 0, 0, 0.35f), 1, true);
            return;
        }
        var hue = 0.55f + (_seed * 0.6180339f % 1) * 0.12f;
        var top = Color.FromHsv(hue, 0.28f, 0.30f);
        var bottom = Color.FromHsv(hue, 0.32f, 0.17f);
        DrawPolygon([Vector2.Zero, new Vector2(s.X, 0), s, new Vector2(0, s.Y)], [top, top, bottom, bottom]);

        var body = new Color(0.07f, 0.085f, 0.11f);
        var hair = _age >= 60 ? new Color(0.36f, 0.38f, 0.41f) : new Color(0.04f, 0.05f, 0.07f);
        var cx = s.X / 2;
        var headR = s.X * 0.17f;
        var headY = s.Y * 0.40f;
        if (_female)
        {
            // Волосы ниже плеч позади головы.
            DrawColoredPolygon(Ellipse(new Vector2(cx, headY + headR * 0.5f), headR * 1.35f, headR * 1.9f), hair);
        }
        // Плечи и торс.
        DrawColoredPolygon(Ellipse(new Vector2(cx, s.Y * 1.02f), s.X * 0.42f, s.Y * 0.36f), body);
        DrawRect(new Rect2(cx - headR * 0.45f, headY + headR * 0.6f, headR * 0.9f, headR * 1.2f), body);
        // Голова.
        DrawCircle(new Vector2(cx, headY), headR, body);
        // Короткая стрижка: шапка волос на макушке (у пожилых — седая).
        if (!_female)
            DrawColoredPolygon(Cap(new Vector2(cx, headY), headR), hair);
        // Тонкая рамка.
        DrawRect(new Rect2(Vector2.Zero, s), new Color(1, 1, 1, 0.08f), false, 1);
    }

    /// <summary>Прямоугольник со скруглёнными углами.</summary>
    static Vector2[] Rounded(Vector2 size, float r)
    {
        var points = new List<Vector2>();
        Vector2[] centers = [new(size.X - r, r), new(size.X - r, size.Y - r), new(r, size.Y - r), new(r, r)];
        for (var c = 0; c < 4; c++)
            for (var i = 0; i <= 6; i++)
            {
                var a = Mathf.Pi / 2 * (c - 1 + i / 6f);
                points.Add(centers[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
        return points.ToArray();
    }

    /// <summary>Верхняя часть головы — сегмент круга чуть выше середины.</summary>
    static Vector2[] Cap(Vector2 center, float r)
    {
        var points = new List<Vector2>();
        for (var i = 0; i <= 16; i++)
        {
            var a = Mathf.Pi * (1.08f + 0.84f * i / 16);
            points.Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (r + 0.6f));
        }
        return points.ToArray();
    }

    static Vector2[] Ellipse(Vector2 center, float rx, float ry)
    {
        var points = new Vector2[32];
        for (var i = 0; i < points.Length; i++)
        {
            var a = Mathf.Tau * i / points.Length;
            points[i] = center + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry);
        }
        return points;
    }
}
