namespace Politeconomy.Sim.Data;

public sealed record ClassesFile(IReadOnlyList<ClassRecord> Classes, IReadOnlyList<IncomeLevelRecord> Levels);

/// <summary>
/// Ступень достатка: Upto — доход до стольких базовых корзин (у последней границы нет), Poor — считается бедностью,
/// Text — на что хватает денег.
/// </summary>
public sealed record IncomeLevelRecord(string Name, string Text, double? Upto = null, bool Poor = false);

/// <summary>
/// Класс населения: название, источник дохода, интересы, организованность, спокойный радикализм, норма сбережений,
/// доля в доходах от собственности, страх безработицы и чувствительность к инфляции. Поля описаны в data/classes.json.
/// </summary>
public sealed record ClassRecord(
    string Id,
    string Name,
    string Income,
    IReadOnlyList<string> Interests,
    double Organization,
    double Radicalism,
    double Saving,
    double Property,
    double JobRisk,
    double Inflation,
    string Color,
    string About,
    string? ShortName = null,
    IReadOnlyList<double>? Views = null,
    double Turnout = 0.6);
