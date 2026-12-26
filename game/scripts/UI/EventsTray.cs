using Godot;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>Решения, которые ждут игрока: карточки под названием страны — картинка, что случилось и до какого дня решить. Щелчок открывает окно события.</summary>
public partial class EventsTray : VBoxContainer
{
    const string ImageFolder = "res://assets/events/";
    /// <summary>Столько карточек видно сразу; остальные — по кнопке «Ещё».</summary>
    const int Limit = 3;

    public event Action<int>? Chosen;

    string _shown = "";
    bool _all;
    IReadOnlyList<PendingEventSnapshot> _pending = [];

    public void Setup()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 10);
        Visible = false;
    }

    public void Show(IReadOnlyList<PendingEventSnapshot>? pending)
    {
        var key = pending == null ? "" : string.Join("|", pending.Select(p => $"{p.Id}/{p.Deadline}"));
        if (key == _shown)
            return;
        _shown = key;
        _pending = pending?.OrderBy(p => p.Deadline).ToList() ?? [];
        if (_pending.Count <= Limit)
            _all = false;
        Rebuild();
    }

    void Rebuild()
    {
        foreach (var child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }
        Visible = _pending.Count > 0;
        foreach (var e in _all ? _pending : _pending.Take(Limit))
            AddChild(Card(e));
        if (_pending.Count <= Limit)
            return;
        var more = new Button { Text = _all ? "Свернуть" : $"Ещё {Fmt.Plural(_pending.Count - Limit, "решение", "решения", "решений")}", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 40) };
        more.AddThemeStyleboxOverride("normal", UiTheme.Card(14));
        more.Pressed += () =>
        {
            _all = !_all;
            Rebuild();
        };
        AddChild(more);
    }

    CardButton Card(PendingEventSnapshot e)
    {
        var id = e.Id;
        var card = new CardButton { Floor = new Vector2(0, 76), TooltipText = $"{e.Category}. Событие ждёт вашего решения. Если не решить в срок, сработает вариант по умолчанию." };
        card.Setup(padH: 10, padV: 9);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        card.Body.AddChild(row);
        if (e.Image != null && ResourceLoader.Exists(ImageFolder + e.Image + ".webp"))
            row.AddChild(new Picture(ResourceLoader.Load<Texture2D>(ImageFolder + e.Image + ".webp")));
        else
        {
            // Картинки нет — полоса цвета рубрики.
            var stripe = new Panel { CustomMinimumSize = new Vector2(5, 0) };
            stripe.AddThemeStyleboxOverride("panel", UiTheme.Box(UiTheme.Hex(e.Color), null, 2, 0, 0));
            row.AddChild(stripe);
        }
        var text = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        text.AddThemeConstantOverride("separation", 1);
        row.AddChild(text);
        var title = UiTheme.Text(e.Title, 17, UiTheme.SemiBold);
        title.ClipText = true;
        title.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        text.AddChild(title);
        text.AddChild(UiTheme.Text($"Решить до {Fmt.DayMonth(e.Deadline)}", 15, null, UiTheme.Critical));
        card.PassMouse();
        card.Pressed += () => Chosen?.Invoke(id);
        return card;
    }

    /// <summary>Квадратная миниатюра со скруглёнными углами.</summary>
    partial class Picture : Panel
    {
        public Picture(Texture2D texture)
        {
            CustomMinimumSize = new Vector2(56, 56);
            SizeFlagsVertical = SizeFlags.ShrinkCenter;
            ClipChildren = ClipChildrenMode.Only;
            AddThemeStyleboxOverride("panel", UiTheme.Box(Colors.White, null, 10, 0, 0));
            var image = new TextureRect
            {
                Texture = texture, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                TextureFilter = TextureFilterEnum.LinearWithMipmaps,
            };
            image.SetAnchorsPreset(LayoutPreset.FullRect);
            AddChild(image);
        }
    }
}
