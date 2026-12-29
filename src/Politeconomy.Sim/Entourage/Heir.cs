namespace Politeconomy.Sim.Entourage;

/// <summary>Преемник: министр или губернатор, которого вы готовите на своё место.</summary>
public sealed class Heir
{
    public int Person { get; set; }
    public DateOnly Since { get; set; }
    /// <summary>Насколько готов править, 0–100.</summary>
    public double Ready { get; set; }
    /// <summary>Когда вы в последний раз давали ему важное дело.</summary>
    public DateOnly? Task { get; set; }
    /// <summary>Вы уже знаете, что он торопит вас.</summary>
    public bool Rushing { get; set; }
}
