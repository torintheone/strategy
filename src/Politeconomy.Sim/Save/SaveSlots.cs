using System.Text.Json;
using System.Text.Json.Serialization;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Save;

public enum SlotKind { Manual, Quick, Auto }

/// <summary>Слот в списке сохранений: файл партии и короткое описание из файла рядом с ним (*.meta.json).</summary>
public sealed record SaveSlot(string Path, SlotKind Kind, string Name, int Version, string? PlayerCountry, DateOnly Date, DateTime SavedAt)
{
    /// <summary>Сохранение той же версии формата, что понимает игра: только такие можно загрузить.</summary>
    public bool Compatible => Version == SaveGame.FormatVersion;
}

/// <summary>Сохранение, снятое с мира, но ещё не записанное на диск: запись можно сделать в другом потоке.</summary>
public sealed class PendingSave
{
    readonly SaveSlots _owner;
    readonly byte[] _json;

    internal PendingSave(SaveSlots owner, byte[] json, SaveSlot slot)
    {
        _owner = owner;
        _json = json;
        Slot = slot;
    }

    public SaveSlot Slot { get; }

    /// <summary>Сжать и записать файл партии, затем описание. Слоты пишутся по одному.</summary>
    public SaveSlot Commit() => _owner.Commit(_json, Slot);
}

/// <summary>
/// Папка сохранений: обычные слоты с именем игрока, быстрое сохранение и несколько автосохранений по кругу.
/// Описание слота лежит в отдельном маленьком файле, чтобы список открывался без распаковки партий.
/// </summary>
public sealed class SaveSlots(string directory, Func<DateTime>? clock = null)
{
    /// <summary>Сколько автосохранений хранится: новое заменяет самое старое.</summary>
    public const int AutoSlots = 3;
    public const int MaxNameLength = 60;
    const string Extension = ".save";
    const string MetaExtension = ".meta.json";

    readonly Func<DateTime> _clock = clock ?? (() => DateTime.Now);
    readonly object _writeLock = new();

    public string Directory { get; } = directory;

    /// <summary>Все слоты, самые свежие сверху. Файлы без описания или с испорченным описанием пропускаются.</summary>
    public IReadOnlyList<SaveSlot> List()
    {
        if (!System.IO.Directory.Exists(Directory))
            return [];
        var slots = new List<SaveSlot>();
        foreach (var meta in System.IO.Directory.EnumerateFiles(Directory, "*" + MetaExtension))
        {
            var path = meta[..^MetaExtension.Length] + Extension;
            if (File.Exists(path) && ReadMeta(meta, path) is { } slot)
                slots.Add(slot);
        }
        return slots.OrderByDescending(s => s.SavedAt).ThenBy(s => s.Path, StringComparer.Ordinal).ToList();
    }

    /// <summary>Самое свежее сохранение, которое можно загрузить (для «Продолжить»).</summary>
    public SaveSlot? Latest() => List().FirstOrDefault(s => s.Compatible);

    /// <summary>Самое свежее быстрое сохранение, если оно есть и его можно загрузить.</summary>
    public SaveSlot? Quick() => List().FirstOrDefault(s => s.Kind == SlotKind.Quick && s.Compatible);

    /// <summary>Снять сохранение с мира (в потоке симуляции). <paramref name="overwrite"/> — путь слота, который заменить.</summary>
    public PendingSave Prepare(World world, SlotKind kind, string? name = null, string? overwrite = null)
    {
        var path = kind switch
        {
            SlotKind.Quick => Path.Combine(Directory, "quick" + Extension),
            SlotKind.Auto => NextAutoPath(),
            _ => overwrite ?? NewManualPath(),
        };
        var title = kind switch
        {
            SlotKind.Quick => "Быстрое сохранение",
            SlotKind.Auto => "Автосохранение",
            _ => CleanName(name),
        };
        var slot = new SaveSlot(path, kind, title, SaveGame.FormatVersion, world.PlayerCountry, world.Date, _clock());
        return new PendingSave(this, SaveGame.Serialize(world), slot);
    }

    public SaveSlot Save(World world, SlotKind kind, string? name = null, string? overwrite = null) =>
        Prepare(world, kind, name, overwrite).Commit();

    internal SaveSlot Commit(byte[] json, SaveSlot slot)
    {
        lock (_writeLock)
        {
            SaveGame.WriteSerialized(json, slot.Path);
            var meta = MetaPath(slot.Path);
            var temp = meta + ".tmp";
            File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(
                new SlotMeta(slot.Kind.ToString().ToLowerInvariant(), slot.Name, slot.Version, slot.PlayerCountry, slot.Date, slot.SavedAt),
                SlotJsonContext.Default.SlotMeta));
            File.Move(temp, meta, overwrite: true);
            return slot;
        }
    }

    public static World Load(GameData data, SaveSlot slot) => SaveGame.Read(data, slot.Path);

    public void Delete(SaveSlot slot)
    {
        lock (_writeLock)
        {
            File.Delete(MetaPath(slot.Path));
            File.Delete(slot.Path);
        }
    }

    /// <summary>Имя слота от игрока: без переводов строк и лишних пробелов, не длиннее <see cref="MaxNameLength"/>; пустое — «Сохранение».</summary>
    public static string CleanName(string? name)
    {
        var clean = string.Join(' ', (name ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (clean.Length > MaxNameLength)
            clean = clean[..MaxNameLength].TrimEnd();
        return clean.Length == 0 ? "Сохранение" : clean;
    }

    /// <summary>Свободный слот автосохранения, иначе самый старый.</summary>
    string NextAutoPath()
    {
        var existing = List().Where(s => s.Kind == SlotKind.Auto).ToDictionary(s => s.Path, StringComparer.Ordinal);
        var paths = Enumerable.Range(1, AutoSlots).Select(i => Path.Combine(Directory, $"auto-{i}{Extension}")).ToList();
        return paths.FirstOrDefault(p => !existing.ContainsKey(p))
            ?? paths.OrderBy(p => existing[p].SavedAt).ThenBy(p => p, StringComparer.Ordinal).First();
    }

    string NewManualPath()
    {
        var stamp = _clock().ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        for (var i = 0; ; i++)
        {
            var path = Path.Combine(Directory, $"save-{stamp}{(i == 0 ? "" : $"-{i}")}{Extension}");
            if (!File.Exists(path) && !File.Exists(MetaPath(path)))
                return path;
        }
    }

    static string MetaPath(string path) => path[..^Extension.Length] + MetaExtension;

    static SaveSlot? ReadMeta(string meta, string path)
    {
        try
        {
            var m = JsonSerializer.Deserialize(File.ReadAllBytes(meta), SlotJsonContext.Default.SlotMeta);
            if (m == null || !Enum.TryParse<SlotKind>(m.Kind, ignoreCase: true, out var kind))
                return null;
            return new SaveSlot(path, kind, m.Name, m.Version, m.PlayerCountry, m.Date, m.SavedAt);
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}

internal sealed record SlotMeta(string Kind, string Name, int Version, string? PlayerCountry, DateOnly Date, DateTime SavedAt);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower, WriteIndented = true)]
[JsonSerializable(typeof(SlotMeta))]
internal sealed partial class SlotJsonContext : JsonSerializerContext;
