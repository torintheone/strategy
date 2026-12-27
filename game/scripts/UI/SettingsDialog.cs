using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Text;
using Politeconomy.Sim.Voice;

namespace Politeconomy.Game.UI;

/// <summary>
/// Окно «Настройки»: стиль, масштаб интерфейса и полный экран, громкость, озвучка, когда останавливать игру, телевыпуск окном, обучение заново.
/// Всё применяется сразу и запоминается в <see cref="GameSettings"/>.
/// </summary>
public partial class SettingsDialog : ModalDialog
{
    /// <summary>Столбец, в который сейчас складываются строки настроек.</summary>
    VBoxContainer _column = null!;
    CheckButton _broadcast = null!;
    OptionButton _pause = null!;
    CurrencyPicker _currency = null!;

    /// <summary>Что-то поменялось — применить к окну и звуку.</summary>
    public event Action? Changed;
    /// <summary>Выбран стиль интерфейса: light или dark.</summary>
    public event Action<string>? StyleChosen;
    /// <summary>Выбрана валюта сумм.</summary>
    public event Action? CurrencyChosen;
    /// <summary>Переключатель «Телевыпуск окном».</summary>
    public event Action<bool>? BroadcastWindowToggled;
    /// <summary>«Пройти обучение заново».</summary>
    public event Action? TutorialRestarted;

    public void Setup(GameData data, Narrator narrator)
    {
        InitDialog(1080);
        Title.Text = "Настройки";
        Subtitle.Text = "Изменения применяются сразу и сохраняются для всех партий.";

        // Два столбца: одним списком окно не помещалось по высоте при крупном масштабе.
        var columns = Kit.Row(40);
        Content.AddChild(columns);
        var left = Kit.Column(8);
        var right = Kit.Column(8);
        columns.AddChild(left);
        columns.AddChild(right);
        _column = left;

        Section("Интерфейс");
        var styles = new HBoxContainer();
        styles.AddThemeConstantOverride("separation", 6);
        var styleGroup = new ButtonGroup();
        foreach (var (id, name) in new[] { ("light", "Светлый"), ("dark", "Тёмный") })
        {
            var button = new Button
            {
                Text = name, ToggleMode = true, ButtonGroup = styleGroup, FocusMode = FocusModeEnum.None,
                CustomMinimumSize = new Vector2(110, 32), ButtonPressed = GameSettings.Style == id,
            };
            button.Pressed += () =>
            {
                if (GameSettings.Style != id)
                    StyleChosen?.Invoke(id);
            };
            styles.AddChild(button);
        }
        Row("Стиль", styles, "Цвета карты и всех окон. Партия продолжится с того же дня.");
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
        _currency = new CurrencyPicker(data);
        _currency.Chosen += () => CurrencyChosen?.Invoke();
        Row("Валюта сумм", _currency, "В какой валюте показывать бюджет, пенсии и пособия: в валюте каждой страны или в одной для всех.");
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

        Section("Темп");
        _pause = new OptionButton { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(280, 32), FitToLongestItem = false };
        _pause.AddItem("Только на срочных событиях");
        _pause.AddItem("На всех событиях");
        _pause.AddItem("Никогда — события ждут слева вверху");
        _pause.Select(Array.IndexOf(GameSettings.EventPauseModes, GameSettings.EventPause));
        _pause.ItemSelected += index => GameSettings.EventPause = GameSettings.EventPauseModes[(int)index];
        Row("Останавливать игру", _pause,
            "Срочные — катастрофы, эпидемии, угроза дефолта, заговор, вотум недоверия. Остальные события ждут решения слева вверху, " +
            "а игра идёт; не решили в срок — сработает вариант по умолчанию. Выборы, протесты и предложения мира останавливают игру всегда.");

        Section("Новости и подсказки");
        _broadcast = Toggle(GameSettings.BroadcastWindow, on => BroadcastWindowToggled?.Invoke(on));
        Row("Телевыпуск окном", _broadcast, "Окно ставит игру на паузу. Иначе выпуск выходит строкой в ленте, а озвучка объявляет его голосом.");
        var tutorial = new Button { Text = "Пройти обучение заново", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 32) };
        tutorial.Pressed += () =>
        {
            Visible = false;
            TutorialRestarted?.Invoke();
        };
        Row("Подсказки первых шагов", tutorial);

        _column = right;
        Section("Озвучка");
        BuildVoice(narrator);

        AddButton("Готово", true, () => Visible = false);
    }

    /// <summary>Озвучка: включена ли, громкость и «Прослушать».</summary>
    void BuildVoice(Narrator narrator)
    {
        var voice = Toggle(GameSettings.Voice, on =>
        {
            GameSettings.Voice = on;
            if (!on)
                narrator.Stop();
        });
        Row("Реплики рассказчика и ведущей", voice, "Короткие фразы в главные моменты: событие, выборы, протест, телевыпуск. Музыка на это время становится тише.");
        VoiceEnabled = voice;

        var volumeValue = UiTheme.Text("", 14, UiTheme.Numbers, UiTheme.TextSecondary);
        volumeValue.CustomMinimumSize = new Vector2(52, 0);
        volumeValue.HorizontalAlignment = HorizontalAlignment.Right;
        var volume = new HSlider
        {
            MinValue = 0, MaxValue = 100, Step = 5, Value = Mathf.Round(GameSettings.VoiceVolume * 100),
            CustomMinimumSize = new Vector2(220, 24), FocusMode = FocusModeEnum.None, SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        volumeValue.Text = $"{volume.Value:0} %";
        volume.ValueChanged += v =>
        {
            volumeValue.Text = $"{v:0} %";
            GameSettings.VoiceVolume = (float)v / 100;
            narrator.SetVolume(GameSettings.VoiceVolume);
        };
        var volumeBox = new HBoxContainer();
        volumeBox.AddChild(volume);
        volumeBox.AddChild(volumeValue);
        Row("Громкость голоса", volumeBox, "Поверх общей громкости.");

        var listen = new Button { Text = "Прослушать", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 32) };
        listen.Pressed += () => narrator.SayLine(this, VoiceLines.TakePower, force: true);
        Row("Проверить голос", listen);
        _column.AddChild(Line("Голоса созданы искусственным интеллектом.", 15, UiTheme.TextMuted));
    }

    /// <summary>Переключатель озвучки — для дымового теста.</summary>
    public CheckButton VoiceEnabled { get; private set; } = null!;

    public void Open()
    {
        _broadcast.SetPressedNoSignal(GameSettings.BroadcastWindow);
        _pause.Select(Array.IndexOf(GameSettings.EventPauseModes, GameSettings.EventPause));
        VoiceEnabled.SetPressedNoSignal(GameSettings.Voice);
        _currency.Sync();
        Visible = true;
    }

    void Section(string title)
    {
        if (_column.GetChildCount() > 0)
            _column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 10) });
        _column.AddChild(Kit.Heading(title));
    }

    void Row(string caption, Control control, string? tooltip = null)
    {
        var row = new HBoxContainer { TooltipText = tooltip ?? "", MouseFilter = MouseFilterEnum.Pass };
        row.AddThemeConstantOverride("separation", 12);
        var label = Line(caption, 16, UiTheme.TextPrimary);
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        label.VerticalAlignment = VerticalAlignment.Center;
        label.MouseFilter = MouseFilterEnum.Pass;
        label.TooltipText = tooltip ?? "";
        row.AddChild(label);
        control.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(control);
        _column.AddChild(row);
    }

    static CheckButton Toggle(bool on, Action<bool> toggled)
    {
        var check = new CheckButton { ButtonPressed = on, FocusMode = FocusModeEnum.None };
        check.Toggled += value => toggled(value);
        return check;
    }
}
