using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Выбор сценария с целью (главное меню → «Сценарии»): слева сценарии, справа — что нужно сделать и страны на выбор
/// с подсказкой и главными цифрами на старте. «Начать» — партия за выбранную страну с целью сценария.
/// </summary>
public partial class ScenarioDialog : ModalDialog
{
    GameData _data = null!;
    Func<string, string> _countryName = null!;
    WorldSnapshot? _snapshot;
    string? _scenario;
    string? _country;
    VBoxContainer _list = null!;
    VBoxContainer _details = null!;
    Button _start = null!;

    /// <summary>Игрок выбрал сценарий и страну.</summary>
    public event Action<string, string>? Chosen;

    public string? SelectedScenario => _scenario;
    public string? SelectedCountry => _country;

    public void Setup(GameData data, Func<string, string> countryName)
    {
        _data = data;
        _countryName = countryName;
        InitDialog(1300);
        Title.Text = "Сценарии с целью";
        Subtitle.Text = "Выберите задачу и страну. Не успеете к сроку или потеряете власть — партию можно продолжить без цели.";
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 20);
        Content.AddChild(row);
        _list = new VBoxContainer { CustomMinimumSize = new Vector2(290, 0) };
        _list.AddThemeConstantOverride("separation", 8);
        row.AddChild(_list);
        _details = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 600) };
        _details.AddThemeConstantOverride("separation", 8);
        row.AddChild(_details);
        AddButton("Отмена", false, () => Visible = false);
        _start = AddButton("Начать", true, () =>
        {
            if (_scenario != null && _country != null)
                Chosen?.Invoke(_scenario, _country);
        });
    }

    /// <summary>Открыть окно; цифры стран — из снимка мира на старте партии.</summary>
    public void Open(WorldSnapshot snapshot)
    {
        _snapshot = snapshot;
        Select(_scenario ?? _data.Scenarios.Scenarios[0].Id, null);
        Visible = true;
    }

    /// <summary>Выбрать сценарий (и страну — или первую из списка, если страна не из него).</summary>
    public void Select(string scenario, string? country)
    {
        if (_data.Scenarios.Scenario(scenario) is not { } record)
            return;
        _scenario = scenario;
        _country = country != null && record.Countries.Contains(country) ? country : record.Countries[0];
        Rebuild(record);
    }

    void Rebuild(ScenarioRecord record)
    {
        Kit.Clear(_list);
        Kit.Clear(_details);

        foreach (var s in _data.Scenarios.Scenarios)
        {
            var id = s.Id;
            var button = Choice(s.Name, ScenarioText.Goal(s), id == _scenario, () => Select(id, null));
            _list.AddChild(button);
        }

        _details.AddChild(UiTheme.Text(record.Name, 22, UiTheme.SerifBold));
        _details.AddChild(Kit.Wrapped(record.Description));
        _details.AddChild(Kit.Wrapped("Цель: " + ScenarioText.Goal(record) + ".", 17, UiTheme.Readable(UiTheme.Accent), UiTheme.SemiBold));
        _details.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });
        _details.AddChild(Kit.Heading("За какую страну"));
        var grid = new GridContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Columns = 3 };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 8);
        // Стран до десяти: на невысоком экране список прокручивается, а кнопки окна остаются на месте.
        var scroll = Kit.Scroll(0, 0, out var box);
        scroll.CustomMinimumSize = new Vector2(0, 420);
        _details.AddChild(scroll);
        box.AddChild(grid);
        foreach (var c in record.Countries)
        {
            var id = c;
            var button = Choice(_countryName(c), Facts(record, c), id == _country, () => Select(record.Id, id), record.Hints?.GetValueOrDefault(c));
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            grid.AddChild(button);
        }
        _start.Disabled = _country == null;
        _start.Text = _country != null ? $"Начать: {_countryName(_country)}" : "Начать";
    }

    /// <summary>Главные цифры страны на старте — те, от которых зависит цель.</summary>
    string Facts(ScenarioRecord record, string country)
    {
        if (_snapshot?.Countries.GetValueOrDefault(country) is not { } c)
            return "";
        string S(string id)
        {
            var def = _data.Indicator(id);
            return c.Stat(id)?.Value is { } v && double.IsFinite(v) ? Fmt.Value(def.Format, v, def.Unit) : "—";
        }
        var next = new[] { c.Politics?.NextElection, c.Politics?.NextPresident }.Where(d => d != null).Min();
        var elections = next is { } n ? "выборы — " + Fmt.MonthYear(n) : "выборов нет";
        return record.Goal switch
        {
            Politeconomy.Sim.Scenarios.ScenarioGoals.Growth => $"ВВП на душу {S("gdp_per_capita_usd")}, рост {S("gdp_growth_trend_pct")}",
            Politeconomy.Sim.Scenarios.ScenarioGoals.Elections => $"за власть {S("ruling_poll_pct")}, {elections}",
            _ => $"госдолг {S("gov_debt_pct_gdp")}, рейтинг {S("credit_rating")}",
        };
    }

    /// <summary>Кнопка-карточка: заголовок, строка цифр и подсказка; растёт под текст, выбранная — с цветной рамкой.</summary>
    static CardButton Choice(string title, string line, bool selected, Action pressed, string? hint = null)
    {
        var button = new CardButton { SizeFlagsVertical = SizeFlags.Fill };
        button.Setup(14, 10, 12, flat: true);
        var border = selected ? UiTheme.Accent : UiTheme.Hairline;
        button.AddThemeStyleboxOverride("normal", UiTheme.Box(selected ? UiTheme.Highlight : UiTheme.Tint(0.03f), border, 12, 0, 0));
        foreach (var state in new[] { "hover", "pressed", "hover_pressed" })
            button.AddThemeStyleboxOverride(state, UiTheme.Box(selected ? UiTheme.Highlight : UiTheme.ButtonHover, border, 12, 0, 0));
        // Щелчок перестраивает список вместе с самой кнопкой — после того, как она его обработает.
        button.Pressed += () => Kit.Later(pressed);
        var column = Kit.Column(3);
        button.Body.AddChild(column);
        column.AddChild(Kit.Wrapped(title, 17, selected ? UiTheme.Readable(UiTheme.AccentStrong) : null, UiTheme.SemiBold));
        column.AddChild(Kit.Wrapped(line, Kit.Note, UiTheme.TextSecondary));
        if (hint != null)
            column.AddChild(Kit.Muted(hint));
        button.PassMouse();
        return button;
    }
}
