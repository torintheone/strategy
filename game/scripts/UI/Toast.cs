using Godot;

namespace Politeconomy.Game.UI;

/// <summary>Одно уведомление: появляется, держится и тает. Щелчок убирает его и, если есть куда, открывает экран.</summary>
public partial class Toast : CardPanel
{
    public event Action? Pressed;

    public void Setup(string text, double lifetime, bool link)
    {
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        TooltipText = link ? "Щелчок — открыть экран, о котором эта новость" : "Щелчок — убрать";
        GuiInput += e =>
        {
            if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Right, Pressed: true } press)
                return;
            AcceptEvent();
            if (press.ButtonIndex == MouseButton.Left)
                Pressed?.Invoke();
            Visible = false;
            QueueFree();
        };
        InitCard(radius: 14, padH: 18, padV: 11);
        var label = UiTheme.Text(text, 15, null, UiTheme.TextPrimary);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.CustomMinimumSize = new Vector2(520, 0);
        label.MouseFilter = MouseFilterEnum.Ignore;
        Body.AddChild(label);
        AnimateIn(new Vector2(0.5f, 0), 0.25f, 0.96f);
        var fade = CreateTween();
        fade.TweenInterval(lifetime);
        fade.TweenProperty(this, "modulate:a", 0f, 0.6f);
        fade.TweenCallback(Callable.From(QueueFree));
    }
}
