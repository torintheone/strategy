using Godot;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>Строка бюджета: название, ползунок, поле с точной суммой и насколько она отличается от нынешней.</summary>
public partial class BudgetRow : HBoxContainer
{
    HSlider _slider = null!;
    AmountEdit _edit = null!;
    Label _delta = null!;
    Label _note = null!;
    bool _syncing;

    /// <summary>Игрок выбрал сумму ползунком или набрал её (в единицах строки).</summary>
    public event Action<double>? Changed;

    public BudgetRow()
    {
    }

    public BudgetRow(string name, bool strong = false)
    {
        AddThemeConstantOverride("separation", 14);
        CustomMinimumSize = new Vector2(0, 42);
        var names = new VBoxContainer { CustomMinimumSize = new Vector2(218, 0), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        names.AddThemeConstantOverride("separation", 0);
        names.AddChild(UiTheme.Text(name, 15, strong ? UiTheme.SemiBold : UiTheme.Medium));
        _note = UiTheme.Text("", 12, null, UiTheme.TextSecondary);
        _note.Visible = false;
        names.AddChild(_note);
        AddChild(names);
        _slider = new HSlider
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter,
            CustomMinimumSize = new Vector2(120, 26), FocusMode = FocusModeEnum.None, Scrollable = false,
        };
        _slider.ValueChanged += value =>
        {
            if (!_syncing)
                Changed?.Invoke(value);
        };
        AddChild(_slider);
        _edit = new AmountEdit
        {
            CustomMinimumSize = new Vector2(128, 34), SizeFlagsVertical = SizeFlags.ShrinkCenter,
            TooltipText = "Щёлкните, наберите сумму и нажмите Enter",
        };
        _edit.Entered += value => Changed?.Invoke(value);
        AddChild(_edit);
        _delta = UiTheme.Text("", 14, UiTheme.Numbers);
        _delta.CustomMinimumSize = new Vector2(66, 0);
        _delta.HorizontalAlignment = HorizontalAlignment.Right;
        _delta.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        AddChild(_delta);
    }

    public bool Editing => _edit.HasFocus();

    /// <summary>Показать сумму value в пределах min…max и её отличие от нынешней now.</summary>
    public void Show(double value, double now, double min, double max, string? note = null)
    {
        _syncing = true;
        var step = NiceStep((max - min) / 200);
        _slider.Step = step;
        _slider.MinValue = Math.Floor(min / step) * step;
        _slider.MaxValue = Math.Max(_slider.MinValue + step, Math.Ceiling(max / step) * step);
        _slider.SetValueNoSignal(value);
        _slider.Editable = max > min;
        _syncing = false;
        _edit.Show(Format(value));
        _edit.Editable = max > min;
        var change = now > 0 ? value / now - 1 : 0;
        _delta.Text = Math.Abs(change) < 0.0005 ? "" : Fmt.Signed(change * 100, Math.Abs(change) >= 0.1 ? 0 : 1) + "%";
        _delta.AddThemeColorOverride("font_color", UiTheme.AccentStrong);
        _note.Visible = note != null;
        _note.Text = note ?? "";
    }

    public void Enter(string text) => _edit.Enter(text);

    /// <summary>Сумма для поля ввода: копейки и десятые — только у небольших чисел.</summary>
    public static string Format(double value)
    {
        var decimals = Math.Abs(value) >= 1000 ? 0 : Math.Abs(value) >= 100 ? 1 : 2;
        var text = Fmt.Number(value, decimals);
        return text.Contains(',') ? text.TrimEnd('0').TrimEnd(',') : text;
    }

    /// <summary>Ползунок ходит по круглым суммам: шаг 1, 2 или 5 с нулями.</summary>
    static double NiceStep(double raw)
    {
        if (!(raw > 0))
            return 1;
        var power = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        var x = raw / power;
        return (x <= 1 ? 1 : x <= 2 ? 2 : x <= 5 ? 5 : 10) * power;
    }
}
