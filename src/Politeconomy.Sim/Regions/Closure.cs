namespace Politeconomy.Sim.Regions;

/// <summary>
/// Предприятие, которое хозяин собирается закрыть. Points — на сколько вырастет безработица региона (п. п.), Wages — зарплаты
/// работников (% ВВП страны в год): от них считается цена решений. Decision — что решено (region_economy.json → closures → choices),
/// null — ждёт ответа до Deadline; Until — до какого дня идут деньги, Cost — сколько (% ВВП в год).
/// </summary>
public sealed class PlantClosure
{
    public int Id { get; set; }
    public string Region { get; set; } = "";
    public int Company { get; set; }
    public string Name { get; set; } = "";
    public string Industry { get; set; } = "";
    public double Jobs { get; set; }
    public double Points { get; set; }
    public double Wages { get; set; }
    public DateOnly Announced { get; set; }
    public DateOnly Deadline { get; set; }
    public string? Decision { get; set; }
    public DateOnly? Until { get; set; }
    public double Cost { get; set; }
}
