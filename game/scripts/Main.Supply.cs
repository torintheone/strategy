using System.Linq;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Industry;

namespace Politeconomy.Game;

/// <summary>Договоры о поставках (часть 12.5): подписать, разорвать с подтверждением; проверка в дымовом тесте.</summary>
public partial class Main
{
    void ConnectSupply()
    {
        _industry.SupplyChosen += (country, seller, buyer, good, size) => _host!.Post(w => SupplyDeals.Sign(w, country, seller, buyer, good, size));
        _industry.SupplyCancelled += (country, seller, buyer, good, title, text) =>
            _confirmDialog.Show(title, text, "Разорвать договор", () => _host!.Post(w => SupplyDeals.Cancel(w, country, seller, buyer, good)));
    }

    (string Seller, string Good)? _smokeSupply;

    /// <summary>Россия подписывает первый договор, на который кто-нибудь согласен.</summary>
    void SmokeSupplySetup(Politeconomy.Sim.Model.World w)
    {
        foreach (var good in new[] { "electronics", "machinery", "pharma" })
            foreach (var seller in w.Countries.Where(c => c.Id != "RUS"))
                if (_smokeSupply == null && SupplyDeals.Sign(w, "RUS", seller.Id, "RUS", good, 0))
                    _smokeSupply = (seller.Id, good);
    }

    bool SmokeSupply(WorldSnapshot snapshot) => _smokeSupply is { } deal && _smokeJournal.Contains(("RUS", "supply"))
        && snapshot.Supply is { } supply && supply.Goods.Count == _data.Chains.Goods.Count
        && supply.Deals.Any(d => d.Buyer == "RUS" && d.Seller == deal.Seller && d.Good == deal.Good && d.Share > 0);
}
