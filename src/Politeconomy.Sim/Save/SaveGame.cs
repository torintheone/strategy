using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Save;

/// <summary>Сохранение партии: состояние мира в JSON, сжатое gzip. Постоянные данные берутся из data/.</summary>
public static class SaveGame
{
    public const int FormatVersion = 29;

    public static SaveState Capture(World world) => new(
        FormatVersion,
        world.Data.Scenario.Id,
        world.Date,
        world.Seed,
        world.Random.State,
        world.PlayerCountry,
        world.Countries
            .OrderBy(c => c.Id, StringComparer.Ordinal)
            .Select(c => new CountryState(
                c.Id,
                WorldFactory.SystemId(c.System),
                WorldFactory.IncomeId(c.Income),
                c.Stats
                    .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .Select(kv => new StatState(kv.Key, kv.Value.Value, kv.Value.Year, kv.Value.Source, kv.Value.Method, kv.Value.N,
                        kv.Value.Factors?.ToList()))
                    .ToList(),
                WorldFactory.RegimeId(c.Regime)))
            .ToList(),
        world.Regions
            .Where(r => r.IsOccupied || r.Owner != r.Info.Country)
            .OrderBy(r => r.Id, StringComparer.Ordinal)
            .Select(r => new RegionState(r.Id, r.Controller, r.Owner != r.Info.Country ? r.Owner : null))
            .ToList(),
        world.Economy,
        world.Demography,
        world.Society,
        world.Government,
        world.Journal,
        world.Laws,
        world.Budgets,
        world.History,
        world.Politics,
        world.Reign,
        world.Defeat,
        world.LastReign,
        world.Education,
        world.Health,
        world.Programs,
        world.Living,
        world.Energy,
        world.Infrastructure,
        world.Science,
        world.Diplomacy,
        world.Ai,
        world.War,
        world.Events,
        world.News,
        world.Goal,
        world.Agenda,
        world.Intelligence,
        world.Industry,
        world.Companies,
        world.RegionLife,
        world.Entourage);

    public static void Write(World world, Stream output)
    {
        using var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true);
        JsonSerializer.Serialize(gzip, Capture(world), SaveJsonContext.Default.SaveState);
    }

    /// <summary>Состояние мира в несжатом JSON. Быстрая часть сохранения: её нужно делать в потоке симуляции.</summary>
    public static byte[] Serialize(World world) =>
        JsonSerializer.SerializeToUtf8Bytes(Capture(world), SaveJsonContext.Default.SaveState);

    /// <summary>Сжать JSON из <see cref="Serialize"/> и записать в файл (через временный — файл не бывает записан наполовину). Можно в любом потоке.</summary>
    public static void WriteSerialized(byte[] json, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + ".tmp";
        using (var file = File.Create(temp))
        using (var gzip = new GZipStream(file, CompressionLevel.Optimal))
            gzip.Write(json);
        File.Move(temp, path, overwrite: true);
    }

    public static void Write(World world, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + ".tmp";
        using (var file = File.Create(temp))
            Write(world, file);
        File.Move(temp, path, overwrite: true);
    }

    public static World Read(GameData data, Stream input)
    {
        using var gzip = new GZipStream(input, CompressionMode.Decompress, leaveOpen: true);
        var state = JsonSerializer.Deserialize(gzip, SaveJsonContext.Default.SaveState)
            ?? throw new DataException("Файл сохранения пустой");
        return Restore(data, state);
    }

    public static World Read(GameData data, string path)
    {
        using var file = File.OpenRead(path);
        return Read(data, file);
    }

    public static World Restore(GameData data, SaveState state)
    {
        if (state.Version != FormatVersion)
            throw new DataException($"Сохранение версии {state.Version}, игра понимает версию {FormatVersion}");
        var records = data.Countries.Countries.ToDictionary(c => c.Id, StringComparer.Ordinal);
        var countries = new List<Country>();
        foreach (var cs in state.Countries)
        {
            if (!records.TryGetValue(cs.Id, out var record))
                throw new DataException($"В сохранении страна {cs.Id}, которой нет в данных");
            var country = new Country
            {
                Id = cs.Id,
                Info = record,
                System = WorldFactory.ParseSystem(cs.System),
                Income = WorldFactory.ParseIncome(cs.Income),
                Regime = WorldFactory.ParseRegime(cs.Regime),
            };
            foreach (var s in cs.Stats)
                country.Stats[s.Key] = new StatValue(s.Value, s.Year, s.Source, s.Method, s.N, s.Factors);
            countries.Add(country);
        }
        var saved = (state.Occupied ?? []).ToDictionary(r => r.Id, StringComparer.Ordinal);
        var regions = data.Regions.Regions
            .OrderBy(r => r.Id, StringComparer.Ordinal)
            .Select(r => new Region
            {
                Id = r.Id, Info = r,
                Owner = saved.GetValueOrDefault(r.Id)?.Owner ?? r.Country,
                Controller = saved.GetValueOrDefault(r.Id)?.Controller ?? r.Country,
            })
            .ToList();
        foreach (var id in saved.Keys.Where(id => regions.All(r => r.Id != id)))
            throw new DataException($"В сохранении регион {id}, которого нет в данных");
        return new World
        {
            Data = data,
            Date = state.Date,
            Seed = state.Seed,
            Random = DeterministicRandom.FromState(state.Rng),
            PlayerCountry = state.PlayerCountry,
            Countries = countries,
            Regions = regions,
            Economy = state.Economy,
            Demography = state.Demography,
            Society = state.Society,
            Government = state.Government,
            Journal = state.Journal ?? [],
            Laws = state.Laws,
            Budgets = state.Budgets,
            History = state.History,
            Politics = state.Politics,
            Reign = state.Reign,
            Defeat = state.Defeat,
            LastReign = state.LastReign,
            Education = state.Education,
            Health = state.Health,
            Programs = state.Programs,
            Living = state.Living,
            Energy = state.Energy,
            Infrastructure = state.Infrastructure,
            Science = state.Science,
            Diplomacy = state.Diplomacy,
            Ai = state.Ai,
            War = state.War,
            Events = state.Events,
            News = state.News,
            Goal = state.Goal,
            Agenda = state.Agenda,
            Intelligence = state.Intelligence,
            Industry = state.Industry,
            Companies = state.Companies,
            RegionLife = state.RegionLife,
            Entourage = state.Entourage,
        };
    }

    /// <summary>Отпечаток состояния: одинаковые миры дают одинаковую строку. Нужен для тестов детерминизма.</summary>
    public static string Hash(World world)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(Capture(world), SaveJsonContext.Default.SaveState);
        return Convert.ToHexString(SHA256.HashData(bytes));
    }
}

public sealed record SaveState(
    int Version,
    string Scenario,
    DateOnly Date,
    ulong Seed,
    ulong[] Rng,
    string? PlayerCountry,
    List<CountryState> Countries,
    List<RegionState>? Occupied = null,
    Economy.WorldEconomy? Economy = null,
    Demography.WorldDemography? Demography = null,
    Society.WorldSociety? Society = null,
    Government.WorldGovernment? Government = null,
    List<JournalEntry>? Journal = null,
    Laws.WorldLaws? Laws = null,
    Budget.WorldBudgets? Budgets = null,
    History.WorldHistory? History = null,
    Politics.WorldPolitics? Politics = null,
    Politics.Reign? Reign = null,
    Politics.Defeat? Defeat = null,
    Politics.ReignSummary? LastReign = null,
    Education.WorldEducation? Education = null,
    Health.WorldHealth? Health = null,
    Health.WorldPrograms? Programs = null,
    Living.WorldLiving? Living = null,
    Energy.WorldEnergy? Energy = null,
    Infrastructure.WorldInfrastructure? Infrastructure = null,
    Science.WorldScience? Science = null,
    Diplomacy.WorldDiplomacy? Diplomacy = null,
    Ai.WorldAi? Ai = null,
    Military.WorldWar? War = null,
    Events.WorldEvents? Events = null,
    News.WorldNews? News = null,
    Scenarios.ScenarioGoal? Goal = null,
    Agenda.WorldAgenda? Agenda = null,
    Intelligence.WorldIntelligence? Intelligence = null,
    Industry.WorldIndustry? Industry = null,
    Companies.WorldCompanies? Companies = null,
    Regions.WorldRegions? RegionLife = null,
    Entourage.WorldEntourage? Entourage = null);

/// <summary>Регион, который контролирует не владелец или который сменил владельца по мирному договору (Owner).</summary>
public sealed record RegionState(string Id, string Controller, string? Owner = null);

public sealed record CountryState(string Id, string System, string Income, List<StatState> Stats, string Regime = "democracy");

public sealed record StatState(string Key, double Value, int? Year, string Source, string? Method, int? N,
    List<StatFactor>? Factors = null);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(SaveState))]
internal sealed partial class SaveJsonContext : JsonSerializerContext;
