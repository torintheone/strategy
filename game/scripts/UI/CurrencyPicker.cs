using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>Список «в какой валюте показывать суммы»: валюта каждой страны или одна общая для всех.</summary>
public partial class CurrencyPicker : OptionButton
{
    readonly List<string> _codes = [Money.OwnCurrency];

    /// <summary>Выбор сохранён в настройках.</summary>
    public event Action? Chosen;

    public CurrencyPicker()
    {
    }

    public CurrencyPicker(GameData data)
    {
        FocusMode = FocusModeEnum.None;
        FitToLongestItem = false;
        CustomMinimumSize = new Vector2(250, 34);
        TooltipText = "В какой валюте показывать и вводить суммы.\nОбщая валюта — одна для всех стран, по нынешнему курсу.";
        AddItem("Валюта страны");
        foreach (var currency in data.Currencies.Currencies.Where(c => c.Shared))
        {
            _codes.Add(currency.Id);
            AddItem($"Для всех: {currency.Name}");
        }
        Sync();
        ItemSelected += index =>
        {
            GameSettings.Currency = _codes[(int)index];
            Chosen?.Invoke();
        };
    }

    public void Sync() => Select(Math.Max(0, _codes.IndexOf(GameSettings.Currency)));
}
