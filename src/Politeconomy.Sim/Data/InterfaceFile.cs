namespace Politeconomy.Sim.Data;

// Главный экран: разделы нижней панели и показатели справа вверху. Поля описаны в data/README.md.

/// <summary>data/interface.json: разделы и экраны, показатели состояния страны и слова о них, карточка страны, куда ведут уведомления (вид записи журнала и экран).</summary>
public sealed record InterfaceFile(IReadOnlyList<SectionRecord> Sections, IReadOnlyList<StatusRecord> Status, DossierRecord Dossier,
    IReadOnlyDictionary<string, string> Journal);

/// <summary>Карточка страны: показатели наверху и слова об отношениях с нами.</summary>
public sealed record DossierRecord(IReadOnlyList<string> Stats, IReadOnlyList<StatusLevelRecord> Relations)
{
    public StatusLevelRecord RelationsLevel(double value) => StatusLevelRecord.Of(Relations, value);
}

/// <summary>Раздел нижней панели: подпись, значок и экраны в его меню.</summary>
public sealed record SectionRecord(string Id, string Name, string Icon, IReadOnlyList<ScreenRecord> Screens);

/// <summary>Экран в меню раздела: название, пояснение в одну строку и клавиша.</summary>
public sealed record ScreenRecord(string Id, string Name, string Hint, string Key);

/// <summary>Показатель состояния страны; Short есть у главных — они видны всегда, остальные — в карточке.</summary>
public sealed record StatusRecord(string Indicator, string Name, IReadOnlyList<StatusLevelRecord> Levels, string? Short = null)
{
    /// <summary>Слова о значении: первый уровень, граница которого выше значения.</summary>
    public StatusLevelRecord LevelOf(double value) => StatusLevelRecord.Of(Levels, value);
}

/// <summary>Уровень показателя: верхняя граница (у последнего её нет), слова и тон — good, bad или neutral.</summary>
public sealed record StatusLevelRecord(string Text, string Tone, double? Below = null)
{
    public static StatusLevelRecord Of(IReadOnlyList<StatusLevelRecord> levels, double value) =>
        levels.First(l => l.Below is not { } below || value < below);
}
