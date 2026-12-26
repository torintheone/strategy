using Godot;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Поле для точной суммы: щёлкнул, набрал число, Enter. Пока поле не редактируют, показывает переданное число;
/// если набрано не число — возвращает прежнее.
/// </summary>
public partial class AmountEdit : LineEdit
{
    string _shown = "";

    /// <summary>Игрок ввёл сумму (в тех же единицах, в каких она показана).</summary>
    public event Action<double>? Entered;

    public AmountEdit()
    {
        Alignment = HorizontalAlignment.Right;
        SelectAllOnFocus = true;
        ContextMenuEnabled = false;
        FocusMode = FocusModeEnum.Click;
        AddThemeFontOverride("font", UiTheme.Numbers);
        AddThemeFontSizeOverride("font_size", 16);
        TextSubmitted += _ => ReleaseFocus();
        FocusExited += Commit;
    }

    public void Show(string text)
    {
        _shown = text;
        if (!HasFocus() && Text != text)
            Text = text;
    }

    /// <summary>Набрать сумму за игрока — для дымового теста и кадров.</summary>
    public void Enter(string text)
    {
        Text = text;
        Commit();
    }

    void Commit()
    {
        var text = Text;
        Text = _shown;
        if (text != _shown && Money.Parse(text) is { } value)
            Entered?.Invoke(value);
    }
}
