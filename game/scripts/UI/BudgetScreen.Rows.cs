using Godot;
using Politeconomy.Sim.Budget;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>Столбики групп, статьи выбранной группы, выплаты людям и прогноз на экране бюджета.</summary>
public partial class BudgetScreen
{
    readonly record struct Group(BudgetGroupRecord Record, bool Spending, BudgetGroupBar Bar, VBoxContainer Box, List<(int Index, BudgetRow Row)> Rows);

    readonly List<Group> _groups = new();
    readonly List<BudgetRow> _payments = new();
    readonly ButtonGroup _barGroup = new();
    Label _groupTitle = null!;
    Label _paymentsCaption = null!;
    Label _otherSocial = null!;
    readonly List<Label> _itemCaptions = new();
    VBoxContainer _rowsBox = null!;
    Control _rateBox = null!;
    HSlider _rate = null!;
    Label _rateValue = null!;
    double _ratePending = -1;
    bool _syncingRate;

    /// <summary>Левая половина: столбики доходов и расходов, проценты по долгу и ключевая ставка.</summary>
    Control Overview()
    {
        var box = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.05f };
        box.AddThemeConstantOverride("separation", 10);
        var charts = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        charts.AddThemeConstantOverride("separation", 28);
        box.AddChild(charts);
        charts.AddChild(Chart(out _revenueTitle, spending: false));
        charts.AddChild(Chart(out _spendingTitle, spending: true));
        _interest = Wrapped("", 14, UiTheme.TextSecondary);
        box.AddChild(_interest);

        var rate = new VBoxContainer();
        rate.AddThemeConstantOverride("separation", 4);
        _rateBox = rate;
        box.AddChild(rate);
        rate.AddChild(new HSeparator());
        var row = new HBoxContainer
        {
            TooltipText = "Центробанк подчинён правительству: ставку задаёте вы. Низкая разгоняет экономику и инфляцию, высокая — гасит обе.",
            MouseFilter = MouseFilterEnum.Pass,
        };
        row.AddThemeConstantOverride("separation", 12);
        rate.AddChild(row);
        row.AddChild(UiTheme.Text("Ключевая ставка", 15, UiTheme.Medium));
        _rate = new HSlider
        {
            MinValue = 0, MaxValue = 40, Step = 0.25, CustomMinimumSize = new Vector2(120, 24), FocusMode = FocusModeEnum.None,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter, Scrollable = false,
        };
        _rate.ValueChanged += _ =>
        {
            if (!_syncingRate)
                _ratePending = 0.4;
            ShowRate();
        };
        row.AddChild(_rate);
        _rateValue = UiTheme.Text("", 15, UiTheme.Numbers);
        row.AddChild(_rateValue);
        var auto = new Button { Text = "Пусть решает центробанк", FocusMode = FocusModeEnum.None };
        auto.Pressed += () =>
        {
            if (_shown != null)
                RateChosen?.Invoke(_shown.Country, null);
        };
        row.AddChild(auto);
        return box;
    }

    Control Chart(out Label title, bool spending)
    {
        var box = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", 6);
        title = UiTheme.Text("", 17, UiTheme.SemiBold);
        box.AddChild(title);
        var bars = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        bars.AddThemeConstantOverride("separation", 4);
        box.AddChild(bars);
        foreach (var record in spending ? _data.Budget.SpendingGroups : _data.Budget.RevenueGroups)
        {
            var bar = new BudgetGroupBar(record.Name, spending ? UiTheme.Accent : UiTheme.Info, _barGroup);
            bar.Pressed += () => SelectGroup(record.Id, spending);
            bars.AddChild(bar);
            _groups.Add(new Group(record, spending, bar, new VBoxContainer(), new List<(int, BudgetRow)>()));
        }
        return box;
    }

    /// <summary>Правая половина: статьи выбранной группы, отношение классов, прогноз и кнопки.</summary>
    Control Details()
    {
        var box = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", 8);
        _groupTitle = UiTheme.Text("", 17, UiTheme.SemiBold);
        box.AddChild(_groupTitle);
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        box.AddChild(scroll);
        var margin = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        margin.AddThemeConstantOverride("margin_right", 10);
        scroll.AddChild(margin);
        _rowsBox = new VBoxContainer();
        margin.AddChild(_rowsBox);
        foreach (var group in _groups)
            BuildGroup(group);

        _classes = new HFlowContainer();
        _classes.AddThemeConstantOverride("h_separation", 6);
        _classes.AddThemeConstantOverride("v_separation", 6);
        box.AddChild(_classes);
        _forecast = Wrapped("", 15);
        box.AddChild(_forecast);
        var actions = new HBoxContainer();
        actions.AddThemeConstantOverride("separation", 10);
        box.AddChild(actions);
        _submit = new Button { Text = "Внести в парламент", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(240, 44), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        UiTheme.Primary(_submit, 12, 14, 8);
        _submit.Pressed += () =>
        {
            if (_shown == null)
                return;
            // Последняя сумма могла ещё не уйти в модель.
            if (_pending > 0)
                Send();
            AmendmentSubmitted?.Invoke(_shown.Country);
        };
        actions.AddChild(_submit);
        _discard = new Button { Text = "Отменить", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(120, 44) };
        _discard.Pressed += () =>
        {
            if (_shown == null)
                return;
            _pending = _waiting = -1;
            AmendmentDiscarded?.Invoke(_shown.Country);
        };
        actions.AddChild(_discard);
        return box;
    }

    void BuildGroup(Group group)
    {
        group.Box.AddThemeConstantOverride("separation", 2);
        group.Box.Visible = false;
        _rowsBox.AddChild(group.Box);
        var ids = group.Spending ? _data.Budget.Spending.Select(s => (s.Id, s.Name)).ToList() : _data.Budget.Revenues.Select(r => (r.Id, r.Name)).ToList();
        if (group.Spending && group.Record.Items.Contains("social"))
        {
            _paymentsCaption = Caption(group.Box);
            for (var i = 0; i < _data.Budget.Payments.Count; i++)
            {
                var index = i;
                var row = new BudgetRow(_data.Budget.Payments[i].Name);
                row.Changed += value =>
                {
                    _sheet?.SetPayment(index, value / _money.PerUnit);
                    Touch();
                };
                group.Box.AddChild(row);
                _payments.Add(row);
            }
            _otherSocial = UiTheme.Text("", 13, null, UiTheme.TextSecondary);
            group.Box.AddChild(_otherSocial);
            group.Box.AddChild(new Control { CustomMinimumSize = new Vector2(0, 8) });
        }
        _itemCaptions.Add(Caption(group.Box));
        foreach (var id in group.Record.Items)
        {
            var k = ids.FindIndex(x => x.Id == id);
            var row = new BudgetRow(ids[k].Name);
            row.Changed += value =>
            {
                var amount = value * _unit.Scale / _money.PerUnit;
                if (group.Spending)
                    _sheet?.SetOutlay(k, amount);
                else
                    _sheet?.SetRevenue(k, amount);
                Touch();
            };
            group.Box.AddChild(row);
            group.Rows.Add((k, row));
        }
    }

    static Label Caption(Container box)
    {
        var label = UiTheme.Text("", 13, UiTheme.SemiBold, UiTheme.AccentStrong);
        box.AddChild(label);
        return label;
    }

    /// <summary>Открыть статьи группы.</summary>
    public void SelectGroup(string id, bool spending = true)
    {
        foreach (var group in _groups)
        {
            var on = group.Record.Id == id && group.Spending == spending;
            group.Box.Visible = on;
            group.Bar.SetPressedNoSignal(on);
            if (!on)
                continue;
            _groupTitle.Text = group.Record.Name;
        }
    }

    /// <summary>Набрать размер выплаты за игрока (0 — пенсия) — для дымового теста и кадров.</summary>
    public void EnterPayment(int index, string text) => _payments[index].Enter(text);

    void ShowSums()
    {
        if (_sheet is not { } s || _shown is not { } b)
            return;
        double Units(double amount) => amount * _money.PerUnit / _unit.Scale;
        var sums = _groups.Select(g => g.Rows.Sum(r => g.Spending ? s.Outlay(r.Index) : s.Revenue(r.Index))).ToList();
        var top = Math.Max(1e-9, sums.Max());
        for (var i = 0; i < _groups.Count; i++)
        {
            var g = _groups[i];
            g.Bar.Show(_money.Big(sums[i]), sums[i] / top);
            _itemCaptions[i].Text = $"{(g.Spending ? "Статьи" : "Сборы")}, {_unit.Name} в год";
            foreach (var (k, row) in g.Rows)
                if (g.Spending)
                    row.Show(Units(s.Outlay(k)), Units(s.OutlayNow(k)), Units(s.OutlayMin(k)), Units(s.OutlayMax(k)));
                else
                    row.Show(Units(s.Revenue(k)), Units(s.RevenueNow(k)), Units(s.RevenueMin(k)), Units(s.RevenueMax(k)));
        }
        _paymentsCaption.Text = $"Выплаты людям, {_money.Symbol} в месяц каждому";
        for (var i = 0; i < _payments.Count && i < b.Payments.Count; i++)
        {
            var recipients = b.Payments[i].Recipients;
            _payments[i].Show(s.Payment(i) * _money.PerUnit, s.PaymentNow(i) * _money.PerUnit, 0, s.PaymentMax(i) * _money.PerUnit,
                $"{_data.Budget.Payments[i].Recipients}: {Fmt.People(recipients)}");
        }
        _otherSocial.Text = $"Льготы, уход и помощь с жильём из той же статьи: {_money.Big(s.OtherSocial)} в год";

        string Share(double amount) => Fmt.Value("percent", amount / s.Gdp * 100) + Fmt.Nbsp + "ВВП";
        _revenueTitle.Text = $"Доходы {_money.Big(s.TotalRevenue)}";
        _revenueTitle.TooltipText = Share(s.TotalRevenue);
        _spendingTitle.Text = $"Расходы {_money.Big(s.TotalOutlay)}";
        _spendingTitle.TooltipText = Share(s.TotalOutlay);
        _interest.Text = $"Ещё проценты по долгу: {_money.Big(s.Interest)} в год. Суммы — в нынешних ценах: статьи растут вместе с экономикой, " +
                         "а назначенные вами выплаты — 1 января на инфляцию.";
        var balance = s.Balance;
        var changed = Math.Abs(balance - s.BalanceNow) > 0.0005 * s.Gdp;
        _headline.Text = $"{(balance < 0 ? "Дефицит" : "Профицит")} {_money.Big(Math.Abs(balance))}, {Share(Math.Abs(balance))}" +
                         (changed ? $". Сейчас {(s.BalanceNow < 0 ? "дефицит" : "профицит")} {_money.Big(Math.Abs(s.BalanceNow))}" : "");
        _headline.AddThemeColorOverride("font_color", balance < -0.05 * s.Gdp ? UiTheme.Critical : UiTheme.TextPrimary);
    }

    void ShowForecast(BudgetSnapshot b)
    {
        var amending = b.DraftYear == 0 && b.Amending && b.AmendVote == null;
        _submit.Visible = _discard.Visible = amending;
        if (_classesVersion == b.Version)
            return;
        _classesVersion = b.Version;
        foreach (var child in _classes.GetChildren())
            child.QueueFree();
        if (b.Forecast is not { } f)
        {
            _forecast.Text = "Измените любую сумму — здесь появится прогноз: кто выиграет, кто проиграет и проголосует ли парламент за.";
            return;
        }
        var classes = _data.Classes.Classes;
        for (var k = 0; k < classes.Count && k < f.Attitudes.Length; k++)
        {
            if (Math.Abs(f.Attitudes[k]) < 0.05 && Math.Abs(f.IncomeChange[k]) < 0.0005)
                continue;
            var color = f.Attitudes[k] >= 0 ? UiTheme.Good : UiTheme.Critical;
            var chip = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
            chip.AddThemeStyleboxOverride("panel", UiTheme.Box(new Color(color, 0.14f), new Color(color, 0.4f), 8, 8, 3));
            chip.AddChild(UiTheme.Text($"{classes[k].ShortName ?? classes[k].Name} {Fmt.Signed(f.Attitudes[k], 1)}", 13, UiTheme.Medium, color));
            chip.TooltipText = $"Доход класса изменится на {Fmt.Value("percent_signed", f.IncomeChange[k] * 100)}";
            _classes.AddChild(chip);
        }
        var v = f.Vote;
        var vote = v.Decree ? "Парламента нет: бюджет утверждается указом."
            : $"Парламент {(v.Passed ? "скорее всего одобрит" : "скорее всего откажет")}: за {v.Yes}, нужно {v.Required}.";
        _forecast.Text = $"{vote} Одобрение в обществе {Fmt.Value("percent", f.Support * 100)}.";
    }

    void ProcessRate(double delta)
    {
        if (_ratePending > 0 && (_ratePending -= delta) <= 0 && _shown != null)
            RateChosen?.Invoke(_shown.Country, _rate.Value / 100);
    }

    void RefreshRate(BudgetSnapshot b)
    {
        _rateBox.Visible = b.CanSetRate;
        if (!b.CanSetRate || _ratePending > 0)
            return;
        _syncingRate = true;
        _rate.SetValueNoSignal((b.ManualRate ?? b.PolicyRate) * 100);
        _syncingRate = false;
        ShowRate();
    }

    void ShowRate()
    {
        if (_shown is { } b)
            _rateValue.Text = $"{Fmt.Value("percent", _rate.Value)} (сейчас {Fmt.Value("percent", b.PolicyRate * 100)})";
    }
}
