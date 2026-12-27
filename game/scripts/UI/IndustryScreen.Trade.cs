using Godot;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game.UI;

/// <summary>
/// Страница «Договоры о поставках» экрана «Отрасли»: у кого купить сырьё и детали, кому продать своё, какие договоры действуют, чего
/// они стоят и как их разорвать. У чужой страны — только список.
/// </summary>
public partial class IndustryScreen
{
    public const string Trade = "supply_deals";
    public const string TradeBuy = "buy", TradeSell = "sell", TradeDeals = "deals";
    static readonly string[] TradeSizes = ["Четверть ввоза", "Половина ввоза", "Весь ввоз"];

    string _tradeTab = TradeBuy;
    string? _tradeGood;
    int _tradeSize = 1;

    /// <summary>Страна, продавец, покупатель, товар, размер.</summary>
    public event Action<string, string, string, string, int>? SupplyChosen;
    /// <summary>Страна, продавец, покупатель, товар; заголовок и пояснение окна подтверждения.</summary>
    public event Action<string, string, string, string, string, string>? SupplyCancelled;

    IReadOnlyList<SupplyDealSnapshot> OwnDeals => _snapshot?.Supply?.Deals.Where(d => d.Seller == _countryId || d.Buyer == _countryId).ToList() ?? [];

    public void OpenTrade(string tab, string? good = null)
    {
        (_tradeTab, _tradeGood) = (tab, good ?? _tradeGood);
        Open(Trade);
    }

    string GoodName(string good) => _data.Chains.Goods.First(g => g.Industry == good).Name;

    void RenderTrade(IndustrySnapshot s)
    {
        _page.AddChild(Kit.Title("Договоры о поставках"));
        var deals = OwnDeals;
        if (!_player || _snapshot?.Supply is not { Goods.Count: > 0 } supply)
        {
            RenderTradeDeals(deals);
            return;
        }
        var tabs = new TabRow([(TradeBuy, "Купить"), (TradeSell, "Продать"), (TradeDeals, $"Действуют ({deals.Count})")], _tradeTab, small: true);
        tabs.Chosen += tab => OpenTrade(tab);
        _page.AddChild(tabs);
        if (_tradeTab == TradeDeals)
        {
            RenderTradeDeals(deals);
            return;
        }

        var buy = _tradeTab == TradeBuy;
        // Сначала показываем товар, где есть о чём договариваться: самый ввозимый или самый лишний.
        _tradeGood ??= supply.Goods.MaxBy(g => buy ? g.Open : g.Spare)!.Good;
        var flow = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        flow.AddThemeConstantOverride("h_separation", 8);
        flow.AddThemeConstantOverride("v_separation", 8);
        _page.AddChild(flow);
        foreach (var good in _data.Chains.Goods)
        {
            var choice = Kit.Choice(good.Name, good.Industry == _tradeGood, "", () => OpenTrade(_tradeTab, good.Industry));
            (choice.ClipText, choice.SizeFlagsHorizontal) = (false, SizeFlags.ShrinkBegin);
            flow.AddChild(choice);
        }

        var g = supply.Goods.First(x => x.Good == _tradeGood);
        var index = supply.Goods.ToList().IndexOf(g);
        var facts = Kit.Row(28);
        _page.AddChild(facts);
        if (buy)
        {
            facts.AddChild(Kit.Fact("Своё", Percent(s.Own[index], 0), "от того, что нужно стране"));
            facts.AddChild(Kit.Fact("По договорам", Percent(g.Covered, 0), "придёт в любом случае"));
            facts.AddChild(Kit.Fact("Покупаем на рынке", Percent(g.Open, 0), g.Open > 0.005 ? "без обещаний" : "покупать нечего"));
        }
        else
        {
            facts.AddChild(Kit.Fact("Можно продать", Percent(g.Spare, 0), "нашего выпуска"));
            facts.AddChild(Kit.Fact("Цена на рынке", PriceText(s.Price[index]), "к началу игры"));
        }
        _page.AddChild(new HSeparator());

        var partners = buy ? g.Sellers : g.Buyers;
        if (partners.Count == 0)
        {
            _page.AddChild(Kit.Muted(buy ? g.Open > 0.02 ? "Сейчас ни у кого нет столько лишнего товара." : "Этого товара хватает: своего и того, что обещано по договорам."
                : g.Spare > 0 ? "Покупателей нет: всем хватает своего и обещанного." : "Лишнего нет: страна тратит этот товар сама."));
            return;
        }
        var sizes = Kit.Row(8);
        _page.AddChild(sizes);
        sizes.AddChild(UiTheme.Text(buy ? "Сколько купить" : "Сколько продать", Kit.Body));
        for (var size = 0; size < TradeSizes.Length; size++)
        {
            var chosen = size;
            sizes.AddChild(Kit.Choice(TradeSizes[size] + (buy ? "" : " покупателя"), size == _tradeSize, "", () =>
            {
                _tradeSize = chosen;
                Render();
            }));
        }
        foreach (var partner in partners)
            _page.AddChild(PartnerRow(partner, buy));
        _page.AddChild(Kit.Muted(buy
            ? $"Договор — на {Fmt.Plural(_data.SupplyDealsBalance.Years, "год", "года", "лет")} по твёрдой цене. Товар придёт, даже если его не хватает в мире или другие страны ввели санкции. Сорвать договор могут война и жёсткие санкции между вами."
            : $"Договор — на {Fmt.Plural(_data.SupplyDealsBalance.Years, "год", "года", "лет")} по твёрдой цене. Отрасль получает верный сбыт и строит новые мощности. Если цена в мире вырастет, вы недополучите."));
    }

    static string PriceText(double price) => Math.Abs(price - 1) < 0.005 ? "как была" : Fmt.Signed((price - 1) * 100, 0) + "%";

    Control PartnerRow(SupplyPartnerSnapshot partner, bool buy)
    {
        var offer = partner.Offers[_tradeSize];
        var difference = offer.Price / offer.Market - 1;
        var price = Math.Abs(difference) < 0.005 ? "цена как на рынке" : $"на {Percent(Math.Abs(difference), 0)} {(difference < 0 ? "дешевле" : "дороже")} рынка";
        var text = $"{_money.Big(partner.Money[_tradeSize])} в год, {price}. Отношения {Fmt.Signed(partner.Relations, 0)}."
                   + (offer.WhyNot is { } why ? $" Нельзя: {why}." : "");
        var sign = Kit.Push("Подписать", () => SupplyChosen?.Invoke(_countryId!, offer.Seller, offer.Buyer, offer.Good, offer.Size), 130);
        sign.Disabled = offer.WhyNot != null;
        return CountryLink.Attach(Kit.ActionRow(ShortName(partner.Id), text, sign), partner.Id);
    }

    void RenderTradeDeals(IReadOnlyList<SupplyDealSnapshot> deals)
    {
        if (deals.Count == 0)
        {
            _page.AddChild(Kit.Muted(_player ? "Пока ни одного. Выберите товар на вкладке «Купить» или «Продать»." : "У этой страны нет договоров о поставках."));
            return;
        }
        var gain = deals.Sum(d => d.Buyer == _countryId ? d.Gain : -d.Gain);
        var facts = Kit.Row(28);
        _page.AddChild(facts);
        facts.AddChild(Kit.Fact("Покупаем", Fmt.Plural(deals.Count(d => d.Buyer == _countryId), "договор", "договора", "договоров"), _money.Big(deals.Where(d => d.Buyer == _countryId).Sum(d => d.Money)) + " в год"));
        facts.AddChild(Kit.Fact("Продаём", Fmt.Plural(deals.Count(d => d.Seller == _countryId), "договор", "договора", "договоров"), _money.Big(deals.Where(d => d.Seller == _countryId).Sum(d => d.Money)) + " в год"));
        facts.AddChild(Kit.Fact(gain < 0 ? "Теряем на ценах" : "Выигрываем на ценах", _money.Big(Math.Abs(gain)), "в год, в сравнении с рынком", gain < 0 ? UiTheme.Critical : null));
        _page.AddChild(new HSeparator());
        foreach (var buy in new[] { true, false })
        {
            var list = deals.Where(d => (d.Buyer == _countryId) == buy).OrderByDescending(d => d.Money).ToList();
            if (list.Count == 0)
                continue;
            _page.AddChild(Kit.Heading(buy ? "Покупаем" : "Продаём"));
            foreach (var d in list)
                _page.AddChild(DealRow(d, buy));
        }
    }

    Control DealRow(SupplyDealSnapshot d, bool buy)
    {
        var other = ShortName(buy ? d.Seller : d.Buyer);
        var gain = buy ? d.Gain : -d.Gain;
        var money = Math.Abs(d.Price / d.Market - 1) < 0.005 ? "цена как на рынке" : gain < 0 ? $"теряем {_money.Big(-gain)}" : $"выигрываем {_money.Big(gain)}";
        var late = d.Delivered < 0.99;
        var text = $"{_money.Big(d.Money)} в год, {Percent(d.Share, 0)} потребности {(buy ? "нашей страны" : "покупателя")}. На цене {money}. До {Fmt.Date(d.Until)}."
                   + (late ? $" Поставлено только {Percent(d.Delivered, 0)} обещанного: у продавца не хватает товара." : "");
        Control? cancel = null;
        if (_player)
            cancel = Kit.Push("Разорвать", () => SupplyCancelled?.Invoke(_countryId!, d.Seller, d.Buyer, d.Good, $"Разорвать договор: {other}?",
                $"{GoodName(d.Good)}, {_money.Big(d.Money)} в год.\n\nОтношения ухудшатся на {Fmt.Number(_data.SupplyDealsBalance.CancelRelations, 0)}. "
                + (buy ? "Придётся покупать этот товар на рынке." : "Покупатель сразу останется без большей части этих поставок, его заводы могут встать.")), 130);
        return CountryLink.Attach(Kit.ActionRow($"{GoodName(d.Good)}, {other}", text, cancel, late ? UiTheme.Critical : null), buy ? d.Seller : d.Buyer);
    }
}
