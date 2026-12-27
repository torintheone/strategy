using System.Collections.Concurrent;
using Godot;
using Politeconomy.Game.UI;
using Politeconomy.Sim;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Save;
using Politeconomy.Sim.Text;

namespace Politeconomy.Game;

/// <summary>
/// Сохранения в игре: окно «Сохранить»/«Загрузить», быстрое сохранение (F5) и загрузка (F9), автосохранение раз в месяц.
/// Загрузка перезапускает сцену с файлом из <see cref="PendingLoad"/> — так интерфейс начинается с чистого листа, как в новой партии.
/// </summary>
public partial class Main
{
    /// <summary>Файл партии, который загрузить при следующем запуске сцены (вместо новой партии).</summary>
    public static string? PendingLoad;
    // Что сказать игроку после перезапуска сцены: «Загружено…» или ошибка загрузки.
    static string? _afterLoadMessage;

    SaveSlots _slots = null!;
    Autosaver? _autosaver;
    SaveLoadDialog _saveDialog = null!;
    // Записи на диск идут в фоне; их итог (сообщение игроку) интерфейс забирает в своём потоке.
    readonly ConcurrentQueue<Action> _uiQueue = new();
    bool _saving;
    // Пункты главного меню: «Продолжить» — только при запуске, «Сохранить» — только во время партии.
    Button _continueEntry = null!;
    Button _saveEntry = null!;

    // Дымовой тест: после основных проверок загружает автосохранение перезапуском сцены и проверяет партию.
    static string? _smokeReport;
    static DateOnly? _smokeLoadDate;
    /// <summary>Музыка перед перезапуском сцены: после него играет та же запись и не сначала.</summary>
    static (MusicPlayer Player, string? Track, int Starts) _smokeMusic;

    /// <summary>Папка сохранений: user://saves (в папке данных Godot), у дымового теста и скриншотов — своя, пустая.</summary>
    string SavesDirectory()
    {
        var name = _smoke ? "smoke-saves" : _shotsDir != null ? "shot-saves" : "saves";
        var dir = ProjectSettings.GlobalizePath("user://" + name);
        if (name != "saves" && _smokeLoadDate == null && System.IO.Directory.Exists(dir))
            System.IO.Directory.Delete(dir, recursive: true);
        return dir;
    }

    /// <summary>Новая партия или загрузка из <see cref="PendingLoad"/>; если файл не читается — новая партия и сообщение.</summary>
    Simulation StartSimulation()
    {
        _slots = new SaveSlots(SavesDirectory());
        var path = PendingLoad;
        PendingLoad = null;
        if (path != null)
        {
            try
            {
                return GameSetup.Load(_data, path);
            }
            catch (Exception e) when (e is DataException or IOException or System.Text.Json.JsonException or InvalidDataException)
            {
                _afterLoadMessage = "Не удалось загрузить сохранение: " + e.Message + ". Начата новая партия.";
                if (_smoke)
                    GD.PrintErr("SMOKE FAIL: " + _afterLoadMessage);
            }
        }
        return GameSetup.NewGame(_data).Simulation;
    }

    /// <summary>После интерфейса и меню: автосохранение, окно сохранений (на слое меню — открывается и поверх него), пункты меню.</summary>
    void SetupSaves()
    {
        var snapshot = _host!.Snapshot;
        // Кампания, которая уже шла в загруженной партии, — не новость: окно «Началась кампания» не показываем.
        if (snapshot.PlayerCountry is { } player && snapshot.Countries[player].Politics?.Campaign is { } campaign)
            _seenCampaign = $"{player}/{campaign.Election}";
        var papers = snapshot.News.PapersOf(snapshot.PlayerCountry);
        if (papers.Count > 0)
            _readPaper = papers[^1].Id;

        if (_shotsDir == null)
        {
            _autosaver = new Autosaver(_slots, snapshot.Date);
            _host.AfterDay = world =>
            {
                if (_autosaver.AfterDay(world) is { } pending)
                    CommitInBackground(pending, null);
            };
        }

        _saveDialog = new SaveLoadDialog();
        _menu.GetParent().AddChild(_saveDialog);
        _saveDialog.Setup(_slots, id => id == null ? "Без страны" : CountryName(id));
        _saveDialog.SaveRequested += (name, overwrite) =>
        {
            _saveDialog.Visible = false;
            Save(SlotKind.Manual, name, overwrite);
        };
        _saveDialog.LoadRequested += Load;

        // Под «Вернуться в игру» (он первый): «Продолжить», «Сохранить», «Загрузить».
        _continueEntry = _menu.AddEntry("Продолжить", () =>
        {
            if (_slots.Latest() is { } latest)
                Load(latest);
        }, 1, primary: true);
        _saveEntry = _menu.AddEntry("Сохранить", () => _saveDialog.ShowSave(DefaultSaveName()), 2);
        _menu.AddEntry("Загрузить", () => _saveDialog.ShowLoad(), 3);

        if (_afterLoadMessage != null)
        {
            _toasts.Push(_afterLoadMessage);
            _afterLoadMessage = null;
        }
    }

    /// <summary>Пункты сохранений при открытии меню: «Продолжить» — при запуске, если есть что загрузить; «Сохранить» — в партии.</summary>
    void ShowSaveEntries(bool inGame)
    {
        var latest = inGame ? null : _slots.Latest();
        _continueEntry.Visible = latest != null;
        _continueEntry.TooltipText = latest == null ? "" : $"{latest.Name}: {(latest.PlayerCountry is { } id ? CountryName(id) : "без страны")}, {Fmt.Date(latest.Date)}";
        _saveEntry.Visible = inGame;
    }

    string DefaultSaveName()
    {
        var s = _host!.Snapshot;
        return $"{(s.PlayerCountry is { } id ? CountryName(id) : "Наблюдение")}, {Fmt.Date(s.Date)}";
    }

    /// <summary>Каждый кадр: сообщения о записях, закончившихся в фоне.</summary>
    void DrainSaveMessages()
    {
        while (_uiQueue.TryDequeue(out var action))
            action();
    }

    public void OpenSaveDialog()
    {
        if (_host == null || DialogOpen)
            return;
        PauseForDialog();
        _saveDialog.ShowSave(DefaultSaveName());
    }

    public void OpenLoadDialog()
    {
        if (_host == null || DialogOpen)
            return;
        PauseForDialog();
        _saveDialog.ShowLoad();
    }

    /// <summary>Сохранить: снимок мира — в потоке симуляции, сжатие и запись — в фоне, итог — сообщением.</summary>
    void Save(SlotKind kind, string? name = null, string? overwrite = null)
    {
        if (_host == null || _saving)
            return;
        _saving = true;
        _host.Post(world => CommitInBackground(_slots.Prepare(world, kind, name, overwrite), kind == SlotKind.Quick ? "Быстрое сохранение" : "Сохранено"));
    }

    /// <summary>Записать на диск в фоне. Сообщение об успехе — только для сохранений игрока; ошибка — всегда.</summary>
    void CommitInBackground(PendingSave pending, string? done)
    {
        Task.Run(() =>
        {
            string? message;
            try
            {
                var slot = pending.Commit();
                message = done == null ? null : $"{done}: {slot.Name}";
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                message = "Не удалось сохранить игру: " + e.Message;
            }
            _uiQueue.Enqueue(() =>
            {
                if (done != null)
                    _saving = false;
                if (message != null)
                    _toasts.Push(message);
            });
        });
    }

    void QuickLoad()
    {
        if (_slots.Quick() is { } quick)
            Load(quick);
        else
            _toasts.Push("Быстрого сохранения ещё нет — нажмите F5, чтобы его сделать.");
    }

    /// <summary>Загрузить партию: перезапустить сцену с этим файлом.</summary>
    void Load(SaveSlot slot)
    {
        PendingLoad = slot.Path;
        SkipMenu = true;
        _afterLoadMessage = $"Загружено: {slot.Name} ({Fmt.Date(slot.Date)})";
        _host?.Dispose();
        _host = null;
        GetTree().ReloadCurrentScene();
    }

    /// <summary>F5 — быстрое сохранение, F9 — быстрая загрузка, Ctrl+S — окно «Сохранить», Ctrl+O — «Загрузить».</summary>
    bool HandleSaveKey(InputEventKey key)
    {
        if (_host == null || DialogOpen || MenuOpen)
            return false;
        switch (key.PhysicalKeycode)
        {
            case Key.F5:
                Save(SlotKind.Quick);
                return true;
            case Key.F9:
                QuickLoad();
                return true;
            case Key.S when key.CtrlPressed || key.MetaPressed:
                OpenSaveDialog();
                return true;
            case Key.O when key.CtrlPressed || key.MetaPressed:
                OpenLoadDialog();
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Дымовой тест сохранений: за два месяца появились автосохранения, окно их показывает, последнее читается
    /// той же партией; затем оно загружается перезапуском сцены (проверка — в <see cref="SmokeAfterLoad"/>).
    /// </summary>
    bool SmokeSaves(WorldSnapshot snapshot, string report)
    {
        var autos = _slots.List().Where(s => s.Kind == SlotKind.Auto).ToList();
        if (autos.Count == 0 || autos.Any(s => !s.Compatible || s.PlayerCountry != "RUS" || s.Date.Day != 1))
        {
            GD.Print($"SMOKE сохранения: автосохранений {autos.Count}: " + string.Join(", ", autos.Select(s => $"{s.Date:yyyy-MM-dd} {s.PlayerCountry} {s.Compatible}")));
            return false;
        }
        CloseDialogs();
        OpenLoadDialog();
        var shown = _saveDialog.Visible;
        CloseDialogs();
        // В меню партии — «Сохранить» и «Загрузить», «Продолжить» скрыт; окно открывается поверх меню и закрывается по Esc.
        OpenMenu(inGame: true);
        var menu = _saveEntry.Visible && !_continueEntry.Visible;
        _saveDialog.ShowSave(DefaultSaveName());
        menu &= _saveDialog.Visible && MenuOpen;
        MenuEscape();
        menu &= !_saveDialog.Visible && MenuOpen;
        MenuEscape();
        // Мир идёт дальше, пока идут проверки: снимок, с которого они начались, может быть старше нового автосохранения.
        var now = _host!.Snapshot.Date;
        if (!shown || !menu || MenuOpen || now < autos[0].Date)
        {
            GD.Print($"SMOKE сохранения: окно {shown}, меню {menu}, меню открыто {MenuOpen}, дата {now:yyyy-MM-dd}, автосохранение {autos[0].Date:yyyy-MM-dd}");
            return false;
        }
        _smokeReport = report;
        _smokeLoadDate = autos[0].Date;
        _smokeMusic = (_music, _music.Track, _music.FreshStarts);
        Load(autos[0]);
        return true;
    }

    /// <summary>
    /// Вторая половина дымового теста: загруженная партия — та же страна и дата, что в автосохранении; затем в настройках
    /// меняется стиль — и после ещё одного перезапуска сцены это по-прежнему та же партия с открытыми настройками.
    /// </summary>
    void SmokeAfterLoad()
    {
        var snapshot = _host!.Snapshot;
        var restyled = GameSettings.Style == "dark";
        var ok = snapshot.Date == _smokeLoadDate && snapshot.PlayerCountry == "RUS" && snapshot.Paused && _host.Error == null;
        var music = _smokeMusic == (_music, _music.Track, _music.FreshStarts);
        ok &= music;
        if (restyled)
            ok &= UiTheme.Palette.Id == "dark" && MenuOpen && _settings.Visible && _mode.Mode.Id == "growth";
        if (ok && !restyled)
        {
            SetMode(_data.MapModes.Modes.First(m => m.Id == "growth"));
            OpenMenu(inGame: true);
            ChangeStyle("dark");
            return;
        }
        GD.Print($"SMOKE {(ok ? "OK" : "FAIL")}: {_smokeReport}; {(restyled ? "смена стиля" : "загрузка")} {(ok ? "прошла" : $"не прошла (дата {snapshot.Date:yyyy-MM-dd}, страна {snapshot.PlayerCountry}, стиль {UiTheme.Palette.Id}, музыка не прервалась: {music})")}");
        GetTree().Quit(ok ? 0 : 1);
    }
}
