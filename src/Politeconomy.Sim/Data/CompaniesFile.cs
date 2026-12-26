namespace Politeconomy.Sim.Data;

/// <summary>data/companies.json: в каких отраслях есть крупные компании, чем они заняты и как называются. Описание полей — data/README.md.</summary>
public sealed record CompaniesFile(IReadOnlyList<string> Names, IReadOnlyList<string> Banned, IReadOnlyList<CompanyIndustryRecord> Industries)
{
    public CompanyBranchRecord Branch(string industry, string branch)
    {
        foreach (var i in Industries)
            if (i.Industry == industry)
                foreach (var b in i.Branches)
                    if (b.Id == branch)
                        return b;
        throw new KeyNotFoundException($"Нет направления «{industry}/{branch}» в data/companies.json");
    }
}

/// <summary>Отрасль: какую часть выпуска делают крупные компании, обычная доля государственных и иностранных, направления.</summary>
public sealed record CompanyIndustryRecord(string Industry, double Big, double State, double Foreign, IReadOnlyList<CompanyBranchRecord> Branches);

/// <summary>
/// Направление: что делает компания, его доля, слова для названий, нормы расхода товаров (null — как у отрасли), во сколько
/// раз больше обычного нужно электричества, с какого выпуска отрасли (долл. в год) такие компании есть.
/// </summary>
public sealed record CompanyBranchRecord(string Id, string Name, double Weight, IReadOnlyList<string> Words,
    IReadOnlyDictionary<string, double>? Needs = null, double Power = 1, double MinOutput = 0);

/// <summary>Коэффициенты компаний из data/balance.json (раздел companies); что значит каждый — там же, в _comment.</summary>
public sealed class CompaniesBalance
{
    public IReadOnlyList<double> SizeSteps { get; init; } = [1e9, 1e10, 1e11, 5e11];
    public double MinShare { get; init; } = 0.001;
    public double CommunistState { get; init; } = 2.5;
    public IReadOnlyList<double> RegimeState { get; init; } = [0.6, 1.1, 1.5];
    public IReadOnlyList<double> ForeignIncome { get; init; } = [1.4, 1.2, 0.9, 0.6];
    public double Family { get; init; } = 0.5;
    public double Labor { get; init; } = 0.45;
    public double Electricity { get; init; } = 0.03;
    public double StickyWages { get; init; } = 0.6;
    public double Equipment { get; init; } = 0.7;
    public double EquipmentMax { get; init; } = 0.6;
    public double Debt { get; init; } = 0.3;
    public double RateMin { get; init; } = 0.01;
    public double RateMax { get; init; } = 0.15;
    public double Tax { get; init; } = 0.25;
    public double EfficiencySpread { get; init; } = 0.04;
    public double EfficiencyMemory { get; init; } = 0.8;
    public double EfficiencyMax { get; init; } = 0.12;
    public double StateEfficiency { get; init; } = -0.02;
    public double CorruptionEfficiency { get; init; } = -0.04;
    public double ShareSpeed { get; init; } = 0.5;
    public double ShareMax { get; init; } = 0.08;
    public int LossYears { get; init; } = 3;
    public double LossMargin { get; init; } = -0.02;
    public double BankruptChance { get; init; } = 0.35;
}
