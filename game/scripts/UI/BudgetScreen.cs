using Godot;
using Politeconomy.Sim.Budget;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Экран бюджета страны игрока в точных суммах: слева группы доходов и расходов столбиками, справа статьи выбранной
/// группы — ползунок и поле, куда можно набрать сумму. В социальной группе — ещё и выплаты людям: пенсия и пособия
/// в месяц. Валюту выбирают наверху. Осенью редактируется проект на следующий год, в остальное время — поправки.
/// </summary>
public partial class BudgetScreen : CardPanel
{
    GameData _data = null!;
    Label _title = null!;
    Label _headline = null!;
    Label _status = null!;
    Label _notPlayer = null!;
    Control _content = null!;
    CurrencyPicker _currency = null!;
    Label _revenueTitle = null!;
    Label _spendingTitle = null!;
    Label _interest = null!;
    HFlowContainer _classes = null!;
    Label _forecast = null!;
    Button _submit = null!;
    Button _discard = null!;

    BudgetSnapshot? _shown;
    WorldSnapshot? _world;
    BudgetSheet? _sheet;
    Money _money = new("USD", "$", 1);
    (double Scale, string Name) _unit = (1, "$");
    int _classesVersion = -1;
    /// <summary>Через сколько секунд отправить изменения: пока ползунок ведут, прогноз не считается на каждый пиксель.</summary>
    double _pending = -1;
    /// <summary>Изменения отправлены, но снимок с ними ещё не пришёл: до него (или до истечения срока) суммы не перечитываются.</summary>
    double _waiting = -1;
    int _sentVersion = -1;

    public event Action? Closed;
    public event Action<string, double[], double[], double?[]>? Edited;
    public event Action<string>? AmendmentSubmitted;
    public event Action<string>? AmendmentDiscarded;
    public event Action<string, double?>? RateChosen;
    /// <summary>Игрок сменил валюту сумм.</summary>
    public event Action? CurrencyChosen;
    /// <summary>Нажата вкладка «Законы».</summary>
    public event Action<string>? ScreenRequested;

    public void Setup(GameData data)
    {
        _data = data;
        Hud.PlaceSheet(this, 700);
        MouseFilter = MouseFilterEnum.Stop;
        InitCard(padH: 32, padV: 22);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        Body.AddChild(column);
        column.AddChild(Header());
        _status = Wrapped("", 14, UiTheme.TextSecondary);
        column.AddChild(_status);
        _notPlayer = Wrapped("Бюджет можно менять только в своей стране. Выберите страну на карте и нажмите «Играть за эту страну».", 15, UiTheme.TextSecondary);
        column.AddChild(_notPlayer);

        var columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 36);
        column.AddChild(columns);
        _content = columns;
        columns.AddChild(Overview());
        columns.AddChild(Details());
        SelectGroup("social");
    }

    Control Header()
    {
        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 20);
        var tabs = TabRow.Section(_data, "budget");
        tabs.Chosen += id => ScreenRequested?.Invoke(id);
        header.AddChild(tabs);
        _title = UiTheme.Text("", 18);
        _title.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        header.AddChild(_title);
        _headline = UiTheme.Text("", 17, UiTheme.Medium);
        _headline.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _headline.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _headline.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        header.AddChild(_headline);
        _currency = new CurrencyPicker(_data) { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        _currency.Chosen += () => CurrencyChosen?.Invoke();
        header.AddChild(_currency);
        var close = new IconButton("close") { TooltipText = "Закрыть (Esc)" };
        close.Pressed += () => Closed?.Invoke();
        header.AddChild(close);
        return header;
    }

    static Label Wrapped(string text, int size, Color? color = null)
    {
        var label = UiTheme.Text(text, size, null, color);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }

    public void Open(WorldSnapshot snapshot)
    {
        var appearing = !Visible;
        Visible = true;
        _pending = _waiting = -1;
        Refresh(snapshot);
        if (appearing)
            AnimateIn(new Vector2(0, 0.1f), 0.2f, 0.985f);
    }

    public override void _Process(double delta)
    {
        if (_waiting > 0)
            _waiting -= delta;
        if (_pending > 0 && (_pending -= delta) <= 0)
            Send();
        ProcessRate(delta);
    }

    void Send()
    {
        _pending = -1;
        if (_shown == null || _sheet == null)
            return;
        (_sentVersion, _waiting) = (_shown.Version, 2);
        Edited?.Invoke(_shown.Country, _sheet.Spending.ToArray(), _sheet.Taxes.ToArray(), _sheet.Payments.ToArray());
    }

    /// <summary>Игрок поменял сумму: показать сразу, отправить чуть позже.</summary>
    void Touch()
    {
        _pending = 0.35;
        ShowSums();
    }

    public void Refresh(WorldSnapshot snapshot)
    {
        var b = snapshot.Budget;
        _notPlayer.Visible = b == null;
        _content.Visible = _status.Visible = _currency.Visible = b != null;
        if (b == null)
        {
            _title.Text = "";
            _headline.Text = "";
            return;
        }
        if (_shown?.Country != b.Country)
            (_pending, _waiting, _classesVersion) = (-1, -1, -1);
        (_shown, _world) = (b, snapshot);
        _title.Text = _data.Countries.Countries.First(c => c.Id == b.Country).ShortName;
        _status.Text = Status(b);
        if (_sheet == null || (_pending <= 0 && (_waiting <= 0 || b.Version != _sentVersion)))
        {
            _waiting = -1;
            _sheet = new BudgetSheet(_data, b);
        }
        ShowForecast(b);
        RefreshRate(b);
        RefreshCurrency();
    }

    /// <summary>Пересчитать суммы в выбранную валюту.</summary>
    public void RefreshCurrency()
    {
        if (_world == null || _shown == null || _sheet == null)
            return;
        _currency.Sync();
        _money = Money.Of(_data, _world.ExchangeRates, _world.Currencies[_shown.Country].Code, GameSettings.Currency);
        _unit = _money.Unit(_shown.SpendingShare.Sum() * _shown.Gdp);
        ShowSums();
    }

    static string Status(BudgetSnapshot b)
    {
        var text = b.Stage switch
        {
            "draft" => $"Проект на {b.DraftYear} год. Парламент проголосует {Fmt.Date(b.NextVote!.Value)} — до этого суммы можно менять.",
            "rejected" => $"Парламент отклонил проект на {b.DraftYear} год. Новое голосование {Fmt.Date(b.NextVote!.Value)}: измените суммы, чтобы найти поддержку.",
            "passed" => $"Бюджет на {b.DraftYear} год принят и вступит в силу 1 января.",
            "failed" => $"Бюджет на {b.DraftYear} год не принят: с 1 января страна будет жить по прошлогоднему.",
            _ => b.AmendVote is { } when
                ? $"Поправки внесены в парламент, голосование {Fmt.Date(when)}."
                : "Действующий бюджет, суммы за год. Изменения нужно внести в парламент. Проект на следующий год появится в сентябре.",
        };
        return b.LastResult is { } last ? text + " Последнее решение: " + last : text;
    }
}
