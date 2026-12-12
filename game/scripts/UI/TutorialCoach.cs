using Godot;
using Politeconomy.Sim.Tutorial;

namespace Politeconomy.Game.UI;

/// <summary>
/// Подсказка обучения внизу по центру экрана: «Шаг 3 из 11», заголовок, текст и кнопки «Дальше» (на шагах, которые
/// ждут кнопки) и «Пропустить обучение». Игра не останавливается: подсказка ждёт, пока игрок сделает то, о чём она.
/// </summary>
public partial class TutorialCoach : GlassPanel
{
    Label _step = null!;
    Label _title = null!;
    Label _text = null!;
    Button _next = null!;
    string? _shown;

    public event Action? NextPressed;
    public event Action? SkipPressed;

    /// <summary>Номер показанного шага (для дымового теста).</summary>
    public string? ShownStep => _shown;

    public void Setup()
    {
        SetAnchorsPreset(LayoutPreset.CenterBottom);
        GrowHorizontal = GrowDirection.Both;
        GrowVertical = GrowDirection.Begin;
        OffsetLeft = -260;
        OffsetRight = 260;
        Place(false);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        InitGlass(radius: 14, padH: 20, padV: 16, tint: 0.94f);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 6);
        Body.AddChild(column);
        _step = UiTheme.Text("", 11, UiTheme.SemiBold, UiTheme.Accent);
        column.AddChild(_step);
        _title = UiTheme.Text("", 20, UiTheme.SerifBold);
        column.AddChild(_title);
        _text = UiTheme.Text("", 15, null, UiTheme.TextSecondary);
        _text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _text.CustomMinimumSize = new Vector2(480, 0);
        column.AddChild(_text);

        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 10);
        column.AddChild(buttons);
        var skip = new Button { Text = "Пропустить обучение", FocusMode = FocusModeEnum.None, Flat = true };
        skip.AddThemeColorOverride("font_color", UiTheme.TextMuted);
        skip.AddThemeFontSizeOverride("font_size", 13);
        skip.Pressed += () => SkipPressed?.Invoke();
        buttons.AddChild(skip);
        buttons.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _next = new Button { Text = "Дальше", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(110, 34) };
        _next.AddThemeColorOverride("font_color", UiTheme.Ocean);
        _next.AddThemeColorOverride("font_hover_color", UiTheme.Ocean);
        _next.AddThemeFontOverride("font", UiTheme.SemiBold);
        _next.AddThemeStyleboxOverride("normal", UiTheme.Box(UiTheme.Accent, null, 10, 16, 6));
        _next.AddThemeStyleboxOverride("hover", UiTheme.Box(UiTheme.AccentLight, null, 10, 16, 6));
        _next.AddThemeStyleboxOverride("pressed", UiTheme.Box(UiTheme.AccentLight, null, 10, 16, 6));
        _next.Pressed += () => NextPressed?.Invoke();
        buttons.AddChild(_next);
    }

    /// <summary>Над лентой новостей; когда открыт список новостей — над ним.</summary>
    public void Place(bool aboveNews)
    {
        OffsetBottom = aboveNews ? -66 - 560 - 10 : -70;
        OffsetTop = OffsetBottom;
    }

    /// <summary>Показать шаг (или спрятать, если обучение кончилось); появляется плавно при смене шага.</summary>
    public void Show(TutorialGuide guide, bool allowed)
    {
        var step = guide.Current;
        Visible = allowed && step != null;
        if (step == null || step.Id == _shown)
            return;
        _shown = step.Id;
        _step.Text = $"ОБУЧЕНИЕ · ШАГ {guide.Index + 1} ИЗ {guide.Steps.Count}";
        _title.Text = step.Title;
        _text.Text = step.Text;
        var last = guide.Index == guide.Steps.Count - 1;
        _next.Visible = step.Until == TutorialTriggers.Next;
        _next.Text = guide.Index == 0 ? "Начать" : last ? "Играть" : "Дальше";
        if (Visible)
            AnimateIn(new Vector2(0.5f, 1f));
    }

    public void Reset() => _shown = null;
}
