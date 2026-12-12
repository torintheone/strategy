namespace Politeconomy.Sim.Data;

// Главное меню и обучение. Поля описаны в data/README.md, смысл — в MODEL.md, «Обучение и меню».

/// <summary>data/menu.json: шаги обучения первым шагам и титры (источники, шрифты, движок и их лицензии).</summary>
public sealed record MenuFile(IReadOnlyList<TutorialStepRecord> Tutorial, IReadOnlyList<CreditsSectionRecord> Credits);

/// <summary>
/// Шаг обучения: заголовок, текст подсказки и условие перехода к следующему шагу (Until) — «next» (кнопка «Дальше»)
/// или действие игрока, см. <see cref="Tutorial.TutorialTriggers"/>.
/// </summary>
public sealed record TutorialStepRecord(string Id, string Title, string Text, string Until);

/// <summary>Раздел титров: заголовок и строки.</summary>
public sealed record CreditsSectionRecord(string Title, IReadOnlyList<CreditsLineRecord> Lines);

/// <summary>Строка титров: что, чьё, на каких условиях. Author и License можно не указывать.</summary>
public sealed record CreditsLineRecord(string Name, string? Author = null, string? License = null);
