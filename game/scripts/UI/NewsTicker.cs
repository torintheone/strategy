using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.News;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Последняя новость — карточка в правом нижнем углу: одна фраза, цвет значка — хорошая она или плохая. Новые новости
/// сменяют друг друга (важные — первыми), в затишье карточка листает последние. По умолчанию сюда попадают только важные
/// новости, все — если так выбрано в списке (ImportantOnly). Щелчок раскрывает список новостей.
/// О новом телевыпуске (если он не открылся окном) сообщает она же: щелчок открывает выпуск. Точка на значке —
/// вышел свежий номер газеты, он — в списке новостей.
/// </summary>
public partial class NewsTicker : CardButton
{
    /// <summary>Сколько секунд новость держится, прежде чем её сменит следующая, и через сколько лента начинает листать старые.</summary>
    const double MinShow = 3.5;
    const double IdleShow = 7;
    const int Replay = 6;
    /// <summary>Сколько секунд держится строка о новом телевыпуске.</summary>
    const double AnnounceShow = 12;

    GameData _data = null!;
    Dictionary<string, string> _names = null!;
    HBoxContainer _row = null!;
    GlyphIcon _icon = null!;
    Panel _unread = null!;
    Label _text = null!;
    Politeconomy.Sim.News.Broadcast? _announced;
    Tween? _fade;

    IReadOnlyList<NewsItem> _items = [];
    string? _player;
    readonly List<NewsItem> _queue = [];
    NewsItem? _shown;
    int _lastId;
    int _version = -1;
    int _replay;
    double _since;
    bool _first = true;
    bool _importantOnly = true;

    /// <summary>Щелчок по ленте: раскрыть или свернуть список новостей.</summary>
    public event Action? ListRequested;
    /// <summary>Открыть телевыпуск: щелчок по сообщению о нём.</summary>
    public event Action<int>? BroadcastRequested;

    /// <summary>Выпуск, о котором сейчас сообщает лента (null — лента показывает новость).</summary>
    public Politeconomy.Sim.News.Broadcast? Announced => _announced;

    /// <summary>Показывать только важные новости. После переключения карточка начинает с последней подходящей.</summary>
    public bool ImportantOnly
    {
        get => _importantOnly;
        set
        {
            if (_importantOnly == value)
                return;
            _importantOnly = value;
            _first = true;
            _version = -1;
        }
    }

    /// <summary>Новость, которая сейчас на ленте.</summary>
    public NewsItem? Current => _shown;

    public void Setup(GameData data)
    {
        _data = data;
        _names = data.Countries.Countries.ToDictionary(c => c.Id, c => c.Name, StringComparer.Ordinal);
        SetAnchorsPreset(LayoutPreset.BottomRight);
        GrowHorizontal = GrowDirection.Begin;
        GrowVertical = GrowDirection.Begin;
        (OffsetRight, OffsetBottom, OffsetTop) = (-Hud.Margin, -Hud.Margin, -Hud.Margin - Hud.CardHeight);
        TooltipText = "Новости дома и в мире. Щелчок — список новостей (J).";
        Setup(padH: 22, padV: 8);

        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 14);
        Body.AddChild(line);
        _icon = new GlyphIcon("news", UiTheme.TextPrimary);
        line.AddChild(_icon);
        _unread = new Panel { Position = new Vector2(20, -2), Size = new Vector2(9, 9), Visible = false };
        _unread.AddThemeStyleboxOverride("panel", UiTheme.Box(UiTheme.Accent, null, 5, 0, 0));
        _icon.AddChild(_unread);
        _row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        line.AddChild(_row);
        _text = UiTheme.Text("", 15);
        _text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _text.SizeFlagsVertical = SizeFlags.Fill;
        _text.VerticalAlignment = VerticalAlignment.Center;
        _text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _text.MaxLinesVisible = 2;
        _text.TextOverrunBehavior = TextServer.OverrunBehavior.TrimWordEllipsis;
        // Высоту задаёт карточка, а не длина новости.
        _text.ClipText = true;
        _row.AddChild(_text);
        line.AddChild(new GlyphIcon("right", UiTheme.TextPrimary, 20));
        PassMouse();
        Pressed += () =>
        {
            if (_announced is { } show)
                BroadcastRequested?.Invoke(show.Id);
            else
                ListRequested?.Invoke();
        };
        Display(null);
    }

    /// <summary>Ширина карточки: на узком окне она сжимается, чтобы не упереться в нижнюю панель.</summary>
    public void SetWidth(float width) => OffsetLeft = OffsetRight - width;

    /// <summary>Свежий снимок ленты: новые новости встают в очередь на показ.</summary>
    public void Show(NewsSnapshot news, string? player)
    {
        if (news.Version == _version && player == _player)
            return;
        _version = news.Version;
        _player = player;
        _items = _importantOnly ? news.Items.Where(i => NewsModel.Important(_data.NewsBalance, i)).ToList() : news.Items;
        var newest = news.Items.Count > 0 ? news.Items[^1].Id : 0;
        if (_first || newest < _lastId)
        {
            // Первый снимок или загруженная партия: показываем последнюю новость, старые в очередь не ставим.
            _first = false;
            _queue.Clear();
            _replay = 0;
            _lastId = newest;
            Display(_items.Count > 0 ? _items[^1] : null);
            return;
        }
        foreach (var item in _items)
            if (item.Id > _lastId)
                _queue.Add(item);
        _lastId = newest;
        if (_shown == null && _queue.Count > 0 && _announced == null)
            Next();
    }

    /// <summary>Точка на значке: свежий номер газеты ещё не прочитан.</summary>
    public void SetPaper(bool unread) => _unread.Visible = unread;

    /// <summary>Сообщить о новом выпуске: «Вышел телевыпуск «Итоги месяца»: главный сюжет».</summary>
    public void Announce(Politeconomy.Sim.News.Broadcast show)
    {
        _announced = show;
        _since = 0;
        _icon.SetColor(UiTheme.Accent);
        _text.Text = $"Вышел телевыпуск {Fmt.Quote(show.Show)}: {show.Stories[0].Headline}";
        _text.AddThemeColorOverride("font_color", UiTheme.TextPrimary);
        TooltipText = "Щёлкните, чтобы посмотреть выпуск.";
        FadeIn(0);
    }

    void FadeIn(float from)
    {
        _fade?.Kill();
        _row.Modulate = new Color(1, 1, 1, from);
        _fade = CreateTween();
        _fade.TweenProperty(_row, "modulate:a", 1f, 0.35f);
    }

    public override void _Process(double delta)
    {
        _since += delta;
        if (_announced != null)
        {
            if (_since < AnnounceShow)
                return;
            _announced = null;
            if (_queue.Count == 0)
                Display(_shown);
        }
        if (_queue.Count > 0)
        {
            if (_since >= MinShow)
                Next();
        }
        else if (_since >= IdleShow && _items.Count > 1)
        {
            // Затишье: листаем последние новости от свежих к старым.
            _replay = (_replay + 1) % Math.Min(Replay, _items.Count);
            Display(_items[_items.Count - 1 - _replay], replay: true);
        }
    }

    /// <summary>Следующая из очереди — самая важная; всё, что старше неё, на ленту уже не попадёт (оно есть в списке).</summary>
    void Next()
    {
        var best = _queue[0];
        foreach (var item in _queue)
            if (item.Weight > best.Weight)
                best = item;
        _queue.RemoveAll(i => i.Id <= best.Id);
        _replay = 0;
        Display(best);
    }

    void Display(NewsItem? item, bool replay = false)
    {
        _since = 0;
        _announced = null;
        _shown = item;
        if (item == null)
        {
            _icon.SetColor(UiTheme.TextMuted);
            TooltipText = "Щелчок — список новостей (J).";
            _text.Text = _importantOnly ? "Важных новостей пока нет." : "Пока тихо. Запустите время — новости появятся здесь.";
            _text.AddThemeColorOverride("font_color", UiTheme.TextMuted);
            return;
        }
        var (tag, _, tone) = Describe(_data, _names, item, _player);
        _icon.SetColor(item.Tone is "good" or "bad" ? tone : UiTheme.TextPrimary);
        // О чужой стране без её названия не понять, где это случилось.
        _text.Text = item.Country == null || item.Country == _player || item.Text.Contains(tag, StringComparison.Ordinal) ? item.Text : $"{tag}: {item.Text}";
        _text.AddThemeColorOverride("font_color", UiTheme.TextPrimary);
        TooltipText = $"{tag}, {Fmt.Date(item.Date)}\n{item.Text}\n\nЩелчок — список новостей (J).";
        FadeIn(replay ? 0.35f : 0);
    }

    static Color Good => UiTheme.Good;

    /// <summary>
    /// Как подписать новость: метка («Дома», страна или «Мир»), цвет рубрики и цвет тона (хорошая — зелёный, плохая —
    /// красный, нейтральная — серый).
    /// </summary>
    public static (string Tag, Color Color, Color Tone) Describe(GameData data, Dictionary<string, string> names, NewsItem item, string? player)
    {
        var tag = item.Country == null ? "Мир" : item.Country == player ? "Дома" : names.GetValueOrDefault(item.Country, item.Country);
        var color = data.News.Topic(item.Topic) is { } topic ? UiTheme.Readable(UiTheme.Hex(topic.Color)) : UiTheme.TextSecondary;
        var tone = item.Tone switch { "good" => Good, "bad" => UiTheme.Critical, _ => UiTheme.TextMuted };
        return (tag, color, tone);
    }
}
