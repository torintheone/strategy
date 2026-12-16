using Godot;
using Politeconomy.Sim.Agenda;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;

namespace Politeconomy.Game.UI;

/// <summary>
/// Подсказка министра в правом нижнем углу, над лентой: портрет, пост, имя и одна строка. Игра не останавливается;
/// карточка держится несколько секунд и тает. Щелчок открывает ведомство министра.
/// </summary>
public partial class HintCard : GlassPanel
{
    const double Lifetime = 12;

    GameData _data = null!;
    Portrait _portrait = null!;
    Label _who = null!;
    Label _text = null!;
    ColorRect _tone = null!;
    Tween? _fade;
    int _last = -1;
    string _post = "";

    /// <summary>Щелчок по карточке: пост министра.</summary>
    public event Action<string>? Chosen;

    /// <summary>Последняя показанная подсказка (для дымового теста).</summary>
    public string? Shown { get; private set; }

    public void Setup(GameData data)
    {
        _data = data;
        SetAnchorsPreset(LayoutPreset.BottomRight);
        GrowHorizontal = GrowDirection.Begin;
        GrowVertical = GrowDirection.Begin;
        OffsetRight = -12;
        OffsetLeft = -12 - 420;
        OffsetBottom = -70;
        OffsetTop = -70;
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        Visible = false;
        InitGlass(radius: 12, padH: 12, padV: 10, tint: 0.92f);
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 12);
        Body.AddChild(row);
        _tone = new ColorRect { CustomMinimumSize = new Vector2(3, 0), MouseFilter = MouseFilterEnum.Ignore };
        row.AddChild(_tone);
        _portrait = new Portrait { CustomMinimumSize = new Vector2(56, 68) };
        row.AddChild(_portrait);
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", 3);
        row.AddChild(column);
        _who = UiTheme.Text("", 11, UiTheme.SemiBold, UiTheme.Accent);
        _who.MouseFilter = MouseFilterEnum.Ignore;
        column.AddChild(_who);
        _text = UiTheme.Text("", 14, null, UiTheme.TextPrimary);
        _text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _text.CustomMinimumSize = new Vector2(300, 0);
        _text.MouseFilter = MouseFilterEnum.Ignore;
        column.AddChild(_text);
        GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                return;
            Hide();
            Chosen?.Invoke(_post);
        };
    }

    /// <summary>
    /// Показать новую подсказку, если она вышла; silent — только запомнить (первый снимок после загрузки).
    /// hidden — место занято (открыт экран или окно): подсказка подождёт.
    /// </summary>
    public void Feed(WorldSnapshot snapshot, bool silent, bool hidden)
    {
        if (snapshot.Agenda is not { Hints.Count: > 0 } agenda)
            return;
        var hint = agenda.Hints[^1];
        if (hint.Id == _last || hidden)
            return;
        _last = hint.Id;
        // Подсказка, пришедшая, пока был открыт экран, показывается после него, если ещё свежая.
        if (silent || snapshot.Date.DayNumber - hint.Date.DayNumber > 20)
            return;
        Present(snapshot, hint);
    }

    public void Present(WorldSnapshot snapshot, AgendaHint hint)
    {
        _post = hint.Post;
        Shown = hint.Text;
        var postName = _data.Government.Posts.FirstOrDefault(p => p.Id == hint.Post)?.Name ?? hint.Post;
        var country = snapshot.PlayerCountry;
        var minister = country != null ? snapshot.Countries.GetValueOrDefault(country)?.Government?.Minister(hint.Post) : null;
        _who.Text = minister != null ? $"{postName.ToUpperInvariant()} · {minister.Name}" : postName.ToUpperInvariant();
        _text.Text = hint.Text;
        _tone.Color = hint.Tone switch
        {
            "good" => UiTheme.Hex("#7fb069"),
            "bad" => UiTheme.Critical,
            _ => UiTheme.Accent,
        };
        if (minister != null && country != null)
        {
            _portrait.Visible = true;
            _portrait.Show(snapshot, country, minister);
        }
        else
            _portrait.Visible = false;
        _fade?.Kill();
        Visible = true;
        Modulate = Colors.White;
        AnimateIn(new Vector2(1, 1), 0.25f, 0.96f);
        _fade = CreateTween();
        _fade.TweenInterval(Lifetime);
        _fade.TweenProperty(this, "modulate:a", 0f, 0.8f);
        _fade.TweenCallback(Callable.From(() => Visible = false));
    }
}
