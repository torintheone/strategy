using Politeconomy.Sim.Data;

namespace Politeconomy.Sim.Tutorial;

/// <summary>Что игрок сейчас видит и что уже сделал — по этому обучение решает, выполнен ли шаг.</summary>
/// <param name="Screens">Экраны, которые игрок уже открывал (government, budget…).</param>
/// <param name="NewsSeen">Игрок уже открывал список новостей.</param>
public sealed record TutorialFacts(bool CountrySelected, bool Playing, bool Running, bool MapModeChanged, IReadOnlyCollection<string> Screens, bool NewsSeen);

/// <summary>
/// Обучение первым шагам: идёт по шагам из data/menu.json. Шаг с условием-действием засчитывается, как только игрок
/// его сделал (в том числе раньше, чем дошёл до подсказки); шаг «next» ждёт кнопки «Дальше». Состояние — только в
/// интерфейсе, в мир и сохранения не попадает.
/// </summary>
public sealed class TutorialGuide(IReadOnlyList<TutorialStepRecord> steps)
{
    public IReadOnlyList<TutorialStepRecord> Steps { get; } = steps;
    public int Index { get; private set; }
    public bool Finished => Index >= Steps.Count;
    public TutorialStepRecord? Current => Finished ? null : Steps[Index];

    /// <summary>Пропустить выполненные шаги. true — шаг сменился.</summary>
    public bool Update(TutorialFacts facts)
    {
        var start = Index;
        while (Current is { } step && Met(step.Until, facts))
            Index++;
        return Index != start;
    }

    /// <summary>Кнопка «Дальше»: работает только на шагах «next».</summary>
    public bool Next()
    {
        if (Current?.Until != TutorialTriggers.Next)
            return false;
        Index++;
        return true;
    }

    /// <summary>«Пропустить обучение».</summary>
    public void Skip() => Index = Steps.Count;

    public static bool Met(string until, TutorialFacts f) => until switch
    {
        TutorialTriggers.Next => false,
        TutorialTriggers.CountrySelected => f.CountrySelected || f.Playing,
        TutorialTriggers.Playing => f.Playing,
        TutorialTriggers.Running => f.Running,
        TutorialTriggers.MapMode => f.MapModeChanged,
        TutorialTriggers.News => f.NewsSeen,
        _ when until.StartsWith(TutorialTriggers.ScreenPrefix, StringComparison.Ordinal) => f.Screens.Contains(until[TutorialTriggers.ScreenPrefix.Length..]),
        _ => false,
    };
}
