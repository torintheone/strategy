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
        Row("Телевыпуск окном", _broadcast, "Окно ставит игру на паузу. Иначе выпуск выходит строкой в ленте, а с озвучкой ведущий читает его на фоне.");
        var tutorial = new Button { Text = "Пройти обучение заново", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 32) };
        tutorial.Pressed += () =>
        {
            Visible = false;
            TutorialRestarted?.Invoke();
        };
        Row("Подсказки первых шагов", tutorial);

        _column = right;
        Section("Озвучка");
        BuildVoice(data, narrator);

        AddButton("Готово", true, () => Visible = false);
    }

    /// <summary>
    /// Озвучка: переключатель «читать само», голос (встроенные Piper и русские голоса системы; «автоматически» — по
    /// роли и полу говорящего), скорость, громкость и «Прослушать». Если голоса нет — подсказка, как его установить.
    /// </summary>
    void BuildVoice(GameData data, Narrator narrator)
    {
        var russian = narrator.Choices;
        var builtin = russian.Count(v => v.Builtin != null);
        var voice = Toggle(GameSettings.Voice, on => GameSettings.Voice = on);
        Row("Читать вслух телевыпуск и доклады министров", voice,
            "Телевыпуск и события в вашей стране читаются сами, когда открываются (выпуск строкой в ленте — на фоне). Доклад на экране «Ведомства» — кнопкой «Прослушать доклад».");
        VoiceEnabled = voice;

        var choice = new OptionButton { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(280, 32), FitToLongestItem = false };
        choice.AddItem(builtin > 0 ? "Автоматически: встроенные, по полу и роли" : "Автоматически: по полу говорящего");
        choice.SetItemMetadata(0, "");
        foreach (var v in russian)
        {
            choice.AddItem(v.Name);
            choice.SetItemMetadata(choice.ItemCount - 1, v.Id);
            if (v.Id == GameSettings.VoiceId)
                choice.Select(choice.ItemCount - 1);
        }
        choice.Disabled = russian.Count == 0;
        choice.ItemSelected += index => GameSettings.VoiceId = choice.GetItemMetadata((int)index).AsString();
        Row("Голос", choice, builtin > 0
            ? "Встроенные голоса звучат как диктор и работают без интернета. Автоматически: ведущий и голос за кадром — Дмитрий, министры — Денис, женщины — Ирина. Ниже — русские голоса системы."
            : "Голоса, установленные в системе. Читаем только русскими: другие прочтут текст неверно.");

        var b = data.VoiceBalance;
        var rateValue = UiTheme.Text("", 14, UiTheme.Numbers, UiTheme.TextSecondary);
        rateValue.CustomMinimumSize = new Vector2(52, 0);
        rateValue.HorizontalAlignment = HorizontalAlignment.Right;
        var rate = new HSlider
        {
            MinValue = b.RateMin, MaxValue = b.RateMax, Step = 0.05, Value = GameSettings.VoiceRate(b),
            CustomMinimumSize = new Vector2(220, 24), FocusMode = FocusModeEnum.None, SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        rateValue.Text = "×" + Fmt.Number(rate.Value, 2);
        rate.ValueChanged += v =>
        {
            rateValue.Text = "×" + Fmt.Number(v, 2);
            GameSettings.SetVoiceRate(v);
        };
        var rateBox = new HBoxContainer();
        rateBox.AddChild(rate);
        rateBox.AddChild(rateValue);
        Row("Скорость речи", rateBox);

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
        };
        var volumeBox = new HBoxContainer();
        volumeBox.AddChild(volume);
        volumeBox.AddChild(volumeValue);
        Row("Громкость голоса", volumeBox, "Поверх общей громкости.");

        var listen = new Button { Text = "Прослушать", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 32), Disabled = russian.Count == 0 };
        listen.Pressed += () => narrator.SayLine(this, VoiceLines.Test, force: true);
        Row("Проверить голос", listen);

        VoiceHint = russian.Count == 0
            ? Line(narrator.Hint, 15, UiTheme.AccentStrong)
            : Line(builtin > 0
                ? $"Встроенных голосов: {builtin}, русских голосов системы: {russian.Count - builtin}. Голос работает без интернета."
                : $"Русских голосов в системе: {russian.Count}. Голос работает без интернета.", 15, UiTheme.TextMuted);
        _column.AddChild(VoiceHint);
    }

    /// <summary>Переключатель озвучки и строка под ней (подсказка, если русского голоса нет) — для дымового теста.</summary>
    public CheckButton VoiceEnabled { get; private set; } = null!;
    public Label VoiceHint { get; private set; } = null!;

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
