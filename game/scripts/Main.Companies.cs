using System.Linq;
using Politeconomy.Sim.Companies;
using Politeconomy.Sim.Engine;

namespace Politeconomy.Game;

/// <summary>Решения игрока о компаниях: управление, директор, сделки с подтверждением; проверка в дымовом тесте.</summary>
public partial class Main
{
    void ConnectCompanies()
    {
        ConnectSites();
        _industry.PolicyChosen += (country, id, kind, level) => _host!.Post(w =>
        {
            _ = kind switch
            {
                "price" => CompanyControl.SetPrice(w, country, id, level),
                "hiring" => CompanyControl.SetHiring(w, country, id, level),
                _ => CompanyControl.SetInvest(w, country, id, level),
            };
        });
        _industry.DirectorChosen += (country, id, name) => _host!.Post(w => CompanyControl.Appoint(w, country, id, name));
        _industry.DealRequested += (country, id, action, title, text, confirm) =>
            _confirmDialog.Show(title, text, confirm, () => _host!.Post(w => CompanyDeals.Make(w, country, id, action)));
    }

    int _smokeCompany;

    /// <summary>Национализация: крупнейшую частную компанию выкупают, она получает директора, низкие цены и вложения.</summary>
    void SmokeCompaniesSetup(Politeconomy.Sim.Model.World w)
    {
        var x = w.Companies!["RUS"].List.Where(c => c.Ownership != Company.State && c.Industry == "machinery").MaxBy(c => c.Share)!;
        _smokeCompany = x.Id;
        CompanyDeals.Make(w, "RUS", x.Id, CompanyControl.Buy);
        CompanyControl.SetPrice(w, "RUS", x.Id, -1);
        CompanyControl.SetInvest(w, "RUS", x.Id, 2);
        CompanyControl.Appoint(w, "RUS", x.Id, CompanyControl.Candidates(w, w["RUS"], x)[0].Name);
    }

    bool SmokeCompanies(CountrySnapshot country) => country.Companies?.FirstOrDefault(c => c.Id == _smokeCompany) is
        { Ownership: Company.State, Control: { Price: -1, Invest: 2, Director: not null, Deals.Count: 2 } }
        && _smokeJournal.Contains(("RUS", "nationalization"));
}
