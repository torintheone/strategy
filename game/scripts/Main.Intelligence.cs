using Godot;
using Politeconomy.Game.UI;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Intelligence;
using Politeconomy.Sim.Views;

namespace Politeconomy.Game;

/// <summary>
/// Экран «Разведка» (части 10.6 и 10.7, клавиша R): панель справа, карта — в режиме «Сети разведки»; щелчок по стране на карте
/// выбирает её на экране; решения игрока уходят в модель. Дымовая проверка.
/// </summary>
public partial class Main
{
    IntelligenceScreen _intelligence = null!;
    /// <summary>Режим карты до открытия экрана разведки — вернётся, когда экран закроют.</summary>
    MapModeView? _modeBeforeIntelligence;

    void BuildIntelligence()
    {
        _intelligence = new IntelligenceScreen { Visible = false };
        _uiRoot.AddChild(_intelligence);
        _intelligence.Setup(_data);
        _intelligence.Closed += CloseScreens;
        _intelligence.MouseEntered += () => SetHovered(null, null);
        _intelligence.Command += IntelligenceCommand;
    }

    void OpenIntelligence(string? target)
    {
        if (_host?.Snapshot is not { Intelligence: not null } snapshot)
        {
            _toasts.Push("Начните игру за страну — тогда откроется её разведка.");
            _dock.SetActive(null);
            return;
        }
        HideUnderScreens();
        SelectRegion(null);
        _modeBeforeIntelligence ??= _mode;
        var mode = _data.MapModes.Modes.First(m => m.Id == "intelligence");
        if (_mode.Mode != mode)
            SetMode(mode);
        _modePanel.Visible = false;
        _intelligence.Open(snapshot, target);
        _dock.SetActive("intelligence");
        SetHovered(null, null);
    }

    /// <summary>Закрыть экран разведки и вернуть режим карты, который был до него.</summary>
    void HideIntelligence()
    {
        if (!_intelligence.Visible)
            return;
        _intelligence.Visible = false;
        if (_modeBeforeIntelligence is not { } before)
            return;
        _modeBeforeIntelligence = null;
        if (_mode.Mode != before.Mode)
            SetMode(before.Mode);
    }

    void IntelligenceCommand(string command)
    {
        var parts = command.Split(':');
        switch (parts[0])
        {
            case "director":
                OpenGovernment(_host!.Snapshot.PlayerCountry!);
                return;
            case "show":
                _intelligence.Select(parts[1], _host!.Snapshot);
                ShowAt(parts[1], 2.5f);
                return;
        }
        _host!.Post(w =>
        {
            if (w.PlayerCountry is not { } me)
                return;
            _ = parts[0] switch
            {
                "funding" => IntelligenceModel.SetFunding(w, me, int.Parse(parts[1])),
                "focus" => IntelligenceModel.SetFocus(w, me, parts[1]),
                "priority" => IntelligenceModel.SetPriority(w, me, parts[1], parts[2] == "on"),
                "collect" => IntelligenceOps.StartCollect(w, me, parts[1]),
                "vet" => IntelligenceOps.StartVet(w, me, parts[1]),
                "covert" => CovertOps.StartByPlayer(w, me, parts[1], parts[2], parts[3]),
                "cancel" => CovertOps.Cancel(w, me, parts[1], parts[2]),
                _ => false,
            };
        });
        var toast = parts[0] switch
        {
            "collect" => "Агенты начали собирать сведения.",
            "vet" => "Проверка министра началась.",
            "covert" => $"Операция «{_data.Operations.Operation(parts[2])?.Name}» началась.",
            "cancel" => "Операция свёрнута, агенты уходят.",
            _ => null,
        };
        if (toast != null)
            _toasts.Push(toast);
    }

    /// <summary>Щелчок по карте при открытом экране разведки выбирает страну. Возвращает true, если щелчок обработан.</summary>
    bool IntelligenceClick(string? country)
    {
        if (!_intelligence.Visible)
            return false;
        if (country != null && country != _host!.Snapshot.PlayerCountry)
            _intelligence.Select(country, _host.Snapshot);
        return true;
    }

    /// <summary>Шаг 1 дымового теста (поток модели): Россия усиливает разведку, начинает сбор сведений и проверку министра финансов.</summary>
    static void SmokeIntelligenceSetup(Politeconomy.Sim.Model.World w)
    {
        IntelligenceModel.SetFunding(w, "RUS", 2);
        IntelligenceModel.SetFocus(w, "RUS", IntelligenceModel.Agents);
        w.Intelligence!["RUS"].Networks["POL"] = 60;
        IntelligenceOps.StartCollect(w, "RUS", "POL");
        IntelligenceOps.StartVet(w, "RUS", "finance");
        // Тайные операции (10.7): саботаж идёт до конца теста, протесты начаты и сразу свёрнуты.
        w.Intelligence["RUS"].Service = 80;
        CovertOps.StartByPlayer(w, "RUS", "POL", CovertOps.Sabotage, "ports");
        CovertOps.StartByPlayer(w, "RUS", "POL", CovertOps.Protests);
        CovertOps.Cancel(w, "RUS", "POL", CovertOps.Protests);
    }

    /// <summary>Дымовой тест тайных операций: саботаж идёт, отменённая операция ушла, у страны с сетью видны все операции, экран их рисует.</summary>
    bool SmokeCovert(WorldSnapshot snapshot)
    {
        OpenIntelligence("POL");
        // Время идёт и во время проверок: рисуем тот же снимок, который проверяем, — в свежем операция могла уже кончиться.
        _intelligence.Select("POL", snapshot);
        var drawn = _intelligence.ScrollTo("Тайные операции") && _intelligence.ScrollTo("Идут операции");
        CloseScreens();
        var s = snapshot.Intelligence;
        var running = s?.Operations is [{ Kind: CovertOps.Sabotage, Target: "POL", Choice.Length: > 0 }];
        var listed = s?.Targets["POL"].Covert.Count == CovertOps.Kinds.Count;
        if (!(drawn && running && listed))
            GD.Print($"SMOKE тайные операции: экран {drawn}, саботаж идёт {running}, список {listed}");
        return drawn && running && listed;
    }

    /// <summary>
    /// Дымовой тест: клавиша открывает экран в режиме карты «Сети разведки», щелчок выбирает страну, решения шага 1 дошли
    /// до модели, показатель сети есть у других стран, клавиша закрывает экран и возвращает режим карты.
    /// </summary>
    bool SmokeIntelligence(WorldSnapshot snapshot)
    {
        HandleKey(Key.R, Key.R);
        var opened = _intelligence.Visible && _mode.Mode.Id == "intelligence";
        var clicked = IntelligenceClick("POL") && _intelligence.Target == "POL";
        var s = snapshot.Intelligence;
        var orders = s is { Funding: 2, Focus: IntelligenceModel.Agents, Ministers.Count: 17 } && s.Service > 0;
        // Срок сбора и проверки — два месяца: к концу дымового теста они либо идут, либо только что кончились записью в журнале.
        var ops = s != null && (s.Targets["POL"].CollectUntil != null || _smokeJournal.Contains(("RUS", "intelligence")))
                            && (s.Ministers.Any(m => m.Post == "finance" && (m.Until != null || m.Check != null)) || _smokeJournal.Contains(("RUS", "intelligence")));
        var stat = snapshot.Countries["POL"].Stat(IntelligenceModel.NetworkStat) is { Value: > 1 } && snapshot.Countries["RUS"].Stat(IntelligenceModel.NetworkStat) == null;
        HandleKey(Key.R, Key.R);
        var closed = !_intelligence.Visible && !ScreenOpen && _mode.Mode.Id != "intelligence";
        var ok = opened && clicked && orders && ops && stat && closed;
        if (!ok)
            GD.Print($"SMOKE разведка: экран {opened}, щелчок {clicked}, решения {orders}, операции {ops}, показатель {stat}, закрыт {closed}");
        return ok;
    }
}
