using Godot;

namespace Politeconomy.Game.UI;

/// <summary>
/// Карточка поверх карты: непрозрачный фон, скруглённые углы и мягкая тень.
/// Содержимое кладётся в <see cref="Body"/> — там уже есть отступы.
/// </summary>
public partial class CardPanel : PanelContainer
{
    public MarginContainer Body { get; private set; } = null!;

    protected void InitCard(int radius = 18, int padH = 16, int padV = 14)
    {
        AddThemeStyleboxOverride("panel", UiTheme.Card(radius));
        Body = new MarginContainer { Name = "Body", MouseFilter = MouseFilterEnum.Ignore };
        Body.AddThemeConstantOverride("margin_left", padH);
        Body.AddThemeConstantOverride("margin_right", padH);
        Body.AddThemeConstantOverride("margin_top", padV);
        Body.AddThemeConstantOverride("margin_bottom", padV);
        AddChild(Body);
    }

    Tween? _appear;

    /// <summary>
    /// Плавное появление: панель проявляется и чуть «вырастает» из точки <paramref name="pivot"/>
    /// (доли размера: (1, 0) — правый верхний угол). Раскладку это не трогает.
    /// </summary>
    protected void AnimateIn(Vector2 pivot, float seconds = 0.22f, float fromScale = 0.97f)
    {
        _appear?.Kill();
        PivotOffset = Size * pivot;
        Modulate = new Color(1, 1, 1, 0);
        Scale = new Vector2(fromScale, fromScale);
        _appear = CreateTween().SetParallel().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        _appear.TweenProperty(this, "modulate:a", 1f, seconds);
        _appear.TweenProperty(this, "scale", Vector2.One, seconds);
    }
}
