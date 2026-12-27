using Godot;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Model;

namespace Politeconomy.Game.UI;

/// <summary>Уведомления вверху по центру: новые записи журнала страны игрока. Каждое держится несколько секунд.</summary>
public partial class Toasts : VBoxContainer
{
    const int MaxShown = 3;
    const double Lifetime = 8;
    readonly HashSet<JournalEntry> _seen = [];
    IReadOnlyDictionary<string, string> _links = new Dictionary<string, string>();

    /// <summary>Щелчок по уведомлению: экран, о котором оно.</summary>
    public event Action<string>? ScreenRequested;

    /// <summary>links — вид записи журнала и экран, который открывает щелчок по ней.</summary>
    public void Setup(IReadOnlyDictionary<string, string> links)
    {
        _links = links;
        SetAnchorsPreset(LayoutPreset.CenterTop);
        GrowHorizontal = GrowDirection.Both;
        OffsetTop = Hud.Top;
        OffsetLeft = -280;
        OffsetRight = 280;
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 6);
    }

    /// <summary>
    /// Показать новые записи журнала о стране игрока. Первый вызов только запоминает уже бывшие записи. О том, что и так
    /// появилось карточкой слева — новое событие, новая просьба, — строка не всплывает.
    /// </summary>
    public void Feed(WorldSnapshot snapshot, bool silent = false)
    {
        foreach (var e in snapshot.Journal)
        {
            if (!_seen.Add(e) || silent || e.Country != snapshot.PlayerCountry || OnTheLeft(snapshot, e))
                continue;
            Push(e.Text, _links.GetValueOrDefault(e.Kind));
        }
    }

    static bool OnTheLeft(WorldSnapshot snapshot, JournalEntry e) => e.Kind switch
    {
        "event" => snapshot.Events?.Pending.Any(p => p.Date == e.Date && e.Text.StartsWith(p.Title, StringComparison.Ordinal)) == true,
        "agenda" => snapshot.Agenda?.Tasks.Any(t => t.Since == e.Date && e.Text.Contains(t.Title, StringComparison.Ordinal)) == true,
        _ => false,
    };

    public void Push(string text, string? screen = null)
    {
        while (GetChildCount() >= MaxShown)
        {
            var oldest = GetChild(0);
            RemoveChild(oldest);
            oldest.QueueFree();
        }
        var toast = new Toast();
        AddChild(toast);
        toast.Setup(text, Lifetime, screen != null);
        toast.Pressed += () =>
        {
            if (screen != null)
                ScreenRequested?.Invoke(screen);
        };
    }
}
