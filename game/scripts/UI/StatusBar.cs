using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>Три главных показателя справа вверху. Плохое значение — красное. Щелчок раскрывает карточку «Состояние страны».</summary>
public partial class StatusBar : CardButton
{
    GameData _data = null!;
    readonly Dictionary<string, (Control Box, Label Value)> _chips = new();
    /// <summary>Показанное и целевое значение: цифры плавно «докручиваются» до нового.</summary>
    readonly Dictionary<string, (double Shown, double Target, string Format)> _values = new();

    public void Setup(GameData data)
    {
        _data = data;
        Setup(padH: 24, padV: 8);
        Floor = new Vector2(0, Hud.CardHeight);
        TooltipText = "Состояние страны: щёлкните, чтобы увидеть все главные показатели.";
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 28);
        Body.AddChild(row);
        foreach (var status in data.Interface.Status.Where(s => s.Short != null))
        {
            var box = new HBoxContainer();
            box.AddThemeConstantOverride("separation", 9);
            var caption = UiTheme.Text(status.Short!, 16, null, UiTheme.TextMuted);
            var value = UiTheme.Text("—", 20, UiTheme.Numbers);
            foreach (var label in new[] { caption, value })
            {
                label.VerticalAlignment = VerticalAlignment.Center;
                label.SizeFlagsVertical = SizeFlags.Fill;
                box.AddChild(label);
            }
            row.AddChild(box);
            _chips[status.Indicator] = (box, value);
        }
        row.AddChild(new GlyphIcon("down", UiTheme.TextPrimary, 20));
        PassMouse();
        // Подсказка у каждого показателя своя, а щелчок по нему всё равно достаётся карточке.
        foreach (var (box, _) in _chips.Values)
            box.MouseFilter = MouseFilterEnum.Pass;
    }

    /// <summary>Короткая запись: процент без «ВВП».</summary>
    public static string ShortFormat(IndicatorDef def) =>
        def.Format switch { "percent_gdp" => "percent", "percent_gdp_signed" => "percent_signed", _ => def.Format };

    public void Show(WorldSnapshot snapshot)
    {
        var player = snapshot.PlayerCountry is { } id ? snapshot.Countries.GetValueOrDefault(id) : null;
        Visible = player != null;
        if (player == null)
        {
            _values.Clear();
            return;
        }
        foreach (var status in _data.Interface.Status.Where(s => s.Short != null))
        {
            var (box, label) = _chips[status.Indicator];
            var def = _data.Indicator(status.Indicator);
            var stat = player.Stat(status.Indicator);
            box.TooltipText = Explain.Stat(def, stat);
            if (stat == null)
            {
                _values.Remove(status.Indicator);
                label.Text = "—";
                continue;
            }
            var format = ShortFormat(def);
            if (!_values.TryGetValue(status.Indicator, out var v))
            {
                v.Shown = stat.Value;
                label.Text = Fmt.Value(format, stat.Value);
            }
            _values[status.Indicator] = (v.Shown, stat.Value, format);
            label.AddThemeColorOverride("font_color", status.LevelOf(stat.Value).Tone == "bad" ? UiTheme.Critical : UiTheme.TextPrimary);
        }
    }

    public override void _Process(double delta)
    {
        if (_values.Count == 0)
            return;
        var k = 1 - Mathf.Exp(-8 * (float)delta);
        foreach (var stat in _values.Keys.ToList())
        {
            var (shown, target, format) = _values[stat];
            if (shown == target)
                continue;
            shown = Math.Abs(target - shown) < Math.Max(1e-3, Math.Abs(target) * 1e-4) ? target : shown + (target - shown) * k;
            _values[stat] = (shown, target, format);
            _chips[stat].Value.Text = Fmt.Value(format, shown);
        }
    }
}
