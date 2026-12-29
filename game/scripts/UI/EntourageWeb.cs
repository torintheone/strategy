using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Карта отношений: вы в середине, вокруг — люди окружения. Зелёная линия — дружба, красная — вражда; оранжевая рамка — метит на ваше
/// место, синяя — преемник, красная — в заговоре или ушёл в оппозицию. Щелчок по портрету выбирает человека: его линии становятся яркими, остальные гаснут.
/// </summary>
public partial class EntourageWeb : Control
{
    static readonly Vector2 Face = new(46, 58);
    const int FontSize = 14;
    /// <summary>Место одного человека: портрет и две строки под ним.</summary>
    const float NodeHeight = 96;

    GameData _data = null!;
    CountrySnapshot _country = null!;
    EntourageSnapshot? _all;
    readonly List<(AssociateSnapshot Person, Portrait Face, Vector2 At)> _nodes = [];
    Portrait _leader = null!;
    int? _selected;
    int _hover = -1;

    public event Action<int>? Chosen;

    public EntourageWeb()
    {
        CustomMinimumSize = new Vector2(700, 0);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Stop;
        Resized += Place;
    }

    public int Count => _nodes.Count;

    public void Show(GameData data, CountrySnapshot country, EntourageSnapshot all, int? selected)
    {
        (_data, _country, _all, _selected, _hover) = (data, country, all, selected, -1);
        Kit.Clear(this);
        _nodes.Clear();
        _leader = new Portrait { Size = new Vector2(76, 98) };
        _leader.Show(country.Id, country.System, null, country.Government!.Leader);
        AddChild(_leader);
        // По кругу: министры, губернаторы, лидеры партий, ушедшие. Кандидаты на пост ещё не в окружении.
        foreach (var a in all.People.Where(p => p.Kind != "candidate").OrderBy(p => p.Kind switch { "minister" => 0, "governor" => 1, "party" => 2, _ => 3 }))
        {
            var face = new Portrait { Size = Face };
            face.Show(country.Id, country.System, a.Kind == "minister" ? a.Place : "", a.Person);
            AddChild(face);
            _nodes.Add((a, face, Vector2.Zero));
        }
        Place();
    }

    /// <summary>Люди стоят на овале так, чтобы портреты и подписи не наезжали друг на друга.</summary>
    void Place()
    {
        if (_all == null || Size.X < 100)
            return;
        var center = Size / 2;
        var (rx, ry) = (Size.X / 2 - 52, Size.Y / 2 - NodeHeight / 2 - 2);
        const int steps = 720;
        Vector2 Oval(float k) => new(Mathf.Sin(k * Mathf.Tau) * rx, -Mathf.Cos(k * Mathf.Tau) * ry);
        // Подпись шире портрета, а человек выше подписи: шаг меряем местом одного человека, чтобы соседи не наезжали друг на друга.
        static float Step(Vector2 d) => Mathf.Max(Mathf.Abs(d.X) / 92, Mathf.Abs(d.Y) / NodeHeight);
        var length = new float[steps + 1];
        for (var i = 1; i <= steps; i++)
            length[i] = length[i - 1] + Step(Oval((float)i / steps) - Oval((float)(i - 1) / steps));
        for (var n = 0; n < _nodes.Count; n++)
        {
            var want = length[steps] * n / _nodes.Count;
            var i = Array.FindIndex(length, x => x >= want);
            var at = center + Oval((float)i / steps);
            _nodes[n] = _nodes[n] with { At = at };
            _nodes[n].Face.Position = at - new Vector2(Face.X / 2, NodeHeight / 2);
        }
        _leader.Position = center - new Vector2(_leader.Size.X / 2, _leader.Size.Y / 2 + 10);
        QueueRedraw();
    }

    static Vector2 FaceCenter(Vector2 at) => at + new Vector2(0, (Face.Y - NodeHeight) / 2);

    public override void _Draw()
    {
        if (_all == null)
            return;
        var at = _nodes.ToDictionary(n => n.Person.Person.Id, n => FaceCenter(n.At));
        var active = _hover >= 0 ? _nodes[_hover].Person.Person.Id : _selected;
        foreach (var tie in _all.Ties.OrderBy(t => active is { } id && t.Has(id)))
        {
            if (!at.TryGetValue(tie.A, out var a) || !at.TryGetValue(tie.B, out var b))
                continue;
            var bright = active is { } chosen && tie.Has(chosen);
            var color = tie.Friends ? UiTheme.Good : UiTheme.Critical;
            // Линия слегка выгнута к середине: так соседние не сливаются.
            var bend = (a + b) / 2 + (Size / 2 - (a + b) / 2) * 0.35f;
            var points = Enumerable.Range(0, 25).Select(i => a.Lerp(bend, i / 24f).Lerp(bend.Lerp(b, i / 24f), i / 24f)).ToArray();
            DrawPolyline(points, new Color(color, bright ? 1 : active == null ? 0.5f : 0.13f), bright ? 3.2f : 1.8f, true);
        }
        for (var i = 0; i < _nodes.Count; i++)
        {
            var (person, _, place) = _nodes[i];
            var p = person.Person;
            var near = active == null || active == p.Id || _all.Ties.Any(t => t.Has(p.Id) && t.Has(active.Value));
            _nodes[i].Face.Modulate = new Color(1, 1, 1, near ? 1 : 0.45f);
            var frame = new Rect2(place - new Vector2(Face.X / 2, NodeHeight / 2), Face);
            Color? border = p.Id == _selected ? UiTheme.Selected : person.Former != null || Plots(p.Id) ? UiTheme.Critical
                : _all.Heir?.Person == p.Id ? UiTheme.Info : person.Goal == "top" ? UiTheme.Accent : null;
            if (border is { } ring)
                DrawStyleBox(UiTheme.Box(ring, null, 5, 0, 0), frame.Grow(4));
            // Непрозрачная подложка: под погасшим портретом не просвечивают линии и рамка.
            DrawRect(frame, UiTheme.Panel);
            var ink = near ? UiTheme.TextPrimary : UiTheme.TextMuted;
            Caption(EntourageText.Surname(_data, _country.Id, p.Name), place + new Vector2(0, 28), UiTheme.SemiBold, ink);
            Caption(Plots(p.Id) ? "в заговоре" : _all.Heir?.Person == p.Id ? "преемник" : EntourageText.ShortRole(_data, person), place + new Vector2(0, 44), UiTheme.Regular, Plots(p.Id) ? UiTheme.Critical : near ? UiTheme.TextSecondary : UiTheme.TextMuted, 13);
        }
        DrawStyleBox(UiTheme.Box(UiTheme.Panel, UiTheme.PanelBorder, 14, 0, 0), new Rect2(_leader.Position - new Vector2(12, 12), _leader.Size + new Vector2(24, 44)));
        Caption("Вы", _leader.Position + new Vector2(_leader.Size.X / 2, _leader.Size.Y + 20), UiTheme.SemiBold, UiTheme.TextPrimary, 16);
    }

    /// <summary>Вы знаете, что этот человек в заговоре.</summary>
    bool Plots(int person) => _all!.Intrigues.Any(x => x.Kind == Sim.Entourage.Intrigue.Plot && x.Known.Contains(person));

    void Caption(string text, Vector2 at, Font font, Color color, int size = FontSize)
    {
        var width = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        var from = at - new Vector2(width / 2, 0);
        DrawStringOutline(font, from, text, HorizontalAlignment.Left, -1, size, 5, UiTheme.Panel);
        DrawString(font, from, text, HorizontalAlignment.Left, -1, size, color);
    }

    int Under(Vector2 at) => _nodes.FindIndex(n => (n.At - at).Abs() is { X: < 40, Y: < NodeHeight / 2 });

    public override string _GetTooltip(Vector2 atPosition) => Under(atPosition) is var i and >= 0
        ? $"{_nodes[i].Person.Person.Name}\n{EntourageText.Role(_data, _nodes[i].Person, _country.Politics)}\n{_data.Entourage.Goal(_nodes[i].Person.Goal).Name}" : "";

    public override void _Notification(int what)
    {
        if (what == NotificationMouseExit && _hover >= 0)
        {
            _hover = -1;
            QueueRedraw();
        }
    }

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
            var id = _nodes[i].Person.Person.Id;
            AcceptEvent();
            Kit.Later(() => Chosen?.Invoke(id));
        }
    }
}
