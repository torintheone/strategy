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
            _rail.SetActive(null);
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
        _rail.SetActive("war");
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
                _ => false,
            };
        });
        if (parts[0] == "martial")
            _toasts.Push(parts[1] == "on"
                ? "Закон о военном положении готовится: через месяц его проголосует парламент."
                : "Готовится отмена военного положения.");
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
        var opened = _warScreen.Visible && _mode.Mode.Kind == "war" && _rail is not null;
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
}
