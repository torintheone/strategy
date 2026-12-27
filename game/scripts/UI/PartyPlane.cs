using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Партии на одной схеме: слева — за помощь государства, справа — за рынок, сверху — за порядок, снизу — за свободы.
/// Эмблема тем крупнее, чем популярнее партия; кружок — средние взгляды людей. Щелчок по эмблеме открывает партию.
/// </summary>
public partial class PartyPlane : Control
{
    const float Edge = 30;
    const int FontSize = 15;
    const float LineHeight = 18;

    GameData _data = null!;
    IReadOnlyList<(PartySnapshot Party, double Poll)> _parties = [];
    IReadOnlyList<double> _mean = [0, 0, 0];
    int _hover = -1;

    public event Action<string>? PartyPressed;

    public PartyPlane()
    {
        CustomMinimumSize = new Vector2(0, 480);
        MouseFilter = MouseFilterEnum.Stop;
    }

    public void Show(GameData data, IReadOnlyList<(PartySnapshot Party, double Poll)> parties, IReadOnlyList<double> mean)
    {
        (_data, _parties, _mean, _hover) = (data, parties, mean, -1);
        QueueRedraw();
    }

    Rect2 Field => new(new Vector2(0, Edge), Size - new Vector2(0, Edge * 2));

    /// <summary>
    /// Середина схемы — ноль обеих осей. Край — самый далёкий взгляд на схеме (не ближе 40), чтобы партии не жались к середине.
    /// </summary>
    Vector2 At(double economy, double civil)
    {
        var f = Field.Grow(-44);
        var edge = Math.Max(40, _parties.SelectMany(p => p.Party.Position.Take(2)).Concat(_mean.Take(2)).Max(Math.Abs));
        return f.GetCenter() + new Vector2((float)(economy / edge) * f.Size.X / 2, (float)(-civil / edge) * f.Size.Y / 2);
    }

    static float Badge(double poll) => 30 + 46 * Mathf.Sqrt((float)Math.Clamp(poll, 0, 0.6));

    /// <summary>Название для подписи: длинное — в две строки, разрез по пробелу ближе к середине.</summary>
    static string[] Lines(string name)
    {
        if (Width(name) <= 150 || !name.Contains(' '))
            return [name];
        var cut = Enumerable.Range(1, name.Length - 2).Where(i => name[i] == ' ').MinBy(i => Math.Max(Width(name[..i]), Width(name[(i + 1)..])));
        return [name[..cut], name[(cut + 1)..]];
    }

    /// <summary>Половина места, которое занимает эмблема с подписью.</summary>
    static Vector2 Half(PartySnapshot party, double poll)
    {
        var lines = Lines(party.Name);
        return new Vector2(Math.Max(Badge(poll), lines.Max(Width)) / 2 + 5, (Badge(poll) + 6 + lines.Length * LineHeight) / 2 + 2);
    }

    static float Width(string text) => UiTheme.SemiBold.GetStringSize(text, HorizontalAlignment.Left, -1, FontSize).X;

    /// <summary>
    /// Места эмблем: на своих взглядах, но если эмблемы с подписями налезают друг на друга или на кружок средних взглядов
    /// (он последний и не двигается) — раздвинуты.
    /// </summary>
    Vector2[] Places()
    {
        var people = At(_mean[0], _mean[1]);
        var at = _parties.Select(p => At(p.Party.Position[0], p.Party.Position[1])).Append(people).ToArray();
        var last = at.Length - 1;
        var half = _parties.Select(p => Half(p.Party, p.Poll)).Append(new Vector2(10, 10)).ToArray();
        // Раздвигаются прямоугольники «эмблема с подписью», а место — это середина эмблемы, она выше середины прямоугольника.
        var shift = _parties.Select(p => new Vector2(0, Half(p.Party, p.Poll).Y - 2 - Badge(p.Poll) / 2)).Append(Vector2.Zero).ToArray();
        for (var i = 0; i < last; i++)
            at[i] += shift[i];
        var field = Field;
        for (var step = 0; step < 200; step++)
        {
            var moved = false;
            for (var i = 0; i < at.Length; i++)
                for (var j = i + 1; j < at.Length; j++)
                {
                    var d = at[j] - at[i];
                    var over = half[i] + half[j] - d.Abs();
                    if (over.X <= 0 || over.Y <= 0)
                        continue;
                    moved = true;
                    // Сначала — куда ближе; если по высоте места не хватило, расходятся в стороны.
                    var push = over.Y < over.X && step < 100 ? new Vector2(0, (d.Y < 0 ? -1 : 1) * (over.Y + 0.5f)) : new Vector2((d.X < 0 ? -1 : 1) * (over.X + 0.5f), 0);
                    at[i] -= j == last ? push : push / 2;
                    if (j != last)
                        at[j] += push / 2;
                }
            for (var i = 0; i < last; i++)
                at[i] = at[i].Clamp(field.Position + half[i] + new Vector2(4, 4), field.End - half[i] - new Vector2(4, 4));
            if (!moved)
                break;
        }
        return at[..last].Select((x, i) => x - shift[i]).ToArray();
    }

    public override void _Draw()
    {
        if (_data == null)
            return;
        var font = UiTheme.Medium;
        var field = Field;
        DrawStyleBox(UiTheme.Box(UiTheme.Tint(0.04f), null, 14, 0, 0), field);
        var center = At(0, 0);
        DrawLine(new Vector2(field.Position.X + 12, center.Y), new Vector2(field.End.X - 12, center.Y), UiTheme.Tint(0.14f), 1);
        DrawLine(new Vector2(center.X, field.Position.Y + 12), new Vector2(center.X, field.End.Y - 12), UiTheme.Tint(0.14f), 1);
        void Text(string text, Vector2 at, float shift, Color color, Font f, int size = FontSize)
        {
            var w = f.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
            DrawString(f, at - new Vector2(w * shift, 0), text, HorizontalAlignment.Left, -1, size, color);
        }
        Text("↑ Порядок, твёрдая рука", new Vector2(center.X, 20), 0.5f, UiTheme.TextSecondary, font);
        Text("↓ Свободы, права граждан", new Vector2(center.X, Size.Y - 9), 0.5f, UiTheme.TextSecondary, font);
        Text("← Помощь государства", new Vector2(field.Position.X, 20), 0, UiTheme.TextSecondary, font);
        Text("Свободный рынок →", new Vector2(field.End.X, 20), 1, UiTheme.TextSecondary, font);

        var people = At(_mean[0], _mean[1]);
        DrawCircle(people, 11, UiTheme.Tint(0.10f), true, -1, true);
        DrawCircle(people, 6, UiTheme.TextMuted, true, -1, true);

        var places = Places();
        for (var i = 0; i < places.Length; i++)
        {
            var (party, poll) = _parties[i];
            var size = Badge(poll);
            if (i == _hover)
                DrawStyleBox(UiTheme.Box(UiTheme.Tint(0.16f), null, (int)(size * 0.34f), 0, 0), new Rect2(places[i] - new Vector2(size, size) / 2 - new Vector2(5, 5), new Vector2(size + 10, size + 10)));
            PartyBadge.Paint(this, places[i], size, party);
        }
        // Подписи — поверх всех эмблем; обводка цветом панели отделяет их от линий.
        for (var i = 0; i < places.Length; i++)
        {
            var lines = Lines(_parties[i].Party.Name);
            for (var k = 0; k < lines.Length; k++)
            {
                var at = places[i] + new Vector2(-Width(lines[k]) / 2, Badge(_parties[i].Poll) / 2 + 18 + k * LineHeight);
                DrawStringOutline(UiTheme.SemiBold, at, lines[k], HorizontalAlignment.Left, -1, FontSize, 5, UiTheme.Panel);
                DrawString(UiTheme.SemiBold, at, lines[k], HorizontalAlignment.Left, -1, FontSize, UiTheme.TextPrimary);
            }
        }
    }

    int Under(Vector2 at)
    {
        var places = Places();
        for (var i = places.Length - 1; i >= 0; i--)
            if ((places[i] - at).Abs() is var d && Math.Max(d.X, d.Y) <= Badge(_parties[i].Poll) / 2 + 4)
                return i;
        return -1;
    }

    public override string _GetTooltip(Vector2 atPosition) => Under(atPosition) is var i and >= 0
        ? $"{_parties[i].Party.Name}: {_data.Family(_parties[i].Party.Family).Name.ToLowerInvariant()}, в опросах {Fmt.Value("percent", _parties[i].Poll * 100)}\nЩелчок — страница партии"
        : "";

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion motion)
        {
            var hover = Under(motion.Position);
            if (hover == _hover)
                return;
            _hover = hover;
            MouseDefaultCursorShape = hover >= 0 ? CursorShape.PointingHand : CursorShape.Arrow;
            QueueRedraw();
        }
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } click && Under(click.Position) is var i and >= 0)
        {
            var id = _parties[i].Party.Id;
            AcceptEvent();
            Kit.Later(() => PartyPressed?.Invoke(id));
        }
    }
}
