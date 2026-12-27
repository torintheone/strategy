using Godot;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Парламент полукругом: каждое место — точка. Если есть партии, места окрашены в их цвета и идут слева направо
/// от левых партий к правым (по экономической оси); без партий — оппозиция слева, правящий блок справа (золотом).
/// Под курсором — чьё это место, щелчок сообщает о партии (<see cref="PartyPressed"/>).
/// Если мест больше тысячи, точки рисуются мельче и реже — важны доли, а не каждое место.
/// </summary>
public partial class ParliamentChart : Control
{
    static Color Ruling => UiTheme.Accent;
    static Color Opposition => UiTheme.Info;
    ParliamentSnapshot? _parliament;
    PoliticsSnapshot? _politics;

    /// <summary>Щелчок по местам партии: её id. Без подписчика места только подсказывают название.</summary>
    public event Action<string>? PartyPressed;

    public ParliamentChart()
    {
        CustomMinimumSize = new Vector2(240, 128);
        MouseFilter = MouseFilterEnum.Pass;
    }

    public void Show(ParliamentSnapshot parliament, PoliticsSnapshot? politics = null)
    {
        if (_parliament == parliament && _politics == politics)
            return;
        (_parliament, _politics) = (parliament, politics);
        QueueRedraw();
    }

    /// <summary>Отрезки полукруга слева направо: сколько мест, каким цветом и чьи они (null — блок без партии).</summary>
    List<(int Seats, Color Color, PartySnapshot? Party, string Name)> Segments(ParliamentSnapshot p)
    {
        if (_politics != null && p.Factions.Count > 0 && p.Factions.All(f => _politics.Party(f.Party) != null))
            return p.Factions
                .Select(f => (f.Seats, Party: _politics.Party(f.Party)!))
                .OrderBy(x => x.Party.Position[0])
                .Select(x => (x.Seats, UiTheme.Hex(x.Party.Color), (PartySnapshot?)x.Party, x.Party.Name))
                .ToList();
        return [(p.Opposition, Opposition, null, "Оппозиция"), (p.Ruling, Ruling, null, "Сторонники власти")];
    }

    /// <summary>Места полукруга слева направо, размер точки и номер отрезка у каждого места.</summary>
    (List<Vector2> Seats, float Dot, List<int> Owners) Layout(ParliamentSnapshot p, IReadOnlyList<int> segments)
    {
        var size = Size;
        var center = new Vector2(size.X / 2, size.Y - 4);
        var outer = Math.Min(size.X / 2 - 4, size.Y - 8);
        var inner = outer * 0.38f;
        var shown = Math.Min(p.Seats, 720);
        // Ряды: в каждом ряду мест пропорционально радиусу; всего мест — shown.
        var rows = Math.Max(2, (int)Math.Round(Math.Sqrt(shown / 9.0)));
        var dr = (outer - inner) / rows;
        var lengths = Enumerable.Range(0, rows).Select(r => inner + (r + 0.5f) * dr).ToArray();
        var total = lengths.Sum();
        var counts = lengths.Select(l => (int)Math.Floor(shown * l / total)).ToArray();
        counts[^1] += shown - counts.Sum();
        var seats = new List<(float Angle, Vector2 Pos)>(shown);
        for (var r = 0; r < rows; r++)
        {
            var radius = lengths[r];
            for (var i = 0; i < counts[r]; i++)
            {
                var a = counts[r] == 1 ? Mathf.Pi / 2 : Mathf.Pi * i / (counts[r] - 1);
                seats.Add((a, center + new Vector2(-Mathf.Cos(a), -Mathf.Sin(a)) * radius));
            }
        }
        seats.Sort((x, y) => x.Angle.CompareTo(y.Angle));
        // Доли отрезков переводятся в показанные места; последний отрезок добирает остаток от округлений.
        var owners = new List<int>(seats.Count);
        for (var s = 0; s < segments.Count; s++)
            owners.AddRange(Enumerable.Repeat(s, (int)Math.Round((double)segments[s] / p.Seats * shown)));
        while (owners.Count < seats.Count)
            owners.Add(segments.Count - 1);
        return (seats.Select(s => s.Pos).ToList(), Math.Clamp(dr * 0.36f, 1.2f, 5f), owners);
    }

    public override void _Draw()
    {
        if (_parliament is not { Seats: > 0 } p)
            return;
        var segments = Segments(p);
        var (seats, dot, owners) = Layout(p, segments.Select(s => s.Seats).ToList());
        for (var i = 0; i < seats.Count; i++)
            DrawCircle(seats[i], dot, segments[owners[i]].Color);
    }

    /// <summary>Чьё место под курсором: ближайшее не дальше 14 px.</summary>
    (int Seats, Color Color, PartySnapshot? Party, string Name)? Under(Vector2 at)
    {
        if (_parliament is not { Seats: > 0 } p)
            return null;
        var segments = Segments(p);
        var (seats, _, owners) = Layout(p, segments.Select(s => s.Seats).ToList());
        var nearest = Enumerable.Range(0, seats.Count).MinBy(i => seats[i].DistanceSquaredTo(at));
        return seats[nearest].DistanceTo(at) <= 14 ? segments[owners[nearest]] : null;
    }

    public override string _GetTooltip(Vector2 atPosition) => Under(atPosition) is { } s
        ? $"{s.Name}: {Fmt.Plural(s.Seats, "место", "места", "мест")} из {Fmt.Number(_parliament!.Seats, 0)}" : "";

    public override void _GuiInput(InputEvent e)
    {
        if (PartyPressed == null)
            return;
        if (e is InputEventMouseMotion motion)
            MouseDefaultCursorShape = Under(motion.Position)?.Party != null ? CursorShape.PointingHand : CursorShape.Arrow;
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } click && Under(click.Position)?.Party is { } party)
        {
            AcceptEvent();
            Kit.Later(() => PartyPressed?.Invoke(party.Id));
        }
    }
}
