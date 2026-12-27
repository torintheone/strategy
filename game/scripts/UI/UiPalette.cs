using Godot;

namespace Politeconomy.Game.UI;

/// <summary>
/// Цвета одного стиля интерфейса. Стилей два: светлый — как печатный атлас, тёмный — тот же атлас ночью (D-336).
/// Оба собраны из одних и тех же ролей, поэтому экраны не знают, какой стиль выбран.
/// </summary>
public sealed record UiPalette
{
    public required string Id { get; init; }
    public required Color Panel { get; init; }
    public required Color Line { get; init; }
    /// <summary>Кнопка в покое и под курсором.</summary>
    public required Color Soft { get; init; }
    public required Color SoftHover { get; init; }
    /// <summary>Выбранное: включённая кнопка, открытый раздел, — и текст на нём.</summary>
    public required Color Selected { get; init; }
    public required Color OnSelected { get; init; }
    public required Color Ink { get; init; }
    public required Color InkSecondary { get; init; }
    public required Color InkMuted { get; init; }
    public required Color Accent { get; init; }
    /// <summary>Акцент под курсором; он же — для выделенного текста.</summary>
    public required Color AccentStrong { get; init; }
    public required Color OnAccent { get; init; }
    public required Color Good { get; init; }
    public required Color Bad { get; init; }
    public required Color Info { get; init; }
    public required Color Middle { get; init; }
    /// <summary>Незаполненная часть полос и шкал.</summary>
    public required Color Track { get; init; }
    public required Color Shadow { get; init; }
    public required Color Dim { get; init; }
    /// <summary>Цвета линий на графиках сравнения; первый — страна экрана.</summary>
    public required Color[] Series { get; init; }
    /// <summary>Части целого на закрашенных полосах (из чего доход, возрасты): проверены на различимость при дальтонизме.</summary>
    public required Color[] Sources { get; init; }

    public required Color SeaCenter { get; init; }
    public required Color SeaEdge { get; init; }
    public required Color Backdrop { get; init; }
    public required Color BackdropEdge { get; init; }
    public required Color Graticule { get; init; }
    public required Color Rim { get; init; }
    public required Color CoastGlow { get; init; }
    public required Color RegionBorder { get; init; }
    public required Color Border { get; init; }
    public required Color MapInk { get; init; }
    public required Color MapInkMinor { get; init; }
    /// <summary>Ореол вокруг подписей на карте.</summary>
    public required Color MapHalo { get; init; }
    /// <summary>Подписи поверх страны игрока на политической карте.</summary>
    public required Color OnOwn { get; init; }
    public required Color OwnHalo { get; init; }
    public required Color Trade { get; init; }
    public required Color Front { get; init; }

    static Color C(string hex) => Color.FromHtml(hex);

    public static readonly UiPalette Light = new()
    {
        Id = "light",
        Panel = C("#fffdf8"), Line = C("#d5dfe1"), Soft = C("#e8f0f1"), SoftHover = C("#d6e4e6"),
        Selected = C("#17323d"), OnSelected = C("#ffffff"),
        Ink = C("#17323d"), InkSecondary = C("#38515b"), InkMuted = C("#4f646c"),
        Accent = C("#c2452a"), AccentStrong = C("#a43820"), OnAccent = C("#ffffff"),
        Good = C("#2c6e4c"), Bad = C("#b03a20"), Info = C("#2f6f86"), Middle = C("#8a6514"),
        Track = C("#c6d5da"), Shadow = C("#1732382e"), Dim = C("#17323d73"),
        Series =
        [
            C("#c2452a"), C("#2f6fa8"), C("#8a4fa0"), C("#2c7f55"), C("#a8741a"),
            C("#1f8a8a"), C("#b34a78"), C("#5b6b72"), C("#6d7d22"), C("#7a4b2c"),
        ],
        Sources = [C("#2f6fa8"), C("#a8741a"), C("#8a4fa0"), C("#2c7f55")],
        SeaCenter = C("#d3e4e8"), SeaEdge = C("#bcd4db"), Backdrop = C("#b3cdd5"), BackdropEdge = C("#a5c2cb"),
        Graticule = C("#ffffff59"), Rim = C("#6d98a466"), CoastGlow = C("#6d98a45c"),
        RegionBorder = C("#ffffff80"), Border = C("#fffffff2"),
        MapInk = C("#3c4a52"), MapInkMinor = C("#52616a"), MapHalo = C("#fffdf6bf"),
        OnOwn = C("#ffffff"), OwnHalo = C("#8a281459"),
        Trade = C("#2f6fa8"), Front = C("#e02616"),
    };

    public static readonly UiPalette Dark = new()
    {
        Id = "dark",
        Panel = C("#1a2d35"), Line = C("#34505a"), Soft = C("#25404a"), SoftHover = C("#2f4f5b"),
        Selected = C("#f1ece1"), OnSelected = C("#17282f"),
        Ink = C("#f1ece1"), InkSecondary = C("#cfd6d4"), InkMuted = C("#a5b5b8"),
        Accent = C("#ea7653"), AccentStrong = C("#f4987a"), OnAccent = C("#1f0d07"),
        Good = C("#8fd0a8"), Bad = C("#f59a80"), Info = C("#7fbdd0"), Middle = C("#dcc27a"),
        Track = C("#3a5661"), Shadow = C("#00000066"), Dim = C("#060d109e"),
        Series =
        [
            C("#ea7653"), C("#7fb8e6"), C("#c9a0dc"), C("#8fd19e"), C("#e8c06a"),
            C("#5fc7c0"), C("#e79abf"), C("#d6d6d6"), C("#b3c66f"), C("#d1a07c"),
        ],
        Sources = [C("#4f97cf"), C("#c08a28"), C("#b070cc"), C("#3fa56a")],
        SeaCenter = C("#16303a"), SeaEdge = C("#0e2129"), Backdrop = C("#0c1c23"), BackdropEdge = C("#08141a"),
        Graticule = C("#a5cddb12"), Rim = C("#5fa3b34d"), CoastGlow = C("#5fa3b340"),
        RegionBorder = C("#16282f85"), Border = C("#16282fe6"),
        MapInk = C("#dfe4e0"), MapInkMinor = C("#bcc8c8"), MapHalo = C("#142228bf"),
        OnOwn = C("#ffffff"), OwnHalo = C("#5e20108c"),
        Trade = C("#8fc3f5"), Front = C("#ff5a45"),
    };

    public static UiPalette Of(string id) => id == "dark" ? Dark : Light;
}
