using Godot;

namespace Politeconomy.Game.UI;

/// <summary>Сетка главного экрана: поля от краёв и места под верхней строкой и над нижней панелью.</summary>
public static class Hud
{
    public const float Margin = 24;
    public const float Gap = 16;
    /// <summary>Высота карточек в верхней строке и внизу по углам.</summary>
    public const float CardHeight = 72;
    public const float DockHeight = 108;
    /// <summary>Отсюда начинается место под верхней строкой.</summary>
    public const float Top = Margin + CardHeight + Gap;
    /// <summary>Столько снизу занимает нижняя панель вместе с полями.</summary>
    public const float Bottom = Margin + DockHeight + Gap;
    public const float SideWidth = 360;
    public const float RightCardWidth = 500;

    /// <summary>Экран во всю ширину между верхней строкой и нижней панелью.</summary>
    public static void PlaceScreen(Control screen)
    {
        screen.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        (screen.OffsetLeft, screen.OffsetRight, screen.OffsetTop, screen.OffsetBottom) = (Margin, -Margin, Top, -Bottom);
    }

    /// <summary>
    /// Широкая панель снизу, над нижней панелью: карта остаётся видна сверху. На низком окне панель ниже,
    /// чтобы не заходить на верхнюю строку. Вызывать, когда панель уже добавлена в интерфейс.
    /// </summary>
    public static void PlaceSheet(Control sheet, float height)
    {
        sheet.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
        (sheet.OffsetLeft, sheet.OffsetRight, sheet.OffsetBottom) = (Margin, -Margin, -Bottom);
        var parent = sheet.GetParentControl();
        void Fit() => sheet.OffsetTop = -Bottom - (parent.Size.Y > 0 ? Math.Min(height, parent.Size.Y - Top - Bottom) : height);
        Fit();
        parent.Resized += Fit;
    }

    /// <summary>
    /// Прокрутка по высоте, у которой место под полосу занято всегда. Иначе подписи с переносом могут «спорить» с полосой:
    /// без неё текст помещается, с ней — нет, и Godot перекладывает экран без конца, пока не упадёт (D-356).
    /// </summary>
    public static ScrollContainer SteadyScroll(float width = 0) => new()
    {
        CustomMinimumSize = new Vector2(width, 0),
        HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        VerticalScrollMode = ScrollContainer.ScrollMode.Reserve,
    };

    /// <summary>Карточка справа под показателями; во всю высоту или по содержимому.</summary>
    public static void PlaceRight(Control card, float width = RightCardWidth, bool fullHeight = true)
    {
        card.SetAnchorsPreset(fullHeight ? Control.LayoutPreset.RightWide : Control.LayoutPreset.TopRight);
        card.GrowHorizontal = Control.GrowDirection.Begin;
        (card.OffsetLeft, card.OffsetRight, card.OffsetTop) = (-Margin - width, -Margin, Top);
        card.OffsetBottom = fullHeight ? -Bottom : Top;
    }

    /// <summary>
    /// Ширина нижней панели и угловых карточек для ширины окна: на узком окне или при крупном масштабе интерфейса они сужаются,
    /// чтобы не налезать друг на друга.
    /// </summary>
    public static (float Dock, float Left, float Right) Widths(float screen)
    {
        var dock = Math.Clamp(screen - 2 * (SideWidth + Margin + Gap), 700, 960);
        var side = (screen - dock) / 2 - Margin - Gap;
        return (dock, Math.Min(SideWidth, side), Math.Min(416, side));
    }
}
