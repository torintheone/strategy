using Godot;

namespace Politeconomy.Game.UI;

/// <summary>
/// Окно «Настройки»: масштаб интерфейса и полный экран, громкость, озвучка, телевыпуск окном, обучение заново.
/// Всё применяется сразу и запоминается в <see cref="GameSettings"/>.
/// </summary>
public partial class SettingsDialog : ModalDialog
{
    CheckButton _broadcast = null!;

    /// <summary>Что-то поменялось — применить к окну и звуку.</summary>
    public event Action? Changed;
    /// <summary>Переключатель «Телевыпуск окном».</summary>
    public event Action<bool>? BroadcastWindowToggled;
    /// <summary>«Пройти обучение заново».</summary>
    public event Action? TutorialRestarted;

    public void Setup()
    {
        InitDialog(600);
        Title.Text = "Настройки";
        Subtitle.Text = "Изменения применяются сразу и сохраняются для всех партий.";

        Section("Интерфейс");
        var scales = new HBoxContainer();
        scales.AddThemeConstantOverride("separation", 6);
        var group = new ButtonGroup();
        foreach (var scale in GameSettings.Scales)
        {
            var button = new Button
            {
                Text = $"{Mathf.RoundToInt(scale * 100)} %",
                ToggleMode = true,
                ButtonGroup = group,
                FocusMode = FocusModeEnum.None,
                CustomMinimumSize = new Vector2(64, 32),
                ButtonPressed = Mathf.IsEqualApprox(scale, GameSettings.UiScale),
            };
            button.Pressed += () =>
            {
                GameSettings.UiScale = scale;
                Changed?.Invoke();
            };
            scales.AddChild(button);
        }
        Row("Масштаб", scales, "Размер надписей, панелей и карты. На мониторе 4K всё и так крупнее; 100 % — как задумано.");
        var fullscreen = Toggle(GameSettings.Fullscreen, on =>
        {
            GameSettings.Fullscreen = on;
            Changed?.Invoke();
        });
        Row("Во весь экран", fullscreen, "Иначе — развёрнутое окно с рамкой.");

        Section("Звук");
        foreach (var (bus, name) in GameSettings.Buses)
        {
            var value = UiTheme.Text("", 14, UiTheme.Numbers, UiTheme.TextSecondary);
            value.CustomMinimumSize = new Vector2(52, 0);
            value.HorizontalAlignment = HorizontalAlignment.Right;
            var slider = new HSlider
            {
                MinValue = 0, MaxValue = 100, Step = 5, Value = Mathf.Round(GameSettings.Volume(bus) * 100),
                CustomMinimumSize = new Vector2(220, 24), FocusMode = FocusModeEnum.None, SizeFlagsVertical = SizeFlags.ShrinkCenter,
            };
            StyleSlider(slider);
            value.Text = $"{slider.Value:0} %";
            slider.ValueChanged += v =>
            {
                value.Text = $"{v:0} %";
                GameSettings.SetVolume(bus, (float)v / 100);
                Changed?.Invoke();
            };
            var box = new HBoxContainer();
            box.AddChild(slider);
            box.AddChild(value);
            Row(name, box);
        }
        Content.AddChild(Line("Музыка и звуки появятся в следующей версии игры; громкость уже можно настроить.", 13, UiTheme.TextMuted));

        Section("Озвучка");
        var voice = Toggle(GameSettings.Voice, on => GameSettings.Voice = on);
        voice.Disabled = true;
        Row("Читать вслух телевыпуск и доклады министров", voice);
        Content.AddChild(Line("Озвучка появится в следующей версии игры. Она будет работать без интернета — голосами, установленными в Windows.", 13, UiTheme.TextMuted));

        Section("Новости и подсказки");
        _broadcast = Toggle(GameSettings.BroadcastWindow, on => BroadcastWindowToggled?.Invoke(on));
        Row("Телевыпуск по понедельникам окном", _broadcast, "Окно ставит игру на паузу. Иначе выпуск выходит только строкой в ленте.");
        var tutorial = new Button { Text = "Пройти обучение заново", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 32) };
        tutorial.Pressed += () =>
        {
            Visible = false;
            TutorialRestarted?.Invoke();
        };
        Row("Подсказки первых шагов", tutorial);

        AddButton("Готово", true, () => Visible = false);
    }

    public void Open()
    {
        _broadcast.SetPressedNoSignal(GameSettings.BroadcastWindow);
        Visible = true;
    }

    void Section(string title)
    {
        if (Content.GetChildCount() > 0)
            Content.AddChild(new Control { CustomMinimumSize = new Vector2(0, 8) });
        Content.AddChild(UiTheme.Text(title.ToUpperInvariant(), 11, UiTheme.SemiBold, UiTheme.TextMuted));
    }

    void Row(string caption, Control control, string? tooltip = null)
    {
        var row = new HBoxContainer { TooltipText = tooltip ?? "", MouseFilter = MouseFilterEnum.Pass };
        row.AddThemeConstantOverride("separation", 12);
        var label = Line(caption, 15, UiTheme.TextPrimary);
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        label.VerticalAlignment = VerticalAlignment.Center;
        label.MouseFilter = MouseFilterEnum.Pass;
        label.TooltipText = tooltip ?? "";
        row.AddChild(label);
        control.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(control);
        Content.AddChild(row);
    }

    static CheckButton Toggle(bool on, Action<bool> toggled)
    {
        var check = new CheckButton { ButtonPressed = on, FocusMode = FocusModeEnum.None };
        check.Toggled += value => toggled(value);
        return check;
    }

    static void StyleSlider(HSlider slider)
    {
        var track = UiTheme.Box(new Color(1, 1, 1, 0.12f), null, 3, 0, 0);
        track.ContentMarginTop = track.ContentMarginBottom = 3;
        var filled = UiTheme.Box(UiTheme.Accent, null, 3, 0, 0);
        filled.ContentMarginTop = filled.ContentMarginBottom = 3;
        slider.AddThemeStyleboxOverride("slider", track);
        slider.AddThemeStyleboxOverride("grabber_area", filled);
        slider.AddThemeStyleboxOverride("grabber_area_highlight", filled);
    }
}
