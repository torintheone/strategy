using Godot;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Entourage;

namespace Politeconomy.Game;

/// <summary>Экран «Окружение» (F, часть 15.1): открытие, решения игрока и дымовая проверка.</summary>
public partial class Main
{
    UI.EntourageScreen _entourage = null!;
    UI.IntrigueDialog _intrigueDialog = null!;
    /// <summary>Какие интриги игрок уже видел: окно выходит, когда становится известно что-то новое.</summary>
    readonly HashSet<string> _seenIntrigues = new();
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
        _entourage.HeirChosen += person => _host!.Post(w => HeirModel.Name(w, w.PlayerCountry!, person));
        _entourage.HeirTasked += () => _host!.Post(w => HeirModel.Task(w, w.PlayerCountry!));
        _entourage.HeirCancelled += () => _host!.Post(w => HeirModel.Cancel(w, w.PlayerCountry!));
        _entourage.HandOverChosen += () => _confirmDialog.Show("Передать власть преемнику?",
            "Вы уйдёте, а страну возглавит преемник. Игра продолжится за него: министры, законы и экономика останутся прежними. Вернуться будет нельзя.",
            "Передать", () => _host!.Post(w => HeirModel.HandOver(w, w.PlayerCountry!)), "Отмена");
        _entourage.IntrigueRequested += ShowIntrigue;
        _intrigueDialog = new UI.IntrigueDialog();
        _uiRoot.AddChild(_intrigueDialog);
        _intrigueDialog.Setup(_data);
        _intrigueDialog.Decided += (id, choice, subject) => _host!.Post(w => IntrigueActions.Decide(w, w.PlayerCountry!, id, choice, subject));
        _intrigueDialog.EntourageRequested += () =>
        {
            OpenEntourage();
            _entourage.ClearChoice();
        };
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

    /// <summary>Окно интриги: что происходит и что можно сделать.</summary>
    void ShowIntrigue(int id)
    {
        if (_host?.Snapshot is { Entourage: { } all } snapshot && all.Intrigues.FirstOrDefault(x => x.Id == id) is { } intrigue)
            _intrigueDialog.Show(intrigue, all, CountryName(all.Country));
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
        // Преемник получает дело, а заговор другого министра раскрыт.
        var ministers = w.Government["RUS"].Ministers;
        HeirModel.Name(w, "RUS", ministers["health"].Id);
        HeirModel.Task(w, "RUS");
        var e = w.Entourage!;
        e.Intrigues.Add(new Intrigue { Id = e.NextIntrigue++, Leader = ministers["science"].Id, Members = [ministers["labor"].Id], Since = w.Date, Stage = 2, Strength = 50, Proof = 100 });
        IntrigueActions.Decide(w, "RUS", e.Intrigues[^1].Id, "expose");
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
        // Окно заговора: известны двое и одна компания, все решения на месте.
        var people = snapshot.Entourage.People.Where(p => p.Kind == "minister").Select(p => p.Person.Id).Take(2).ToList();
        _intrigueDialog.Show(new IntrigueSnapshot(1, Intrigue.Plot, 2, snapshot.Date, null, people, [(1, "Проба")], true, null, [], false, 50, 5, 60, 0.3,
            [new("search", null, null, null, null), new("talk", people[0], null, 0.4, null), new("director", null, 1, null, null), new("heir", people[0], null, null, null), new("expose", people[0], null, 0.6, null)]),
            snapshot.Entourage, "Россия");
        var intrigue = _intrigueDialog.Visible && Labels(_intrigueDialog) >= 14;
        _intrigueDialog.Visible = false;
        OpenGovernment("RUS");
        _government.Select("health");
        var closed = !_entourage.Visible;
        CloseScreens();
        if (!overview || !pages || !swap || !intrigue || !closed)
            GD.PrintErr($"SMOKE окружение: обзор {overview}, люди {pages}, перестановка {swap}, интрига {intrigue}, закрыт {closed}");
        return overview && pages && swap && intrigue && closed;
    }

    bool SmokeEntourageDone(WorldSnapshot snapshot)
    {
        var former = snapshot.Entourage?.Find(_smokeFired) is { Former: "transport", Grudge: > 0 };
        if (!former)
            GD.PrintErr($"SMOKE окружение: уволенный {_smokeFired} не в оппозиции");
        var heir = snapshot.Entourage?.Heir is { Ready: > 10 } && snapshot.Entourage.Intrigues.Count == 0;
        if (!heir)
            GD.PrintErr($"SMOKE окружение: преемник {snapshot.Entourage?.Heir}, интриг {snapshot.Entourage?.Intrigues.Count}");
        return former && heir;
    }
}
