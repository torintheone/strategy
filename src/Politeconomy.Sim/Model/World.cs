using Politeconomy.Sim.Data;

namespace Politeconomy.Sim.Model;

/// <summary>
/// Значение показателя и его происхождение — из него строится подсказка «почему».
/// Factors — из чего складывается значение, рассчитанное моделью (для подсказки).
/// </summary>
public sealed record StatValue(double Value, int? Year, string Source, string? Method = null, int? N = null,
    IReadOnlyList<StatFactor>? Factors = null)
{
    /// <summary>Значение не из источника, а оценка: заполнение пропуска или расчёт из других показателей.</summary>
    public bool IsEstimate => Source is StatSources.Fill or StatSources.Derived;
}

/// <summary>Слагаемое или причина значения показателя. Format — как в indicators.json (percent, percent_signed…).</summary>
public sealed record StatFactor(string Label, double Value, string Format);

public static class StatSources
{
    public const string Fill = "fill";
    public const string Derived = "derived";
    public const string Model = "model";
}

public enum PoliticalSystem
{
    PresidentialRepublic,
    ParliamentaryRepublic,
    SemiPresidential,
    ConstitutionalMonarchy,
    AbsoluteMonarchy,
    OnePartyState,
    MilitaryRegime,
}

/// <summary>Режим: насколько власть на деле сменяема. Демократия — свободные выборы, гибридный — с перекосом, авторитарный — без.</summary>
public enum Regime
{
    Democracy,
    Hybrid,
    Authoritarian,
}

public enum IncomeGroup
{
    Low,
    LowerMiddle,
    UpperMiddle,
    High,
}

/// <summary>Страна: постоянное описание из данных и изменяемое состояние модели.</summary>
public sealed class Country
{
    public required string Id { get; init; }
    public required CountryRecord Info { get; init; }
    public required PoliticalSystem System { get; set; }
    public Regime Regime { get; set; }
    public required IncomeGroup Income { get; set; }

    /// <summary>Текущие показатели. Значения неизменяемые: модель заменяет запись целиком.</summary>
    public Dictionary<string, StatValue> Stats { get; } = new(StringComparer.Ordinal);

    public string Name => Info.Name;

    /// <summary>Где лежат поправки страны к модели: рассчитанное, не сохраняется.</summary>
    internal Laws.EffectSources? EffectSources { get; set; }

    public double Stat(string id) => Stats.TryGetValue(id, out var v) ? v.Value : double.NaN;
}

/// <summary>
/// Регион страны. Owner — страна, которой регион принадлежит по международному праву (на старте — по данным,
/// меняется только мирным договором); Controller — страна, которая его фактически контролирует. Они расходятся при
/// оккупации и войне.
/// </summary>
public sealed class Region
{
    public required string Id { get; init; }
    public required RegionRecord Info { get; init; }
    public required string Owner { get; set; }
    public required string Controller { get; set; }

    public string Name => Info.Name;
    public bool IsOccupied => Controller != Owner;
}

/// <summary>Запись журнала: дата, страна, вид (appointment, retirement, vote…) и текст для игрока.</summary>
public sealed record JournalEntry(DateOnly Date, string Country, string Kind, string Text);

/// <summary>Полное состояние партии. Меняется только в потоке симуляции.</summary>
public sealed class World
{
    public required GameData Data { get; init; }
    public required DateOnly Date { get; set; }
    public required DeterministicRandom Random { get; init; }
    public required ulong Seed { get; init; }
    public string? PlayerCountry { get; set; }
    public required IReadOnlyList<Country> Countries { get; init; }
    public required IReadOnlyList<Region> Regions { get; init; }

    /// <summary>Состояние экономики всех стран; создаётся <see cref="Economy.EconomyModel.Setup"/>.</summary>
    public Economy.WorldEconomy? Economy { get; set; }

    /// <summary>Население по возрастам и полу; создаётся <see cref="Demography.DemographyModel.Setup"/>.</summary>
    public Demography.WorldDemography? Demography { get; set; }

    /// <summary>Классы населения; создаются <see cref="Society.SocietyModel.Setup"/>.</summary>
    public Society.WorldSociety? Society { get; set; }

    /// <summary>Образование: охват, качество, квалификация рабочей силы; создаётся <see cref="Education.EducationModel.Setup"/>.</summary>
    public Education.WorldEducation? Education { get; set; }

    /// <summary>Здравоохранение: врачи, койки, доступность, здоровье; создаётся <see cref="Health.HealthModel.Setup"/>.</summary>
    public Health.WorldHealth? Health { get; set; }

    /// <summary>Программы ведомств: какие работают сейчас и на старте.</summary>
    public Health.WorldPrograms? Programs { get; set; }

    /// <summary>Жильё, преступность, загрязнение; создаются <see cref="Living.LivingModel.Setup"/>.</summary>
    public Living.WorldLiving? Living { get; set; }

    /// <summary>Электроэнергетика: станции, спрос, нехватка, цена; создаётся <see cref="Energy.EnergyModel.Setup"/>.</summary>
    public Energy.WorldEnergy? Energy { get; set; }

    /// <summary>Инфраструктура и стройки игрока; создаётся <see cref="Infrastructure.InfrastructureModel.Setup"/>.</summary>
    public Infrastructure.WorldInfrastructure? Infrastructure { get; set; }

    /// <summary>Отрасли и цепочки поставок; создаётся <see cref="Industry.IndustryModel.Setup"/>.</summary>
    public Industry.WorldIndustry? Industry { get; set; }

    /// <summary>Крупные компании отраслей; создаются <see cref="Companies.CompanyModel.Setup"/>.</summary>
    public Companies.WorldCompanies? Companies { get; set; }

    /// <summary>Доход, безработица и настроение регионов, помощь им; создаётся <see cref="Regions.RegionModel.Setup"/>.</summary>
    public Regions.WorldRegions? RegionLife { get; set; }
    /// <summary>Окружение игрока: амбиции, дружба, вражда и бывшие соратники; null — игрок ещё не выбрал страну.</summary>
    public Entourage.WorldEntourage? Entourage { get; set; }

    /// <summary>Наука и технологии; создаётся <see cref="Science.ScienceModel.Setup"/>.</summary>
    public Science.WorldScience? Science { get; set; }

    /// <summary>Дипломатия: договоры, память о событиях, отношения и торговля пар; создаётся <see cref="Diplomacy.DiplomacyModel.Setup"/>.</summary>
    public Diplomacy.WorldDiplomacy? Diplomacy { get; set; }

    /// <summary>ИИ правительств стран без игрока: приоритеты, сроки решений, журнал; создаётся <see cref="Ai.AiModel.Setup"/>.</summary>
    public Ai.WorldAi? Ai { get; set; }

    /// <summary>Армии, войны и перемирия; создаётся <see cref="Military.WarModel.Setup"/>.</summary>
    public Military.WorldWar? War { get; set; }

    /// <summary>События стран: что ждёт решения, какие последствия действуют, что придёт позже. Создаёт <see cref="Events.EventModel.Setup"/>.</summary>
    public Events.WorldEvents? Events { get; set; }

    /// <summary>Лента новостей и память о показателях, о которых уже сообщали. Создаёт <see cref="News.NewsModel.Setup"/>.</summary>
    public News.WorldNews? News { get; set; }

    /// <summary>Правительства и парламенты; создаются <see cref="Government.GovernmentModel.Setup"/>.</summary>
    public Government.WorldGovernment? Government { get; set; }

    /// <summary>Законы стран: действующие варианты, законопроекты, поправки к модели; создаются <see cref="Laws.LawModel.Setup"/>.</summary>
    public Laws.WorldLaws? Laws { get; set; }

    /// <summary>Взгляды, партии и опросы; null — политика не создана.</summary>
    public Politics.WorldPolitics? Politics { get; set; }

    /// <summary>Правление игрока (с какой даты, показатели на начало); null — игрок ещё не выбрал страну.</summary>
    public Politics.Reign? Reign { get; set; }

    /// <summary>Игрок проиграл выборы и ещё не решил, продолжать ли.</summary>
    public Politics.Defeat? Defeat { get; set; }

    /// <summary>Итоги последнего закончившегося правления игрока.</summary>
    public Politics.ReignSummary? LastReign { get; set; }

    /// <summary>Цель сценария, который играет игрок (и её итог); null — свободная игра. Создаёт <see cref="Scenarios.ScenarioModel.Start"/>.</summary>
    /// <summary>Повестка страны игрока: задачи от министров и партии, подсказки министров. Создаёт <see cref="Agenda.AgendaModel.Setup"/>.</summary>
    public Agenda.WorldAgenda? Agenda { get; set; }

    /// <summary>Разведка стран: службы, агентурные сети, контрразведка, досье. Создаёт <see cref="Intelligence.IntelligenceModel.Setup"/>.</summary>
    public Intelligence.WorldIntelligence? Intelligence { get; set; }

    public Scenarios.ScenarioGoal? Goal { get; set; }

    /// <summary>История показателей по годам (для графиков); создаётся <see cref="History.HistoryModel.Setup"/>.</summary>
    public History.WorldHistory? History { get; set; }

    /// <summary>Бюджетный процесс страны игрока (проект, голосования, поправки).</summary>
    public Budget.WorldBudgets? Budgets { get; set; }

    /// <summary>Журнал важных событий: отставки, назначения, голосования. Новые — в конце.</summary>
    public List<JournalEntry> Journal { get; set; } = [];

    public const int JournalLimit = 300;

    /// <summary>
    /// Записать событие в журнал (старые записи сверх лимита удаляются). Запись может стать новостью: источник
    /// новости — news, а если он не задан — вид записи (kind); какие источники идут в ленту — data/news.json → sources.
    /// </summary>
    public void Log(string country, string kind, string text, string? news = null)
    {
        Journal.Add(new JournalEntry(Date, country, kind, text));
        if (Journal.Count > JournalLimit)
            Journal.RemoveRange(0, Journal.Count - JournalLimit);
        Sim.News.NewsModel.Report(this, country, news ?? kind, text);
    }

    readonly Dictionary<string, Country> _byId = new(StringComparer.Ordinal);
    readonly Dictionary<string, Region> _regionsById = new(StringComparer.Ordinal);

    public Country this[string id] => ById(id) ?? throw new KeyNotFoundException($"Нет страны {id}");

    public Country? ById(string id)
    {
        if (_byId.Count == 0)
            foreach (var c in Countries)
                _byId[c.Id] = c;
        return _byId.GetValueOrDefault(id);
    }

    public Region? RegionById(string id)
    {
        if (_regionsById.Count == 0)
            foreach (var r in Regions)
                _regionsById[r.Id] = r;
        return _regionsById.GetValueOrDefault(id);
    }

    /// <summary>Регионы, которые страна фактически контролирует (свои и занятые).</summary>
    public IEnumerable<Region> RegionsControlledBy(string country) => Regions.Where(r => r.Controller == country);

    /// <summary>Передать контроль над регионом другой стране: захват в войне, мирный договор или возврат.</summary>
    public void TransferControl(string regionId, string controller)
    {
        var region = RegionById(regionId) ?? throw new KeyNotFoundException($"Нет региона {regionId}");
        if (ById(controller) is null)
            throw new KeyNotFoundException($"Нет страны {controller}");
        region.Controller = controller;
        ForgetRegionLife();
    }

    /// <summary>Границы сменились: доход и настроение регионов, посчитанные в этом месяце, больше не верны.</summary>
    void ForgetRegionLife()
    {
        if (RegionLife != null)
            Sim.Regions.RegionModel.Forget(this);
    }

    /// <summary>Передать регион другой стране насовсем (мирный договор): она и владеет, и контролирует.</summary>
    public void TransferOwnership(string regionId, string owner)
    {
        var region = RegionById(regionId) ?? throw new KeyNotFoundException($"Нет региона {regionId}");
        if (ById(owner) is null)
            throw new KeyNotFoundException($"Нет страны {owner}");
        region.Owner = owner;
        region.Controller = owner;
        ForgetRegionLife();
    }
}
