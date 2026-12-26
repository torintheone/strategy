using Godot;
using Politeconomy.Game.UI;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Military;
using Politeconomy.Sim.Views;

namespace Politeconomy.Game;

/// <summary>
/// Экран «Война» (часть 10.4, клавиша V): панель справа, карта — в режиме «Войны»; решения игрока уходят в модель;
/// пока экран открыт, щелчок по региону противника на фронте направляет туда главный удар. Дымовая проверка.
/// </summary>
public partial class Main
{
    WarScreen _warScreen = null!;
    /// <summary>Режим карты до открытия экрана войны — вернётся, когда экран закроют.</summary>
    MapModeView? _modeBeforeWar;

    void BuildWar()
    {
        _warScreen = new WarScreen { Visible = false };
        _uiRoot.AddChild(_warScreen);
        _warScreen.Setup(_data);
        _warScreen.Closed += CloseScreens;
        _warScreen.MouseEntered += () => SetHovered(null, null);
        _warScreen.Command += WarCommandChosen;
    }

    void OpenWar()
    {
        if (_host?.Snapshot is not { WarRoom: not null } snapshot)
        {
            _toasts.Push("Начните игру за страну — тогда откроется её армия и война.");
            _dock.SetActive(null);
            return;
        }
        HideUnderScreens();
        SelectRegion(null);
        _modeBeforeWar ??= _mode;
        var war = _data.MapModes.Modes.First(m => m.Kind == "war");
        if (_mode.Mode != war)
            SetMode(war);
        _modePanel.Visible = false;
        _warScreen.Open(snapshot);
        _dock.SetActive("war");
        SetHovered(null, null);
        ShowFront(snapshot.WarRoom!);
    }

    /// <summary>Камера — на линию фронта первой войны (середина регионов фронта, чуть левее: справа панель).</summary>
    void ShowFront(WarRoomSnapshot room)
    {
        if (room.Wars.FirstOrDefault() is not { } war)
            return;
        var regions = war.Targets.Concat(war.Threatened).Select(r => _map.Region(r.Id)).OfType<Politeconomy.Sim.Geo.MapRegion>().ToList();
        if (regions.Count == 0)
            return;
        var center = new Vector2(regions.Average(r => r.LabelX), regions.Average(r => r.LabelY));
        _camera.ShowAt(center, 6f);
    }

    /// <summary>Экран войны закрыт: режим карты — как был до него.</summary>
    void RestoreModeAfterWar()
    {
        if (_modeBeforeWar is not { } before)
            return;
        _modeBeforeWar = null;
        if (_mode.Mode != before.Mode)
            SetMode(before.Mode);
    }

    /// <summary>Решение с экрана войны — в потоке модели.</summary>
    void WarCommandChosen(string command)
    {
        var parts = command.Split(':');
        switch (parts[0])
        {
            case "diplomacy":
                OpenDiplomacy(null, "wars");
                return;
            case "show":
                if (_map.Region(parts[1]) is { } shown)
                    _camera.ShowAt(new Vector2(shown.LabelX, shown.LabelY), 8f);
                return;
        }
        _host!.Post(w =>
        {
            if (w.PlayerCountry is not { } me)
                return;
            _ = parts[0] switch
            {
                "order" => WarCommand.Order(w, me, int.Parse(parts[1]), parts[2], parts[3]),
                "strike" => WarCommand.SetStrike(w, me, int.Parse(parts[1]), parts[2]),
                "unstrike" => WarCommand.SetStrike(w, me, int.Parse(parts[1]), null),
                "mobilize" => WarCommand.Mobilize(w, me, int.Parse(parts[1])),
                "martial" => Politeconomy.Sim.Laws.LawActions.Propose(w, me, WarCommand.MartialLaw, parts[1] == "on" ? WarCommand.Martial : "none"),
                "reward" => CommanderModel.Reward(w, me),
                "candidates" => CommanderModel.Candidates(w, me),
                "appoint" => CommanderModel.Appoint(w, me, parts[1] == "none" ? null : int.Parse(parts[1])),
                "aid" => WarSupport.Start(w, me, int.Parse(parts[1]), parts[2], parts[3]),
                "stopaid" => WarSupport.Stop(w, me, int.Parse(parts[1]), parts[2]),
                "exercise" => WarSupport.StartExercise(w, me, parts[1]),
                "base" => WarSupport.OpenBase(w, me, parts[1]),
                "unbase" => WarSupport.CloseBase(w, me, parts[1]),
                _ => false,
            };
        });
        if (parts[0] == "martial")
            _toasts.Push(parts[1] == "on"
                ? "Закон о военном положении готовится: через месяц его проголосует парламент."
                : "Готовится отмена военного положения.");
        var toast = parts[0] switch
        {
            "reward" => "Командующий награждён: он лояльнее, но и знаменитее.",
            "appoint" when parts[1] != "none" => "Новый командующий принял армию.",
            "aid" => $"Начато: {WarSupport.KindName(parts[3])}.",
            "stopaid" => $"Прекращено: {WarSupport.KindName(parts[2])}.",
            "exercise" => "Учения у границы начались.",
            "base" => "Военная база открыта.",
            "unbase" => "Военная база закрыта.",
            _ => null,
        };
        if (toast != null)
            _toasts.Push(toast);
    }

    /// <summary>
    /// Щелчок по карте при открытом экране войны: регион противника на линии фронта — главный удар туда; иначе — подсказка.
    /// Возвращает true, если щелчок обработан.
    /// </summary>
    bool WarClick(Politeconomy.Sim.Geo.MapRegion? region)
    {
        if (!_warScreen.Visible)
            return false;
        var room = _warScreen.Room;
        var war = region == null ? null : room?.Wars.FirstOrDefault(x => x.Targets.Any(t => t.Id == region.Id));
        if (region == null || war == null)
        {
            _toasts.Push(room?.AtWar == true
                ? "Щёлкните регион противника на линии фронта — туда пойдёт главный удар."
                : "Мы ни с кем не воюем: главный удар выбирать не по кому.");
            return true;
        }
        WarCommandChosen($"strike:{war.Id}:{region.Id}");
        var name = war.Targets.First(t => t.Id == region.Id).Name;
        _toasts.Push($"Главный удар — на регион «{name}».");
        return true;
    }

    /// <summary>
    /// Дымовой тест: экран войны открывается по клавише, показывает войну с Украиной; мобилизация, главный удар и закон
    /// о военном положении (поручены в шаге 1) дошли до модели; сводка ставки вышла в ленту; клавиша закрывает экран.
    /// </summary>
    bool SmokeWar(WorldSnapshot snapshot)
    {
        HandleKey(Key.V, Key.V);
        var opened = _warScreen.Visible && _mode.Mode.Kind == "war" && _dock.Active == "war";
        var room = snapshot.WarRoom;
        var ukraine = room?.Wars.FirstOrDefault(x => x.Enemy == "UKR");
        var orders = room is { Mobilization: 2, MobilizationChosen: true } && (room.MartialBill || room.Martial)
                     && ukraine is { Directions.Count: > 0, Targets.Count: > 0 } && ukraine.Directions.Any(d => d.Enemy == "UKR");
        var hq = snapshot.News.Items.Any(n => n.Source == "war_hq" && n.Home);
        var clicked = ukraine != null && _map.Region(ukraine.Targets[0].Id) is { } target && WarClick(target);
        HandleKey(Key.V, Key.V);
        var closed = !_warScreen.Visible && !ScreenOpen && _mode.Mode.Kind != "war";
        if (!(opened && orders && hq && clicked && closed))
            GD.Print($"SMOKE война: экран {opened}, приказы {orders} (мобилизация {room?.Mobilization}, закон {room?.MartialBill}/{room?.Martial}, " +
                     $"направлений {ukraine?.Directions.Count}), сводка {hq}, щелчок {clicked}, закрыт {closed}");
        return opened && orders && hq && clicked && closed;
    }

    /// <summary>Номер командующего России до смены — дымовая проверка видит, что командующий сменился (часть 10.5).</summary>
    int _smokeCommander;

    /// <summary>
    /// Шаг 1 дымового теста (поток модели): Россия меняет и награждает командующего, поставляет оружие Венесуэле в её войне
    /// с Гайаной и проводит учения у границы Финляндии.
    /// </summary>
    void SmokeWarSupportSetup(Politeconomy.Sim.Model.World w)
    {
        _smokeCommander = CommanderModel.Of(w, "RUS")?.Person.Id ?? 0;
        CommanderModel.Candidates(w, "RUS");
        CommanderModel.Appoint(w, "RUS", 0);
        CommanderModel.Reward(w, "RUS");
        if (WarModel.Declare(w, "VEN", "GUY") is { } war)
            WarSupport.Start(w, "RUS", war.Id, "VEN", WarSupport.Arms);
        WarSupport.StartExercise(w, "RUS", "FIN");
        // Решения ИИ рядом с нами (10.8): учения Норвегии у нашей границы и база США у неё.
        WarSupport.StartExercise(w, "NOR", "RUS", player: false);
        WarSupport.OpenBase(w, "USA", "NOR", player: false);
    }

    /// <summary>Дымовой тест 10.8: экран войны показывает чужие учения у нашей границы и чужую базу у соседа.</summary>
    bool SmokeWarNearby(WorldSnapshot snapshot)
    {
        var room = snapshot.WarRoom;
        var threat = room?.Threats.Any(x => x.Country == "NOR") == true || snapshot.Date >= _data.Scenario.StartDate.AddMonths(2);
        var foreign = room?.ForeignBases.Any(x => x.Country == "USA" && x.Host == "NOR") == true;
        if (!(threat && foreign))
            GD.Print($"SMOKE рядом с нами: учения {threat}, база {foreign}");
        return threat && foreign;
    }

    /// <summary>
    /// Дымовой тест 10.5: у России новый командующий (награждённый), помощь Венесуэле и учения видны на экране войны;
    /// военные события есть в данных.
    /// </summary>
    bool SmokeWarSupport(WorldSnapshot snapshot)
    {
        var room = snapshot.WarRoom;
        var commander = room?.Commander is { } c && c.Id != _smokeCommander && room.Candidates.Count == 0 && !room.CanReward;
        var aid = room?.ForeignWars.Any(f => f.Recipient == "VEN" && f.Aid.Contains(WarSupport.Arms)) == true;
        var exercise = room?.ExerciseTarget == "FIN" || room?.Neighbors.Any(n => n.Id == "FIN" && !n.Allowed) == true;
        var events = _data.Events.Events.Count(e => e.Category == "military") >= 10;
        if (!(commander && aid && exercise && events))
            GD.Print($"SMOKE вокруг фронта: командующий {commander} ({room?.Commander?.Id} / {_smokeCommander}), помощь {aid}, учения {exercise}, события {events}");
        return commander && aid && exercise && events;
    }
}
