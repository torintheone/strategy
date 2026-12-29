using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Entourage;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>Интрига в правительстве: что известно и что можно сделать; у решений видны последствия и вероятность успеха.</summary>
public partial class IntrigueDialog : ModalDialog
{
    GameData _data = null!;

    /// <summary>Номер интриги, решение и о ком оно (человек или компания).</summary>
    public event Action<int, string, int?>? Decided;
    public event Action? EntourageRequested;

    public void Setup(GameData data)
    {
        _data = data;
        InitDialog(680);
    }

    public void Show(IntrigueSnapshot x, EntourageSnapshot all, string country)
    {
        Title.Text = _data.Entourage.Intrigue(x.Kind).Name;
        Subtitle.Text = x.Deadline is { } until ? $"{country} · решить до {Fmt.Date(until)}" : country;
        ClearContent();
        Content.AddChild(Line(EntourageText.Intrigue(_data, all, x), 14, UiTheme.TextPrimary));
        if (x.Kind == Intrigue.Plot)
        {
            foreach (var (label, value, color) in new[] { ("Сила заговора", x.Strength, UiTheme.Critical), ("Улики", x.Proof, UiTheme.Info) })
            {
                var meter = new Meter();
                meter.Show(label, value, color);
                Content.AddChild(meter);
            }
            Content.AddChild(Line(EntourageText.Plot(x), 14));
        }
        foreach (var option in x.Options)
        {
            var o = option;
            var (name, text) = EntourageText.Choice(_data, all, x, o);
            Content.AddChild(new ChoiceCard(name, text, o.WhyNot != null ? null : () =>
            {
                Visible = false;
                Decided?.Invoke(x.Id, o.Choice, o.Person ?? o.Company);
            }));
        }
        ClearButtons();
        AddButton("Окружение", false, () =>
        {
            Visible = false;
            EntourageRequested?.Invoke();
        });
        AddButton("Решить позже", false, () => Visible = false);
        Visible = true;
    }
}
