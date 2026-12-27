using Godot;
using Politeconomy.Sim.Data;

namespace Politeconomy.Game;

/// <summary>
/// Настройки игрока, общие для всех партий: хранятся в user://settings.cfg (в папке данных Godot), а не в сохранении.
/// Меняются в окне «Настройки» главного меню и применяются сразу.
/// </summary>
public static class GameSettings
{
    const string Path = "user://settings.cfg";
    static ConfigFile? _file;

    /// <summary>Масштабы интерфейса на выбор (доля от обычного).</summary>
    public static readonly float[] Scales = [0.8f, 0.9f, 1f, 1.1f, 1.25f];

    /// <summary>Шины звука: общая громкость, музыка, звуки интерфейса и событий.</summary>
    public static readonly (string Bus, string Name)[] Buses = [("Master", "Общая громкость"), ("Music", "Музыка"), ("Effects", "Звуки")];

    /// <summary>Дымовой тест и скриншоты меняют настройки только в памяти, не трогая файл игрока.</summary>
    public static bool ReadOnly { get; set; }

    static ConfigFile File
    {
        get
        {
            if (_file != null)
                return _file;
            _file = new ConfigFile();
            _file.Load(Path); // файла ещё нет — значения по умолчанию
            return _file;
        }
    }

    static void Set(string section, string key, Variant value)
    {
        File.SetValue(section, key, value);
        if (!ReadOnly)
            File.Save(Path);
    }

    /// <summary>Телевыпуск открывается окном и ставит игру на паузу; по умолчанию — нет: строка в ленте и голос ведущего на фоне (D-290).</summary>
    public static bool BroadcastWindow
    {
        get => File.GetValue("news", "broadcast_window", false).AsBool();
        set => Set("news", "broadcast_window", value);
    }

    /// <summary>Сводка в углу и список новостей показывают только важные новости (по умолчанию) или все (D-400).</summary>
    public static bool ImportantNews
    {
        get => File.GetValue("news", "important_only", true).AsBool();
        set => Set("news", "important_only", value);
    }

    /// <summary>Масштаб интерфейса: 1 — обычный (на 4K всё и так вдвое крупнее, чем на 1080p).</summary>
    public static float UiScale
    {
        get
        {
            var scale = File.GetValue("interface", "scale", 1f).AsSingle();
            return Scales.MinBy(s => Math.Abs(s - scale));
        }
        set => Set("interface", "scale", value);
    }

    /// <summary>Стиль интерфейса: «light» — светлый (по умолчанию, D-336) или «dark» — тёмный.</summary>
    public static string Style
    {
        get => File.GetValue("interface", "style", "light").AsString() == "dark" ? "dark" : "light";
        set => Set("interface", "style", value);
    }

    /// <summary>В какой валюте показывать суммы: «local» — в валюте каждой страны, иначе код общей валюты.</summary>
    public static string Currency
    {
        get => File.GetValue("interface", "currency", Politeconomy.Sim.Text.Money.OwnCurrency).AsString();
        set => Set("interface", "currency", value);
    }

    /// <summary>Во весь экран (иначе — развёрнутое окно).</summary>
    public static bool Fullscreen
    {
        get => File.GetValue("interface", "fullscreen", false).AsBool();
        set => Set("interface", "fullscreen", value);
    }

    /// <summary>Громкость шины от 0 до 1.</summary>
    public static float Volume(string bus) => Math.Clamp(File.GetValue("sound", bus.ToLowerInvariant(), bus == "Master" ? 0.8f : 1f).AsSingle(), 0, 1);

    public static void SetVolume(string bus, float value) => Set("sound", bus.ToLowerInvariant(), Math.Clamp(value, 0, 1));

    /// <summary>Озвучка: телевыпуск, события и фразы в окнах читаются сами. Выключена по умолчанию (D-231).</summary>
    public static bool Voice
    {
        get => File.GetValue("voice", "enabled", false).AsBool();
        set => Set("voice", "enabled", value);
    }

    /// <summary>Голос системы, выбранный игроком; пусто — «автоматически» (по полу говорящего).</summary>
    public static string VoiceId
    {
        get => File.GetValue("voice", "voice", "").AsString();
        set => Set("voice", "voice", value);
    }

    /// <summary>Скорость речи; пока игрок её не менял — из balance.json, в пределах rate_min…rate_max.</summary>
    public static double VoiceRate(VoiceBalance balance) =>
        Math.Clamp(File.GetValue("voice", "rate", balance.Rate).AsDouble(), balance.RateMin, balance.RateMax);

    public static void SetVoiceRate(double value) => Set("voice", "rate", value);

    /// <summary>Громкость голоса от 0 до 1 (поверх общей).</summary>
    public static float VoiceVolume
    {
        get => Math.Clamp(File.GetValue("voice", "volume", 1f).AsSingle(), 0, 1);
        set => Set("voice", "volume", Math.Clamp(value, 0, 1));
    }

    /// <summary>Какие события страны открывают окно и ставят игру на паузу (D-291).</summary>
    public static readonly string[] EventPauseModes = ["urgent", "all", "never"];

    /// <summary>
    /// Останавливать игру на событиях: urgent — только на срочных (катастрофы, эпидемии, угроза дефолта, заговор…;
    /// по умолчанию), all — на всех, never — ни на каких: события ждут решения в лотке слева вверху.
    /// </summary>
    public static string EventPause
    {
        get => File.GetValue("events", "pause", "urgent").AsString() is var mode && EventPauseModes.Contains(mode) ? mode : "urgent";
        set => Set("events", "pause", EventPauseModes.Contains(value) ? value : "urgent");
    }

    /// <summary>Открыть ли окно события сразу (и поставить паузу) — по настройке <see cref="EventPause"/>.</summary>
    public static bool EventStops(bool urgent) => EventPause switch { "all" => true, "never" => false, _ => urgent };

    /// <summary>Игрок уже открывал меню правой кнопкой — подсказку о нём у курсора больше не показываем.</summary>
    public static bool MapMenuKnown
    {
        get => File.GetValue("tutorial", "map_menu", false).AsBool();
        set => Set("tutorial", "map_menu", value);
    }

    /// <summary>Обучение пройдено или пропущено — в новых партиях подсказки не показываются.</summary>
    public static bool TutorialDone
    {
        get => File.GetValue("tutorial", "done", false).AsBool();
        set => Set("tutorial", "done", value);
    }

    /// <summary>Применить всё к окну и звуку: при запуске и после каждого изменения в настройках.</summary>
    public static void Apply(Window window)
    {
        window.ContentScaleFactor = UiScale;
        if (!ReadOnly)
        {
            var mode = Fullscreen ? Window.ModeEnum.Fullscreen : Window.ModeEnum.Maximized;
            if (window.Mode != mode && !(mode == Window.ModeEnum.Maximized && window.Mode == Window.ModeEnum.Windowed))
                window.Mode = mode;
        }
        foreach (var (bus, _) in Buses)
        {
            var index = AudioServer.GetBusIndex(bus);
            if (index < 0)
            {
                // Шин музыки и звуков ещё нет в проекте: создаём их сами, направив в общую.
                AudioServer.AddBus();
                index = AudioServer.BusCount - 1;
                AudioServer.SetBusName(index, bus);
                AudioServer.SetBusSend(index, "Master");
            }
            var volume = Volume(bus);
            AudioServer.SetBusMute(index, volume <= 0.001f);
            AudioServer.SetBusVolumeDb(index, Mathf.LinearToDb(Math.Max(volume, 0.001f)));
        }
    }
}
