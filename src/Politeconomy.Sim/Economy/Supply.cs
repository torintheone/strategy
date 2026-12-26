using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Economy;

/// <summary>
/// Обеспеченность отрасли энергией, инфраструктурой, сырьём и деталями: во сколько раз выпуск меньше, чем мог бы быть, из-за
/// веерных отключений, перегруженной инфраструктуры и нехватки поставок и как на него повлияло управление государственными компаниями (1 — ничто не мешает). MODEL.md, «Производство».
/// </summary>
public static class Supply
{
    public static double Factor(World world, string country, int industry)
    {
        var energy = world.Energy?.Countries.GetValueOrDefault(country)?.Cut;
        var infrastructure = world.Infrastructure?.Countries.GetValueOrDefault(country)?.Cut;
        var chains = world.Industry?.Countries.GetValueOrDefault(country)?.Cut;
        var companies = world.Companies?.Countries.GetValueOrDefault(country)?.OutputFactor;
        return (energy != null && industry < energy.Length ? 1 - energy[industry] : 1)
               * (infrastructure != null && industry < infrastructure.Length ? 1 - infrastructure[industry] : 1)
               * (chains != null && industry < chains.Length ? 1 - chains[industry] : 1)
               * (companies != null && industry < companies.Length ? companies[industry] : 1)
               * Military.WarModel.Output(world, country);
    }
}
