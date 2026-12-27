using Godot;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Экран «Население»: слева — «Сколько нас», «Доходы» и группы населения, справа — выбранное. Всё в людях и деньгах:
/// страна из ста человечков, доход в месяц в валюте на выбор, полосы вместо таблиц.
/// </summary>
public partial class PopulationScreen : SheetScreen
{
    public const string Overview = "overview";
    public const string Incomes = "incomes";

    GameData _data = null!;
    VBoxContainer _list = null!;
    VBoxContainer _page = null!;
    ScrollContainer _pageScroll = null!;
    string? _countryId;
    /// <summary>Что открыто справа: overview, incomes или id группы населения (classes.json).</summary>
    string _open = Overview;
    string? _shown;
    WorldSnapshot? _world;
    CountrySnapshot _country = null!;
    bool _player;
    Money _money = new("USD", "$", 1);

    public event Action<string, string, string>? LawRequested;
    /// <summary>Страна и группа интересов, которую открыть на соседнем экране.</summary>
    public event Action<string, string>? GroupRequested;
    /// <summary>Игрок сменил валюту сумм.</summary>
    public event Action? CurrencyChosen;

    public string? CountryId => _countryId;

    public void Setup(GameData data)
    {
        _data = data;
        InitSheet(data, "population");
        var split = Split();
        split.AddChild(Kit.Scroll(360, 1, out _list));
        split.AddChild(new VSeparator());
        _pageScroll = Kit.Scroll(0, 16, out _page);
        split.AddChild(_pageScroll);
    }

    public void ShowCountry(string countryId, WorldSnapshot snapshot)
    {
        _countryId = countryId;
        _shown = null;
        Appear(() => Refresh(snapshot));
    }

    /// <summary>Открыть страницу: overview, incomes или группу населения по id.</summary>
    public void Open(string page)
    {
        _open = page;
        _pageScroll.ScrollVertical = 0;
        Render();
    }

    /// <summary>Люди меняются раз в месяц, законы — когда их примут или начнут готовить: чаще экран не перерисовывается.</summary>
    public void Refresh(WorldSnapshot snapshot)
    {
        if (_countryId == null || !snapshot.Countries.TryGetValue(_countryId, out var country))
            return;
        var player = snapshot.PlayerCountry == _countryId;
        var signature = $"{snapshot.Date:yyyy-MM}|{player}|{country.Incomes?.Average}|{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(country.Laws)}";
        if (signature == _shown)
            return;
        (_shown, _world, _country, _player) = (signature, snapshot, country, player);
        var name = _data.Countries.Countries.First(c => c.Id == _countryId).ShortName;
        Info = $"{name}: {Fmt.People(country.Stat("population")?.Value ?? 0)} человек" + (player ? "" : ". Это не ваша страна, можно только смотреть");
        RefreshCurrency();
    }

    /// <summary>Пересчитать деньги в выбранную валюту.</summary>
    public void RefreshCurrency()
    {
        if (_world == null || _countryId == null)
            return;
        _money = Money.Of(_data, _world.ExchangeRates, _world.Currencies[_countryId].Code, GameSettings.Currency);
        Render();
    }

    void Render()
    {
        if (_world == null || _country.Classes is not { Count: > 0 } classes || _country.Incomes is not { } incomes)
            return;
        if (_open is not (Overview or Incomes) && classes.All(c => c.Id != _open))
            _open = Overview;
        RenderList(classes);
        Kit.Clear(_page);
        if (_open == Overview)
            RenderOverview(classes);
        else if (_open == Incomes)
            RenderIncomes(classes, incomes);
        else
            RenderClass(Record(_open), classes.First(c => c.Id == _open), incomes);
    }

    void RenderList(IReadOnlyList<ClassSnapshot> classes)
    {
        Kit.Clear(_list);
        _list.AddChild(Kit.ListRow("Сколько нас", () => Open(Overview), _open == Overview));
        _list.AddChild(Kit.ListRow("Доходы", () => Open(Incomes), _open == Incomes));
        _list.AddChild(new HSeparator());
        var caption = Kit.Row(0);
        caption.AddChild(new Control { CustomMinimumSize = new Vector2(12, 0) });
        caption.AddChild(Kit.Line("Группы населения и их настроение", Kit.Note, UiTheme.TextMuted));
        _list.AddChild(caption);
        foreach (var c in classes.OrderByDescending(c => c.Size))
        {
            var r = Record(c.Id);
            _list.AddChild(Kit.ListRow(r.ShortName ?? r.Name, () => Open(r.Id), _open == r.Id, PeopleText.Mood(c.Satisfaction), ClassTable.MoodColor(c.Satisfaction), r.Color));
        }
    }

    ClassRecord Record(string id) => _data.Classes.Classes.First(c => c.Id == id);

    double Stat(string id) => _country.Stat(id)?.Value ?? 0;

    // --- Деньги: в снимке доход — доллары по ППС в год; на экране — деньги в месяц в выбранной валюте.

    string Monthly(double income) => _money.Exact(Rounded(income));

    /// <summary>Доход в месяц в местных единицах, до трёх значащих цифр в выбранной валюте: точнее модель не знает.</summary>
    double Rounded(double income)
    {
        var value = _country.Incomes!.Rate > 0 ? income / _country.Incomes.Rate / 12 * _money.PerUnit : 0;
        if (value <= 0)
            return 0;
        var step = Math.Pow(10, Math.Floor(Math.Log10(value)) - 2);
        return Math.Round(value / step) * step / _money.PerUnit;
    }

    /// <summary>Перемена за год (в первый год — с начала игры) с поправкой на цены: слова и цвет.</summary>
    (string Text, Color? Color) YearChange(double now, double ago)
    {
        var since = _country.Incomes!.Years.Count > 1 ? "за год" : "с начала игры";
        var change = ago > 0 ? (now / ago - 1) * 100 : 0;
        return Math.Abs(change) < 0.05 ? ($"{since} не изменился", null)
            : ($"{Fmt.Value("percent_signed", change)} {since}, с учётом цен", change > 0 ? UiTheme.Good : UiTheme.Critical);
    }

    /// <summary>Главное число, под которым цветом выделено только пояснение.</summary>
    static Control Fact(string name, string value, string note, Color? color, string tooltip)
    {
        var column = Kit.Column(0);
        column.AddChild(Kit.Line(name, Kit.Note, UiTheme.TextMuted));
        column.AddChild(Kit.Line(value, 24, null, UiTheme.SemiBold));
        column.AddChild(Kit.Line(note, Kit.Note, color ?? UiTheme.TextSecondary));
        foreach (var child in column.GetChildren().OfType<Label>())
            child.TooltipText = tooltip;
        return column;
    }

    /// <summary>Строка с полосой: цветная точка, название, полоса, значение.</summary>
    static HBoxContainer BarRow(string name, double share, Color color, string value, float nameWidth, float valueWidth, string? dot = null, bool track = false, Color? valueColor = null)
    {
        var row = Kit.Row(12);
        if (dot != null)
            row.AddChild(Kit.Dot(dot));
        var label = Kit.Line(name, Kit.Body);
        (label.CustomMinimumSize, label.SizeFlagsHorizontal) = (new Vector2(nameWidth, 0), SizeFlags.Fill);
        row.AddChild(label);
        row.AddChild(new ShareBar(share, color, track));
        row.AddChild(Kit.Value(value, valueColor, Kit.Body, valueWidth));
        return row;
    }

    /// <summary>График по годам или строка о том, что он появится позже.</summary>
    static void Chart(VBoxContainer box, string title, IReadOnlyList<(string, double)> points, string format, string? unit, bool lastIsNow)
    {
        box.AddChild(Kit.Heading(title));
        if (points.Count < 2)
        {
            box.AddChild(Kit.Muted("График появится через год игры."));
            return;
        }
        var chart = new LineChart { CustomMinimumSize = new Vector2(0, 170), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        chart.Show(points, format, unit, UiTheme.Info, lastIsNow);
        box.AddChild(chart);
    }

    static string Year(int year) => year.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
