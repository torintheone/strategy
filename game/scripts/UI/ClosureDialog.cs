using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>Завод хотят закрыть: где, сколько людей потеряют работу и что можно сделать — у каждого решения цена и последствия.</summary>
public partial class ClosureDialog : ModalDialog
{
    GameData _data = null!;

    /// <summary>Закрытие и решение (region_economy.json → closures → choices).</summary>
    public event Action<int, string>? Answered;
    public event Action<string>? RegionRequested;

    public void Setup(GameData data)
    {
        _data = data;
        InitDialog(640);
    }

    public void Show(ClosureSnapshot x, WorldSnapshot world)
    {
        var country = world.Countries[world.PlayerCountry!];
        var money = Money.OfUsd(_data, world.ExchangeRates, world.Currencies[country.Id].Code, GameSettings.Currency);
        var gdp = country.Stat("gdp_usd")?.Value ?? 0;
        Title.Text = $"{TroubleText.Name(_data, x.Region)}: закрывают {x.Object}";
        Subtitle.Text = $"{TroubleText.Plant(x)} · решить до {Fmt.Date(x.Deadline)}";
        ClearContent();
        Content.AddChild(Line($"Хозяин говорит, что предприятие не окупается. Вместе с поставщиками здесь работают {Fmt.People(x.Jobs)} человек."
            + (world.RegionLife.GetValueOrDefault(x.Region) is { } life ? $" {RegionText.Life(life)}" : ""), 14, UiTheme.TextPrimary));
        foreach (var choice in _data.RegionEconomy.Closures.Choices)
        {
            var id = choice.Id;
            var why = x.WhyNot.GetValueOrDefault(id);
            var price = id == Sim.Regions.ClosureModel.Buy ? x.Price is { } p ? $"Цена — {money.Big(p)}. " : ""
                : choice.Cost > 0 ? $"Цена — {money.Big(gdp * x.Wages * choice.Cost / 100)} в год. " : "";
            Content.AddChild(new ChoiceCard(choice.Name + (id == Sim.Regions.ClosureModel.Ignore ? "  ·  сработает само, если не решить в срок" : ""), why ?? $"{choice.Text}. {price}{TroubleText.Outcome(x, choice)}", why != null ? null : () =>
            {
                Visible = false;
                Answered?.Invoke(x.Id, id);
            }, choice.Protest >= 0.5 ? UiTheme.Critical : null));
        }
        ClearButtons();
        AddButton("О регионе", false, () =>
        {
            Visible = false;
            RegionRequested?.Invoke(x.Region);
        });
        AddButton("Решить позже", false, () => Visible = false);
        Visible = true;
    }
}
