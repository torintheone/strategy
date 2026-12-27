using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// «Состояние страны»: шесть главных показателей — название, слово о том, хорошо это или плохо, и значение.
/// Подсказка у строки объясняет, из чего складывается показатель. Кнопка внизу открывает «Статистику».
/// </summary>
public partial class StatusCard : SideCard
{
    GameData _data = null!;
    readonly Dictionary<string, (Control Row, Label Word, Label Value)> _rows = new();

    public event Action? CompareRequested;
    /// <summary>Щелчок по показателю: показать его в «Статистике».</summary>
    public event Action<string>? StatRequested;

    /// <summary>Сколько показателей показано со словами (для дымового теста).</summary>
    public int Shown => _rows.Values.Count(r => r.Word.Text.Length > 0);

    public void Setup(GameData data)
    {
        _data = data;
        InitSide("Состояние страны");
        foreach (var status in data.Interface.Status)
        {
            Content.AddChild(new HSeparator());
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Pass, CustomMinimumSize = new Vector2(0, 30) };
            row.AddThemeConstantOverride("separation", 16);
            var name = UiTheme.Text(status.Name, 17);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var word = UiTheme.Text("", 16);
            var value = UiTheme.Text("", 18, UiTheme.Numbers);
            value.CustomMinimumSize = new Vector2(84, 0);
            value.HorizontalAlignment = HorizontalAlignment.Right;
            foreach (var label in new[] { name, word, value })
                row.AddChild(label);
            Kit.Clickable(row, () => StatRequested?.Invoke(status.Indicator));
            Content.AddChild(row);
            _rows[status.Indicator] = (row, word, value);
        }
        Content.AddChild(new Control { CustomMinimumSize = new Vector2(0, 16) });
        var compare = new Button { Text = "Сравнить с другими странами", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 48), TooltipText = "Статистика: рейтинги и графики по всем странам (T)" };
        compare.AddThemeFontSizeOverride("font_size", 16);
        compare.Pressed += () => CompareRequested?.Invoke();
        Content.AddChild(compare);
    }

    public void Refresh(WorldSnapshot snapshot)
    {
        if (snapshot.PlayerCountry is not { } id || snapshot.Countries.GetValueOrDefault(id) is not { } player)
        {
            Visible = false;
            return;
        }
        foreach (var status in _data.Interface.Status)
        {
            var (row, word, value) = _rows[status.Indicator];
            var def = _data.Indicator(status.Indicator);
            var stat = player.Stat(status.Indicator);
            row.TooltipText = Explain.Stat(def, stat) + "\n\nЩелчок — сравнить с другими странами.";
            value.Text = stat == null ? "—" : Fmt.Value(StatusBar.ShortFormat(def), stat.Value);
            var level = stat == null ? null : status.LevelOf(stat.Value);
            word.Text = level?.Text ?? "";
            word.AddThemeColorOverride("font_color", level?.Tone switch { "bad" => UiTheme.Critical, "good" => UiTheme.Good, _ => UiTheme.TextMuted });
        }
    }

    public void Open(WorldSnapshot snapshot)
    {
        Visible = true;
        Refresh(snapshot);
        if (Visible)
            AnimateIn(new Vector2(1, 0));
    }
}
