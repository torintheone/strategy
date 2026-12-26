using Godot;
using Politeconomy.Sim.Tutorial;

namespace Politeconomy.Game.UI;

/// <summary>
/// Подсказка обучения внизу по центру экрана: «Шаг 3 из 11», заголовок, текст и кнопки «Дальше» (на шагах, которые
/// ждут кнопки) и «Пропустить обучение». Игра не останавливается: подсказка ждёт, пока игрок сделает то, о чём она.
/// </summary>
public partial class TutorialCoach : CardPanel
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
        (OffsetTop, OffsetBottom) = (-Hud.Bottom, -Hud.Bottom);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        InitCard(radius: 18, padH: 20, padV: 16);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 6);
        Body.AddChild(column);
        _step = UiTheme.Text("", 15, null, UiTheme.TextMuted);
        column.AddChild(_step);
        _title = UiTheme.Text("", 24, UiTheme.SerifBold);
        column.AddChild(_title);
        _text = UiTheme.Text("", 16, null, UiTheme.TextSecondary);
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
        UiTheme.Primary(_next, 12, 16, 6);
        _next.Pressed += () => NextPressed?.Invoke();
        buttons.AddChild(_next);
    }

    /// <summary>Показать шаг (или спрятать, если обучение кончилось); появляется плавно при смене шага.</summary>
    public void Show(TutorialGuide guide, bool allowed)
    {
        var step = guide.Current;
        Visible = allowed && step != null;
        if (step == null || step.Id == _shown)
            return;
        _shown = step.Id;
        _step.Text = $"Обучение: шаг {guide.Index + 1} из {guide.Steps.Count}";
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
