using Godot;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Entourage;

namespace Politeconomy.Game;

/// <summary>Экран «Окружение» (F, часть 15.1): открытие, решения игрока и дымовая проверка.</summary>
public partial class Main
{
    UI.EntourageScreen _entourage = null!;
    bool _smokeEntourage;
    int _smokeFired;

    void SetupEntourage()
    {
        _entourage = new UI.EntourageScreen { Visible = false };
        _uiRoot.AddChild(_entourage);
        _entourage.Setup(_data);
        _entourage.Closed += CloseScreens;
        _entourage.ScreenRequested += screen => OpenSibling(screen, _entourage.CountryId ?? _selectedCountry?.Id);
        _entourage.PraiseChosen += person => _host!.Post(w => EntourageActions.Praise(w, w.PlayerCountry!, person));
        _entourage.ReconcileChosen += (a, b) => _host!.Post(w => EntourageActions.Reconcile(w, w.PlayerCountry!, a, b));
        _entourage.SwapChosen += (a, b) => _host!.Post(w => EntourageActions.Swap(w, w.PlayerCountry!, a, b));
        _entourage.PeaceChosen += person => _host!.Post(w => EntourageActions.MakePeace(w, w.PlayerCountry!, person));
        _entourage.RecallChosen += person => _host!.Post(w => EntourageActions.Recall(w, w.PlayerCountry!, person));
        _entourage.PartyRequested += party => OpenParty(_entourage.CountryId!, party);
        _entourage.RegionRequested += OpenRegion;
        _entourage.ReplaceRequested += post =>
        {
            OpenGovernment(_entourage.CountryId!);
            _government.ChooseReplacement(post);
        };
        _government.EntourageRequested += person =>
        {
            OpenEntourage();
            _entourage.Select(person);
        };
    }

    void OpenEntourage()
    {
        if (_host == null)
            return;
        HideUnderScreens();
        _entourage.Open(_host.Snapshot);
        _dock.SetActive("entourage");
        SetHovered(null, null);
    }

    /// <summary>Уволить честолюбивого министра: в итоговой проверке он должен быть в оппозиции.</summary>
    void SmokeEntourageSetup(Sim.Model.World w)
    {
        var star = w.Government!["RUS"].Ministers["transport"];
        (star.Popularity, w.Entourage!.People[star.Id].Ambition) = (90, 95);
        _smokeFired = star.Id;
        Sim.Government.GovernmentActions.RequestCandidates(w, "RUS", "transport");
        Sim.Government.GovernmentActions.Appoint(w, "RUS", "transport", 0);
    }

    /// <summary>Карта отношений полна, досье, перестановка и общая страница не пусты; из правительства можно перейти к отношениям.</summary>
    bool SmokeEntourage(WorldSnapshot snapshot)
    {
        OpenEntourage();
        _entourage.ClearChoice();
        var overview = _entourage.Visible && _entourage.Shown > 20 && Labels(_entourage) > 6;
        var pages = true;
        foreach (var a in snapshot.Entourage!.People)
        {
            _entourage.Select(a.Person.Id);
            pages &= _entourage.Person == a.Person.Id && Labels(_entourage) > 6;
        }
        _entourage.Select(snapshot.Countries["RUS"].Government!.Minister("health")!.Id);
        _entourage.ChooseSwap();
        var swap = Labels(_entourage) > 30;
        OpenGovernment("RUS");
        _government.Select("health");
        var closed = !_entourage.Visible;
        CloseScreens();
        if (!overview || !pages || !swap || !closed)
            GD.PrintErr($"SMOKE окружение: обзор {overview}, люди {pages}, перестановка {swap}, закрыт {closed}");
        return overview && pages && swap && closed;
    }

    bool SmokeEntourageDone(WorldSnapshot snapshot)
    {
        var former = snapshot.Entourage?.Find(_smokeFired) is { Former: "transport", Grudge: > 0 };
        if (!former)
            GD.PrintErr($"SMOKE окружение: уволенный {_smokeFired} не в оппозиции");
        return former;
    }
}
