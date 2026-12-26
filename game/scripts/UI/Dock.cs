using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Нижняя панель: слева и справа — разделы (Власть, Деньги и законы, Общество, Мир), в середине — время: запуск и пауза,
/// дата и пять скоростей. Раздел открывает меню своих экранов (<see cref="SectionMenu"/>).
/// </summary>
public partial class Dock : CardPanel
{
    readonly Dictionary<string, DockButton> _sections = new();
    readonly Dictionary<string, string> _sectionOf = new();
    readonly SpeedBar[] _speeds = new SpeedBar[SimulationHost.MaxSpeed];
    PlayButton _play = null!;
    Label _date = null!;

    public event Action? PauseToggled;
    public event Action<int>? SpeedChosen;
    /// <summary>Нажат раздел: его запись и кнопка, над которой открыть меню.</summary>
    public event Action<SectionRecord, Control>? SectionChosen;

    /// <summary>Экран, раздел которого сейчас подсвечен (для дымового теста).</summary>
    public string? Active { get; private set; }

    public void Setup(GameData data)
    {
        SetAnchorsPreset(LayoutPreset.CenterBottom);
        GrowHorizontal = GrowDirection.Both;
        GrowVertical = GrowDirection.Begin;
        OffsetTop = -Hud.Margin - Hud.DockHeight;
        OffsetBottom = -Hud.Margin;
        MouseFilter = MouseFilterEnum.Stop;
        InitCard(padH: 10, padV: 10);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        Body.AddChild(row);
        var sections = data.Interface.Sections;
        var half = (sections.Count + 1) / 2;
        for (var i = 0; i < sections.Count; i++)
        {
            if (i == half)
                AddTime(row, data);
            var section = sections[i];
            var button = new DockButton(section.Icon, section.Name) { TooltipText = string.Join("\n", section.Screens.Select(s => $"{s.Name} ({s.Key})")) };
            button.Pressed += () => SectionChosen?.Invoke(section, button);
            row.AddChild(button);
            _sections[section.Id] = button;
            foreach (var screen in section.Screens)
                _sectionOf[screen.Id] = section.Id;
        }
    }

    void AddTime(HBoxContainer row, GameData data)
    {
        var time = new HBoxContainer { SizeFlagsVertical = SizeFlags.Fill };
        time.AddThemeConstantOverride("separation", 16);
        row.AddChild(time);
        _play = new PlayButton { TooltipText = "Запустить время или поставить на паузу (пробел)" };
        _play.Pressed += () => PauseToggled?.Invoke();
        time.AddChild(_play);
        var column = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        column.AddThemeConstantOverride("separation", 2);
        time.AddChild(column);
        _date = UiTheme.Text("", 18, UiTheme.Numbers);
        _date.CustomMinimumSize = new Vector2(168, 0);
        column.AddChild(_date);
        var bars = new HBoxContainer();
        bars.AddThemeConstantOverride("separation", 4);
        column.AddChild(bars);
        for (var i = 0; i < _speeds.Length; i++)
        {
            var speed = i + 1;
            var days = data.Balance.Time.DaysPerSecond[i];
            var bar = new SpeedBar { TooltipText = $"Скорость {speed}: {Fmt.Number(days, days % 1 != 0 ? 1 : 0)} дн. в секунду (клавиша {speed})" };
            bar.Pressed += () => SpeedChosen?.Invoke(speed);
            bars.AddChild(bar);
            _speeds[i] = bar;
        }
    }

    public void Show(WorldSnapshot snapshot)
    {
        _date.Text = Fmt.Date(snapshot.Date);
        _play.Paused = snapshot.Paused;
        for (var i = 0; i < _speeds.Length; i++)
            _speeds[i].Lit = i < snapshot.Speed;
    }

    /// <summary>Подсветить раздел открытого экрана (или ни одного).</summary>
    public void SetActive(string? screen)
    {
        Active = screen;
        var section = screen != null ? _sectionOf.GetValueOrDefault(screen) : null;
        foreach (var (id, button) in _sections)
            button.SetPressedNoSignal(id == section);
    }

    /// <summary>Подсветить раздел, меню которого открыто; закрыли — вернуть подсветку открытого экрана.</summary>
    public void SetMenu(string? section)
    {
        if (section == null)
            SetActive(Active);
        else
            foreach (var (id, button) in _sections)
                button.SetPressedNoSignal(id == section);
    }

    /// <summary>Полоска скорости: горят все до текущей.</summary>
    partial class SpeedBar : Button
    {
        bool _lit;

        public SpeedBar()
        {
            CustomMinimumSize = new Vector2(28, 26);
            FocusMode = FocusModeEnum.None;
            foreach (var state in new[] { "normal", "hover", "pressed" })
                AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        }

        public bool Lit
        {
            set
            {
                if (_lit == value)
                    return;
                _lit = value;
                QueueRedraw();
            }
        }

        public override void _Draw()
        {
            var height = IsHovered() ? 10 : 7;
            var color = _lit ? UiTheme.Accent : UiTheme.Track;
            DrawStyleBox(UiTheme.Box(color, null, 4, 0, 0), new Rect2(1, (Size.Y - height) / 2, Size.X - 2, height));
        }
    }
}

/// <summary>Кнопка раздела: значок и подпись под ним.</summary>
public partial class DockButton : Button
{
    readonly string _glyph;

    public DockButton(string glyph, string text)
    {
        _glyph = glyph;
        Text = text;
        ToggleMode = true;
        FocusMode = FocusModeEnum.None;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        AddThemeFontSizeOverride("font_size", 16);
        AddThemeFontOverride("font", UiTheme.SemiBold);
        foreach (var (state, color) in new[]
                 {
                     ("normal", Colors.Transparent), ("hover", UiTheme.ButtonBg), ("pressed", UiTheme.Selected), ("hover_pressed", UiTheme.Selected),
                 })
        {
            var box = UiTheme.Box(color, null, 14, 4, 0);
            box.ContentMarginTop = 44;
            box.ContentMarginBottom = 14;
            AddThemeStyleboxOverride(state, box);
        }
    }

    public override void _Draw() =>
        Glyphs.Draw(this, _glyph, new Vector2(Size.X / 2, 29), ButtonPressed ? UiTheme.OnSelected : UiTheme.TextPrimary);
}
