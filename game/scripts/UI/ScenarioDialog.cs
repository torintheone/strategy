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
        InitDialog(900);
        Title.Text = "Сценарии с целью";
        Subtitle.Text = "Выберите задачу и страну. Если потеряете власть или не успеете к сроку — сценарий проигран, но партию можно продолжить без цели.";
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 20);
        Content.AddChild(row);
        _list = new VBoxContainer { CustomMinimumSize = new Vector2(250, 0) };
        _list.AddThemeConstantOverride("separation", 8);
        row.AddChild(_list);
        _details = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 470) };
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
        foreach (var child in _list.GetChildren())
            child.QueueFree();
        foreach (var child in _details.GetChildren())
            child.QueueFree();

        foreach (var s in _data.Scenarios.Scenarios)
        {
            var id = s.Id;
            var button = Choice(s.Name, ScenarioText.Goal(s), id == _scenario);
            button.CustomMinimumSize = new Vector2(0, 64);
            button.Pressed += () => Select(id, null);
            _list.AddChild(button);
        }

        _details.AddChild(UiTheme.Text(record.Name, 20, UiTheme.SerifBold));
        _details.AddChild(Line(record.Description, 14));
        var goal = Line("Цель: " + ScenarioText.Goal(record) + ".", 14, UiTheme.Accent);
        _details.AddChild(goal);
        _details.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });
        _details.AddChild(UiTheme.Text("СТРАНА", 11, UiTheme.SemiBold, UiTheme.TextMuted));
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 8);
        _details.AddChild(grid);
        foreach (var c in record.Countries)
        {
            var id = c;
            var button = Choice(_countryName(c), Facts(record, c), id == _country, record.Hints?.GetValueOrDefault(c));
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.CustomMinimumSize = new Vector2(290, 88);
            button.Pressed += () => Select(record.Id, id);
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

    /// <summary>Кнопка-карточка: заголовок, строка цифр и подсказка; выбранная — с золотой рамкой.</summary>
    static Button Choice(string title, string line, bool selected, string? hint = null)
    {
        var button = new Button { FocusMode = FocusModeEnum.None, TooltipText = hint ?? "" };
        var border = selected ? UiTheme.Accent : (Color?)null;
        button.AddThemeStyleboxOverride("normal", UiTheme.Box(selected ? UiTheme.ButtonPressed : UiTheme.ButtonBg, border, 10, 12, 8));
        button.AddThemeStyleboxOverride("hover", UiTheme.Box(UiTheme.ButtonHover, border, 10, 12, 8));
        button.AddThemeStyleboxOverride("pressed", UiTheme.Box(UiTheme.ButtonPressed, border, 10, 12, 8));
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 2);
        column.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, 10);
        column.OffsetLeft = 12;
        column.OffsetTop = 8;
        button.AddChild(column);
        column.AddChild(UiTheme.Text(title, 15, UiTheme.SemiBold, selected ? UiTheme.AccentLight : UiTheme.TextPrimary));
        var facts = UiTheme.Text(line, 12, null, UiTheme.TextSecondary);
        facts.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        column.AddChild(facts);
        if (hint != null)
        {
            var h = UiTheme.Text(hint, 12, null, UiTheme.TextMuted);
            h.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            column.AddChild(h);
        }
        foreach (var child in column.GetChildren())
            if (child is Control control)
                control.MouseFilter = MouseFilterEnum.Ignore;
        return button;
    }
}
