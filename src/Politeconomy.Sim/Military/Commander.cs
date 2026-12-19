using Politeconomy.Sim.Government;

namespace Politeconomy.Sim.Military;

/// <summary>
/// Командующий армией страны: человек (талант — Person.Competence, лояльность — Person.Loyalty, известность —
/// Person.Popularity), амбиции, с какого дня на посту, сколько регионов взял и потерял. MODEL.md, «Вокруг фронта».
/// </summary>
public sealed class Commander
{
    public Character Person { get; set; } = new();
    public double Ambition { get; set; }
    public int Captured { get; set; }
    public int Lost { get; set; }

    public double Talent => Person.Competence;
    public double Loyalty => Person.Loyalty;
    public double Fame => Person.Popularity;
}

/// <summary>Помощь стране, которая воюет без нас: arms — оружие, volunteers — добровольцы, blockade — блокада противника.</summary>
public sealed class WarAid
{
    public string Donor { get; set; } = "";
    public int War { get; set; }
    /// <summary>Кому помогаем (главная страна стороны в этой войне).</summary>
    public string Recipient { get; set; } = "";
    public string Kind { get; set; } = "";
    public DateOnly Since { get; set; }
}

/// <summary>Учения у границы соседа: кто, у чьей границы, до какого дня.</summary>
public sealed class Exercise
{
    public string Country { get; set; } = "";
    public string Target { get; set; } = "";
    public DateOnly Since { get; set; }
    public DateOnly Until { get; set; }
}

/// <summary>Военная база страны Country на земле союзника Host.</summary>
public sealed class MilitaryBase
{
    public string Country { get; set; } = "";
    public string Host { get; set; } = "";
    public DateOnly Since { get; set; }
}
