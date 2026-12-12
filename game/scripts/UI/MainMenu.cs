using Godot;

namespace Politeconomy.Game.UI;

/// <summary>
/// Главное меню: стеклянная полоса слева поверх затемнённой карты — название игры и пункты. При запуске —
/// «Новая игра», «Настройки», «Титры», «Выход»; во время партии (Esc) сверху добавляется «Вернуться в игру».
/// Другие части добавляют свои пункты через <see cref="AddEntry"/>.
/// </summary>
public partial class MainMenu : Control
{
    VBoxContainer _entries = null!;
    Button _resume = null!;
    Label _hint = null!;
    GlassPanel _panel = null!;

    /// <summary>Меню открыто во время партии (а не при запуске).</summary>
    public bool InGame { get; private set; }

    public event Action? ResumeChosen;
    public event Action? NewGameChosen;
    public event Action? SettingsChosen;
    public event Action? CreditsChosen;
    public event Action? ExitChosen;

    public void Setup()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;

        var dim = new ColorRect { Color = new Color(0.02f, 0.03f, 0.04f, 0.5f), MouseFilter = MouseFilterEnum.Ignore };
        dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(dim);

        _panel = new MenuGlass();
        _panel.SetAnchorsPreset(LayoutPreset.LeftWide);
        _panel.OffsetLeft = 12;
        _panel.OffsetRight = 12 + 440;
        _panel.OffsetTop = 12;
        _panel.OffsetBottom = -12;
        AddChild(_panel);

        var column = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        column.AddThemeConstantOverride("separation", 0);
        _panel.Body.AddChild(column);

        var title = UiTheme.Text("Politeconomy", 48, UiTheme.SerifBold);
        column.AddChild(title);
        var subtitle = UiTheme.Text("Глобальный политико-экономический симулятор: 198 стран, экономика, законы, выборы и дипломатия.", 15, null, UiTheme.TextSecondary);
        subtitle.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        column.AddChild(subtitle);
        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 36) });

        _entries = new VBoxContainer();
        _entries.AddThemeConstantOverride("separation", 8);
        column.AddChild(_entries);
        _resume = AddEntry("Вернуться в игру", () => ResumeChosen?.Invoke(), primary: true);
        AddEntry("Новая игра", () => NewGameChosen?.Invoke());
        AddEntry("Настройки", () => SettingsChosen?.Invoke());
        AddEntry("Титры", () => CreditsChosen?.Invoke());
        AddEntry("Выход", () => ExitChosen?.Invoke());

        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 36) });
        _hint = UiTheme.Text("", 13, null, UiTheme.TextMuted);
        _hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        column.AddChild(_hint);
    }

    /// <summary>
    /// Пункт меню. index — место в списке (−1 — в конец); primary — золотая кнопка.
    /// Пример для сохранений: AddEntry("Загрузить", OpenLoadDialog, 2).
    /// </summary>
    public Button AddEntry(string text, Action pressed, int index = -1, bool primary = false, string? tooltip = null)
    {
        var button = new Button
        {
            Text = text,
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(0, 48),
            Alignment = HorizontalAlignment.Left,
            TooltipText = tooltip ?? "",
        };
        button.AddThemeFontSizeOverride("font_size", 18);
        button.AddThemeStyleboxOverride("normal", UiTheme.Box(UiTheme.ButtonBg, null, 10, 18, 10));
        button.AddThemeStyleboxOverride("hover", UiTheme.Box(UiTheme.ButtonHover, null, 10, 18, 10));
        button.AddThemeStyleboxOverride("pressed", UiTheme.Box(UiTheme.ButtonPressed, null, 10, 18, 10));
        if (primary)
        {
            button.AddThemeColorOverride("font_color", UiTheme.Ocean);
            button.AddThemeColorOverride("font_hover_color", UiTheme.Ocean);
            button.AddThemeFontOverride("font", UiTheme.SemiBold);
            button.AddThemeStyleboxOverride("normal", UiTheme.Box(UiTheme.Accent, null, 10, 18, 10));
            button.AddThemeStyleboxOverride("hover", UiTheme.Box(UiTheme.AccentLight, null, 10, 18, 10));
        }
        button.Pressed += pressed;
        _entries.AddChild(button);
        if (index >= 0)
            _entries.MoveChild(button, Math.Min(index, _entries.GetChildCount() - 1));
        return button;
    }

    /// <summary>Открыть меню: при запуске (inGame = false) или поверх партии.</summary>
    public void Open(bool inGame)
    {
        InGame = inGame;
        _resume.Visible = inGame;
        var version = ProjectSettings.GetSetting("application/config/version", "").AsString();
        _hint.Text = (inGame ? "Esc — вернуться в игру. Время стоит, пока открыто меню." : "Начните новую игру и выберите страну на карте.")
                     + (version.Length > 0 ? $"\nВерсия {version}" : "");
        Visible = true;
        ((MenuGlass)_panel).Appear();
    }

    /// <summary>Стеклянная полоса меню с плавным появлением слева.</summary>
    partial class MenuGlass : GlassPanel
    {
        public MenuGlass()
        {
            InitGlass(radius: 18, padH: 48, padV: 40, tint: 0.9f);
            MouseFilter = MouseFilterEnum.Stop;
        }

        public void Appear() => AnimateIn(new Vector2(0, 0.5f), 0.25f, 0.98f);
    }
}
