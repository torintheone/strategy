using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;
using Politeconomy.Sim.Voice;

namespace Politeconomy.Game.UI;

/// <summary>
/// Событие в вашей стране: иллюстрация (у крупных событий), министр-докладчик с портретом, что случилось и почему именно сейчас, варианты решения —
/// у каждого написано, что будет. Закрытый вариант объясняет, чего для него не хватает. Если не решить в срок,
/// сработает вариант по умолчанию. Если озвучка включена, ведущая называет, что это за новость.
/// </summary>
public partial class EventDialog : ModalDialog
{
    /// <summary>Номер события и выбранный вариант.</summary>
    public event Action<int, string>? Decided;

    const string ImageFolder = "res://assets/events/";

    /// <summary>Показана ли иллюстрация у последнего события (для дымового теста).</summary>
    public bool ImageShown { get; private set; }

    GameData _data = null!;

    /// <summary>Голос игры: называет вид события.</summary>
    public Narrator? Narrator { get; set; }

    public void Setup(GameData data)
    {
        _data = data;
        InitDialog(760);
    }

    public void Show(PendingEventSnapshot e)
    {
        Title.Text = e.Title;
        Subtitle.Text = $"{e.Category} · {Fmt.Date(e.Date)} · решить до {Fmt.Date(e.Deadline)}";
        Subtitle.Visible = true;
        ClearContent();

        // Иллюстрация события (если есть) и под ней — цветная полоса категории.
        var picture = e.Image != null && ResourceLoader.Exists(ImageFolder + e.Image + ".webp")
            ? ResourceLoader.Load<Texture2D>(ImageFolder + e.Image + ".webp") : null;
        ImageShown = picture != null;
        if (picture != null)
            Content.AddChild(new TextureRect
            {
                Texture = picture, CustomMinimumSize = new Vector2(0, 210), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = MouseFilterEnum.Ignore,
                TextureFilter = TextureFilterEnum.LinearWithMipmaps,
            });
        var stripe = new ColorRect { Color = UiTheme.Hex(e.Color), CustomMinimumSize = new Vector2(0, 3), MouseFilter = MouseFilterEnum.Ignore };
        Content.AddChild(stripe);

        var report = new HBoxContainer();
        report.AddThemeConstantOverride("separation", 14);
        Content.AddChild(report);
        var portrait = new Portrait { CustomMinimumSize = new Vector2(90, 118), SizeFlagsVertical = SizeFlags.ShrinkBegin };
        if (e.Reporter is { } who)
            portrait.Show(e.Country, e.ReporterRole, who.Female, who.Age, who.Id);
        report.AddChild(portrait);
        var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", 4);
        report.AddChild(column);
        if (e.Reporter is { } reporter)
            column.AddChild(UiTheme.Text($"Докладывает: {e.ReporterPost.ToLowerInvariant()} {reporter.Name}", 12, UiTheme.Medium, UiTheme.Accent));
        column.AddChild(Line(e.Text, 15, UiTheme.TextPrimary));
        if (e.Why.Count > 0)
            column.AddChild(Line("Почему сейчас: " + string.Join("; ", e.Why) + ".", 12, UiTheme.TextMuted));

        foreach (var option in e.Options)
            Content.AddChild(Card(e, option));
        ClearButtons();
        AddButton("Решить позже", false, () => Visible = false);
        Visible = true;
        if (_data.Events.Event(e.Event) is { } record)
            Narrator?.SayLine(this, VoiceLines.Event(record.Category));
    }

    Control Card(PendingEventSnapshot e, EventOptionSnapshot option)
    {
        // Карточка, а не кнопка: её высота следует за текстом.
        var normal = UiTheme.Box(UiTheme.Tint(0.04f), UiTheme.Hairline, 10, 14, 8);
        var hover = UiTheme.Box(new Color(UiTheme.Accent, 0.12f), UiTheme.Accent, 10, 14, 8);
        var card = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
        card.AddThemeStyleboxOverride("panel", normal);
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 1);
        card.AddChild(column);
        var name = UiTheme.Text(option.Name + (option.Default ? "  ·  сработает само, если не решить в срок" : ""), 15, UiTheme.SemiBold,
            option.Enabled ? UiTheme.TextPrimary : UiTheme.TextMuted);
        name.MouseFilter = MouseFilterEnum.Ignore;
        name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        column.AddChild(name);
        column.AddChild(Passive(Line(option.Text, 13, UiTheme.TextSecondary)));
        if (!option.Enabled)
        {
            column.AddChild(Passive(Line(option.Reason ?? "Сейчас этот вариант недоступен.", 12, UiTheme.Critical)));
            return card;
        }
        column.AddChild(Passive(Line(string.Join(". ", option.Consequences) + ".", 12, UiTheme.TextMuted)));
        card.MouseDefaultCursorShape = CursorShape.PointingHand;
        card.MouseEntered += () => card.AddThemeStyleboxOverride("panel", hover);
        card.MouseExited += () => card.AddThemeStyleboxOverride("panel", normal);
        card.GuiInput += input =>
        {
            if (input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                return;
            Visible = false;
            Decided?.Invoke(e.Id, option.Id);
        };
        return card;
    }

    static Label Passive(Label label)
    {
        label.MouseFilter = MouseFilterEnum.Ignore;
        return label;
    }
}
