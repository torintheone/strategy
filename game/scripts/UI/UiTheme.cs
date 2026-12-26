using Godot;

namespace Politeconomy.Game.UI;

/// <summary>
/// Цвета, шрифты и стили интерфейса: непрозрачные карточки поверх карты, мягкие скругления, один тёплый
/// терракотовый акцент; светлый и тёмный стиль — <see cref="UiPalette"/>. Цифры набраны моноширинными (табличными) цифрами, чтобы не дрожали при обновлении.
/// </summary>
public static class UiTheme
{
    /// <summary>Цвета выбранного стиля; меняются только вместе с перестройкой интерфейса.</summary>
    public static UiPalette Palette { get; private set; } = UiPalette.Light;

    public static Color Panel => Palette.Panel;
    public static Color PanelBorder => Palette.Line;
    public static Color Hairline => Palette.Line;
    public static Color ButtonBg => Palette.Soft;
    public static Color ButtonHover => Palette.SoftHover;
    public static Color Selected => Palette.Selected;
    public static Color OnSelected => Palette.OnSelected;
    public static Color TextPrimary => Palette.Ink;
    public static Color TextSecondary => Palette.InkSecondary;
    public static Color TextMuted => Palette.InkMuted;
    public static Color Accent => Palette.Accent;
    public static Color AccentStrong => Palette.AccentStrong;
    public static Color OnAccent => Palette.OnAccent;
    public static Color Good => Palette.Good;
    public static Color Critical => Palette.Bad;
    public static Color Info => Palette.Info;
    public static Color Track => Palette.Track;
    public static Color Dim => Palette.Dim;
    /// <summary>Подложка выбранной строки или карточки: текст на ней остаётся обычным.</summary>
    public static Color Highlight => new(Palette.Accent, 0.14f);

    /// <summary>Подложка карточек и сетка графиков: чуть темнее панели в светлом стиле, чуть светлее — в тёмном.</summary>
    public static Color Tint(float alpha) => new(Palette.Ink, alpha);

    /// <summary>
    /// Цвет из данных (партия, рубрика, событие) для текста: светлее или темнее исходного настолько, чтобы читался на панели.
    /// </summary>
    public static Color Readable(Color color)
    {
        for (var step = 0; step < 20 && Contrast(color, Panel) < 4.5f; step++)
            color = color.Lerp(TextPrimary, 0.12f);
        return color;
    }

    /// <summary>Во сколько раз один цвет светлее другого (1–21): для текста нужно не меньше 4,5, для крупного — 3.</summary>
    public static float Contrast(Color a, Color b)
    {
        var (x, y) = (a.SrgbToLinear().Luminance, b.SrgbToLinear().Luminance);
        return (Math.Max(x, y) + 0.05f) / (Math.Min(x, y) + 0.05f);
    }

    public static Font Regular { get; private set; } = null!;
    public static Font Medium { get; private set; } = null!;
    public static Font SemiBold { get; private set; } = null!;
    public static Font SerifBold { get; private set; } = null!;
    /// <summary>PT Serif обычный — текст газеты.</summary>
    public static Font Serif { get; private set; } = null!;
    /// <summary>Цифры одинаковой ширины: значения в панелях не «прыгают», когда меняются.</summary>
    public static Font Numbers { get; private set; } = null!;
    /// <summary>Подписи разделов на экранах.</summary>
    public static Font CaptionFont { get; private set; } = null!;
    /// <summary>Названия стран на карте: с лёгкой разрядкой, как в атласе.</summary>
    public static Font MapCountryFont { get; private set; } = null!;

    /// <summary>Собрать тему для стиля «light» или «dark».</summary>
    public static Theme Build(string style)
    {
        Palette = UiPalette.Of(style);
        var plex = GD.Load<FontFile>("res://assets/fonts/IBMPlexSans-Variable.ttf");
        plex.SubpixelPositioning = TextServer.SubpixelPositioning.OneQuarter;
        plex.Hinting = TextServer.Hinting.Light;
        Regular = Weight(plex, 400);
        Medium = Weight(plex, 500);
        SemiBold = Weight(plex, 600);
        CaptionFont = Weight(plex, 600, spacing: 1);
        Numbers = Weight(plex, 500, tabular: true);
        SerifBold = GD.Load<FontFile>("res://assets/fonts/PTSerif-Bold.ttf");
        MapCountryFont = new FontVariation { BaseFont = SerifBold, SpacingGlyph = 1 };
        Serif = GD.Load<FontFile>("res://assets/fonts/PTSerif-Regular.ttf");

        var t = new Theme { DefaultFont = Regular, DefaultFontSize = 15 };

        t.SetStylebox("panel", "PanelContainer", Box(Panel, PanelBorder, 12, 14, 12));
        t.SetStylebox("panel", "Panel", Box(Panel, PanelBorder, 12, 0, 0));
        t.SetColor("font_color", "Label", TextPrimary);

        t.SetStylebox("normal", "Button", Box(ButtonBg, null, 8, 11, 6));
        t.SetStylebox("hover", "Button", Box(ButtonHover, null, 8, 11, 6));
        t.SetStylebox("pressed", "Button", Box(Selected, null, 8, 11, 6));
        t.SetStylebox("hover_pressed", "Button", Box(Selected, null, 8, 11, 6));
        t.SetStylebox("disabled", "Button", Box(ButtonBg, null, 8, 11, 6));
        t.SetStylebox("focus", "Button", new StyleBoxEmpty());
        t.SetColor("font_color", "Button", TextPrimary);
        t.SetColor("font_hover_color", "Button", TextPrimary);
        t.SetColor("font_pressed_color", "Button", OnSelected);
        t.SetColor("font_hover_pressed_color", "Button", OnSelected);
        t.SetColor("font_focus_color", "Button", TextPrimary);
        t.SetColor("font_disabled_color", "Button", TextMuted);
        t.SetFontSize("font_size", "Button", 14);
        t.SetFont("font", "Button", Medium);

        var tooltip = Box(Panel, PanelBorder, 12, 16, 12);
        tooltip.ShadowColor = Palette.Shadow;
        tooltip.ShadowSize = 14;
        tooltip.ShadowOffset = new Vector2(0, 4);
        t.SetStylebox("panel", "TooltipPanel", tooltip);
        t.SetColor("font_color", "TooltipLabel", TextPrimary);
        t.SetFontSize("font_size", "TooltipLabel", 14);
        t.SetFont("font", "TooltipLabel", Regular);
        t.SetConstant("line_spacing", "TooltipLabel", 3);

        t.SetStylebox("normal", "LineEdit", Box(ButtonBg, PanelBorder, 8, 11, 6));
        t.SetStylebox("focus", "LineEdit", Box(Colors.Transparent, Accent, 8, 11, 6));
        t.SetStylebox("read_only", "LineEdit", Box(ButtonBg, null, 8, 11, 6));
        t.SetColor("font_color", "LineEdit", TextPrimary);
        t.SetColor("font_placeholder_color", "LineEdit", TextMuted);
        t.SetColor("caret_color", "LineEdit", TextPrimary);
        t.SetColor("selection_color", "LineEdit", new Color(Accent, 0.3f));

        t.SetStylebox("panel", "PopupMenu", Box(Panel, PanelBorder, 10, 8, 8));
        t.SetStylebox("hover", "PopupMenu", Box(ButtonHover, null, 6, 0, 0));
        t.SetColor("font_color", "PopupMenu", TextPrimary);
        t.SetColor("font_hover_color", "PopupMenu", TextPrimary);
        t.SetColor("font_disabled_color", "PopupMenu", TextMuted);
        t.SetColor("modulate_arrow", "OptionButton", TextPrimary);
        t.SetConstant("modulate_arrow", "OptionButton", 1);

        t.SetStylebox("separator", "HSeparator", new StyleBoxLine { Color = Hairline, Thickness = 1 });
        t.SetConstant("separation", "HSeparator", 16);
        t.SetStylebox("separator", "VSeparator", new StyleBoxLine { Color = Hairline, Thickness = 1, Vertical = true });
        t.SetConstant("separation", "VSeparator", 16);

        Sliders(t);
        Checks(t);

        t.SetStylebox("scroll", "VScrollBar", new StyleBoxEmpty { ContentMarginLeft = 4, ContentMarginRight = 0 });
        t.SetStylebox("grabber", "VScrollBar", Box(Tint(0.22f), null, 3, 2, 0));
        t.SetStylebox("grabber_highlight", "VScrollBar", Box(Tint(0.36f), null, 3, 2, 0));
        t.SetStylebox("grabber_pressed", "VScrollBar", Box(Tint(0.5f), null, 3, 2, 0));
        return t;
    }

    static FontVariation Weight(FontFile file, int weight, bool tabular = false, int spacing = 0)
    {
        var server = TextServerManager.GetPrimaryInterface();
        var font = new FontVariation
        {
            BaseFont = file,
            VariationOpentype = new Godot.Collections.Dictionary { { server.NameToTag("wght"), weight } },
        };
        if (tabular)
            font.OpentypeFeatures = new Godot.Collections.Dictionary { { server.NameToTag("tnum"), 1 } };
        if (spacing != 0)
            font.SpacingGlyph = spacing;
        return font;
    }

    public static StyleBoxFlat Box(Color bg, Color? border, int radius, float padH, float padV)
    {
        var box = new StyleBoxFlat
        {
            BgColor = bg,
            ContentMarginLeft = padH,
            ContentMarginRight = padH,
            ContentMarginTop = padV,
            ContentMarginBottom = padV,
            AntiAliasing = true,
        };
        box.SetCornerRadiusAll(radius);
        if (border is { } b)
        {
            box.BorderColor = b;
            box.SetBorderWidthAll(1);
        }
        return box;
    }

    /// <summary>Карточка поверх карты: непрозрачный фон, тонкая рамка и мягкая тень.</summary>
    public static StyleBoxFlat Card(int radius)
    {
        var box = Box(Panel, PanelBorder, radius, 0, 0);
        box.ShadowColor = Palette.Shadow;
        box.ShadowSize = 20;
        box.ShadowOffset = new Vector2(0, 6);
        return box;
    }

    /// <summary>Главная кнопка окна или карточки: акцентный фон, контрастный текст.</summary>
    public static void Primary(Button button, int radius = 12, float padH = 16, float padV = 8)
    {
        foreach (var state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" })
            button.AddThemeColorOverride(state, OnAccent);
        button.AddThemeColorOverride("font_disabled_color", TextMuted);
        button.AddThemeFontOverride("font", SemiBold);
        button.AddThemeStyleboxOverride("normal", Box(Accent, null, radius, padH, padV));
        button.AddThemeStyleboxOverride("hover", Box(AccentStrong, null, radius, padH, padV));
        button.AddThemeStyleboxOverride("pressed", Box(AccentStrong, null, radius, padH, padV));
        button.AddThemeStyleboxOverride("disabled", Box(ButtonBg, null, radius, padH, padV));
    }

    /// <summary>Строка списка с подписями внутри: выбранная подсвечивается мягко, чтобы подписи оставались читаемыми.</summary>
    public static void Row(Button button, int radius = 8, int padH = 0, int padV = 0)
    {
        // Плоская кнопка Godot не рисует фон ни в каком состоянии, поэтому прозрачность задаём сами.
        button.Flat = false;
        button.AddThemeStyleboxOverride("normal", Box(Colors.Transparent, null, radius, padH, padV));
        button.AddThemeStyleboxOverride("disabled", Box(Colors.Transparent, null, radius, padH, padV));
        button.AddThemeStyleboxOverride("hover", Box(ButtonBg, null, radius, padH, padV));
        button.AddThemeStyleboxOverride("pressed", Box(Highlight, null, radius, padH, padV));
        button.AddThemeStyleboxOverride("hover_pressed", Box(Highlight, null, radius, padH, padV));
        // Фон выбранной строки бледный, а не цвета выбранной кнопки, поэтому и буквы обычные.
        button.AddThemeColorOverride("font_pressed_color", TextPrimary);
        button.AddThemeColorOverride("font_hover_pressed_color", TextPrimary);
    }

    /// <summary>Ползунки: тонкая дорожка, пройденная часть и ручка — цветом акцента.</summary>
    static void Sliders(Theme t)
    {
        var track = Box(Track, null, 3, 0, 0);
        var filled = Box(Accent, null, 3, 0, 0);
        track.ContentMarginTop = track.ContentMarginBottom = filled.ContentMarginTop = filled.ContentMarginBottom = 3;
        t.SetStylebox("slider", "HSlider", track);
        t.SetStylebox("grabber_area", "HSlider", filled);
        t.SetStylebox("grabber_area_highlight", "HSlider", filled);
        t.SetIcon("grabber", "HSlider", Knob(Accent));
        t.SetIcon("grabber_highlight", "HSlider", Knob(Accent.Lerp(TextPrimary, 0.25f)));
        t.SetIcon("grabber_disabled", "HSlider", Knob(TextMuted));
    }

    /// <summary>Галочки и переключатели в цветах стиля: выключенное — контур, включённое — акцент.</summary>
    static void Checks(Theme t)
    {
        foreach (var type in new[] { "CheckBox", "CheckButton" })
        {
            foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
                t.SetStylebox(state, type, Box(Colors.Transparent, null, 8, 4, 4));
            foreach (var state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color" })
                t.SetColor(state, type, TextPrimary);
            t.SetConstant("h_separation", type, 10);
        }
        foreach (var (suffix, on, off) in new[] { ("", Accent, TextMuted), ("_disabled", Track.Lerp(TextMuted, 0.4f), Track) })
        {
            t.SetIcon("checked" + suffix, "CheckBox", Svg(24, 24, $"<rect x='2' y='2' width='20' height='20' rx='6' fill='{Hex(on)}'/>" +
                $"<path d='M7 12.5 L10.7 16 L17 8.5' fill='none' stroke='{Hex(OnAccent)}' stroke-width='2.4' stroke-linecap='round' stroke-linejoin='round'/>"));
            t.SetIcon("unchecked" + suffix, "CheckBox", Svg(24, 24, $"<rect x='3' y='3' width='18' height='18' rx='5' fill='none' stroke='{Hex(off)}' stroke-width='2'/>"));
            t.SetIcon("checked" + suffix, "CheckButton", Svg(46, 26, $"<rect x='1' y='1' width='44' height='24' rx='12' fill='{Hex(on)}'/><circle cx='33' cy='13' r='9' fill='{Hex(OnAccent)}'/>"));
            t.SetIcon("unchecked" + suffix, "CheckButton", Svg(46, 26, $"<rect x='2' y='2' width='42' height='22' rx='11' fill='{Hex(Track)}' stroke='{Hex(off)}' stroke-width='1.5'/>" +
                $"<circle cx='13' cy='13' r='7' fill='{Hex(off)}'/>"));
        }
    }

    static string Hex(Color color) => "#" + color.ToHtml(false);

    /// <summary>Значок из SVG; растр вдвое крупнее показа, чтобы не мылился при увеличенном интерфейсе.</summary>
    static ImageTexture Svg(int width, int height, string body)
    {
        var image = new Image();
        image.LoadSvgFromString($"<svg xmlns='http://www.w3.org/2000/svg' width='{width}' height='{height}' viewBox='0 0 {width} {height}'>{body}</svg>", 2);
        var texture = ImageTexture.CreateFromImage(image);
        texture.SetSizeOverride(new Vector2I(width, height));
        return texture;
    }

    /// <summary>Круглая ручка ползунка с каймой цвета панели.</summary>
    static ImageTexture Knob(Color color)
    {
        const int size = 18;
        var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var r = new Vector2(x + 0.5f - size / 2f, y + 0.5f - size / 2f).Length();
                var fill = Panel.Lerp(color, Mathf.Clamp(7.5f - r, 0, 1));
                image.SetPixel(x, y, new Color(fill, Mathf.Clamp(size / 2f - r, 0, 1)));
            }
        return ImageTexture.CreateFromImage(image);
    }

    public static Label Text(string text, int size = 15, Font? font = null, Color? color = null)
    {
        var label = new Label { Text = text };
        label.AddThemeFontSizeOverride("font_size", size);
        if (font != null)
            label.AddThemeFontOverride("font", font);
        if (color is { } c)
            label.AddThemeColorOverride("font_color", c);
        return label;
    }

    public static Color Hex(string hex) => Color.FromHtml(hex);
}
