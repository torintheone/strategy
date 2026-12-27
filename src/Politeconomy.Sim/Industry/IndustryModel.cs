using Politeconomy.Sim.Data;
using Politeconomy.Sim.Economy;
using Politeconomy.Sim.Engine;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Industry;

/// <summary>
/// Отрасли и цепочки поставок. Каждой отрасли нужны чужие товары: автозаводу — металл, электроника и пластик, металлургии —
/// руда и уголь. Чего страна не делает сама, она ввозит. Если импорт отрезан санкциями или блокадой, если свой выпуск
/// резко упал или товара не хватает во всём мире — заводы стоят. В спокойном мире нехватки нет: на старте всё сходится.
/// Игрок может поддержать до трёх отраслей деньгами. MODEL.md, «Отрасли и цепочки поставок».
/// </summary>
public static class IndustryModel
{
    public static IReadOnlyList<ISimSystem> Systems() => [new Systems.IndustrySystem()];

    /// <summary>Нормы расхода по номерам: [отрасль][товар] и номер отрасли, которая делает товар.</summary>
    sealed record Table(double[][] Needs, double[] Sum, int[] Maker);

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<GameData, Table> Tables = new();

    static Table For(GameData data) => Tables.GetValue(data, d =>
    {
        var industries = d.Industries.Industries;
        var goods = d.Chains.Goods;
        var records = d.Chains.Industries.ToDictionary(c => c.Industry, StringComparer.Ordinal);
        var needs = industries.Select(i => goods.Select(g => records.GetValueOrDefault(i.Id)?.Needs.GetValueOrDefault(g.Industry) ?? 0).ToArray()).ToArray();
        var maker = goods.Select(g => Index(d, g.Industry)).ToArray();
        return new Table(needs, needs.Select(n => n.Sum()).ToArray(), maker);
    });

    static int Index(GameData data, string industry)
    {
        var industries = data.Industries.Industries;
        for (var i = 0; i < industries.Count; i++)
            if (industries[i].Id == industry)
                return i;
        return -1;
    }

    public static void Setup(World world)
    {
        var data = world.Data;
        var table = For(data);
        var (n, m) = (data.Industries.Industries.Count, data.Chains.Goods.Count);
        var w = new WorldIndustry
        {
            Final = new double[m], Scale = new double[m],
            Norm = Enumerable.Repeat(1.0, m).ToArray(), Available = Enumerable.Repeat(1.0, m).ToArray(),
        };
        world.Industry = w;
        var gdp = world.Countries.Sum(c => world.Economy![c.Id].Output.Sum());
        for (var g = 0; g < m; g++)
        {
            double made = 0, used = 0;
            foreach (var country in world.Countries)
            {
                var output = world.Economy![country.Id].Output;
                made += output[table.Maker[g]];
                for (var i = 0; i < n; i++)
                    used += table.Needs[i][g] * output[i];
            }
            w.Scale[g] = used > 0 ? Math.Min(1, data.IndustryBalance.IndustrialUse * made / used) : 1;
            w.Final[g] = gdp > 0 ? Math.Max(0, made - used * w.Scale[g]) / gdp : 0;
        }
        foreach (var country in world.Countries)
        {
            var e = world.Economy![country.Id];
            var c = new CountryIndustry
            {
                DemandGoods = new double[m], OwnGoods = new double[m], LinkGoods = new double[m], MissingGoods = new double[m],
                PriceGoods = Enumerable.Repeat(1.0, m).ToArray(),
                Cut = new double[n], Growth = new double[n], LastOutput = (double[])e.Output.Clone(),
            };
            Demand(data, table, w, e, c);
            for (var g = 0; g < m; g++)
                c.LinkGoods[g] = 1 - c.OwnGoods[g];
            w.Countries[country.Id] = c;
        }
    }

    /// <summary>Сохранение, сделанное до появления цепочек: привычным считается то, что есть сейчас.</summary>
    public static void Ensure(World world)
    {
        if (world.Industry == null && world.Economy != null)
            Setup(world);
    }

    /// <summary>Сколько каждого товара нужно отраслям и людям и какую долю страна делает сама.</summary>
    static void Demand(GameData data, Table table, WorldIndustry w, CountryEconomy e, CountryIndustry c)
    {
        var total = e.Output.Sum();
        for (var g = 0; g < c.DemandGoods.Length; g++)
        {
            var need = w.Final[g] * total;
            for (var i = 0; i < e.Output.Length; i++)
                need += table.Needs[i][g] * w.Scale[g] * e.Output[i];
            c.DemandGoods[g] = need;
            c.OwnGoods[g] = need > 0 ? Math.Min(1, e.Output[table.Maker[g]] / need) : 1;
        }
    }

    public static void Update(World world)
    {
        var data = world.Data;
        var b = data.IndustryBalance;
        var table = For(data);
        var w = world.Industry!;
        var m = w.Final.Length;
        var made = new double[m];
        var needed = new double[m];
        foreach (var country in world.Countries)
        {
            var e = world.Economy![country.Id];
            var c = w[country.Id];
            Demand(data, table, w, e, c);
            for (var g = 0; g < m; g++)
            {
                made[g] += e.Output[table.Maker[g]];
                needed[g] += c.DemandGoods[g];
            }
        }
        for (var g = 0; g < m; g++)
        {
            var ratio = needed[g] > 0 ? made[g] / needed[g] : 1;
            w.Available[g] = Math.Clamp(ratio / Math.Max(0.01, w.Norm[g]), 0, 1);
            w.Norm[g] += (ratio - w.Norm[g]) / (12 * b.WorldAdaptYears);
        }
        SupplyDeals.Month(world);
        foreach (var country in world.Countries)
            Update(world, country, w, w[country.Id], table, b);
    }

    static void Update(World world, Country country, WorldIndustry w, CountryIndustry c, Table table, IndustryBalance b)
    {
        var data = world.Data;
        var e = world.Economy![country.Id];
        var industries = data.Industries.Industries;
        var goods = data.Chains.Goods;

        // Санкции и блокады закрывают рынки; часть удаётся купить в обход.
        var trade = Math.Clamp(world.Diplomacy?.Countries.GetValueOrDefault(country.Id)?.TradeFactor ?? 1, 0, 1);
        var access = 1 - (1 - trade) * (1 - b.Bypass);
        for (var g = 0; g < goods.Count; g++)
        {
            var abroad = 1 - c.OwnGoods[g];
            // Обещанное по договорам приходит и при санкциях третьих стран, и при нехватке в мире; остальное — как повезёт.
            var promised = c.DealGoods.Length > 0 ? Math.Min(abroad, c.DealGoods[g]) : 0;
            var bought = promised + Math.Min(abroad - promised, Math.Max(0, c.LinkGoods[g] - promised) + b.ImportSlack) * access * w.Available[g];
            c.MissingGoods[g] = Math.Max(0, abroad - bought);
            c.LinkGoods[g] += (abroad - c.LinkGoods[g]) / b.ImportMonths;
        }

        var power = world.Energy?.Countries.GetValueOrDefault(country.Id)?.CostRatio ?? 1;
        for (var g = 0; g < goods.Count; g++)
        {
            var price = goods[g].Price switch
            {
                "oil" => world.Economy.OilPrice,
                "ores" => world.Economy.OresPrice,
                "food" => world.Economy.FoodPrice,
                _ => 1 + b.CostPass * CostChange(data, table, w, c, table.Maker[g], power),
            };
            c.PriceGoods[g] = price * (1 + b.ShortagePrice * c.MissingGoods[g]);
        }

        for (var i = 0; i < industries.Count; i++)
        {
            var cut = 0.0;
            for (var g = 0; g < goods.Count; g++)
                cut += table.Needs[i][g] / (1 + table.Sum[i]) * c.MissingGoods[g];
            c.Cut[i] = Math.Min(b.CutMax, b.ShortageCut * cut);
        }

        if (world.Date.Month == 1)
            for (var i = 0; i < industries.Count; i++)
            {
                c.Growth[i] = c.LastOutput[i] > 0 ? e.Output[i] / c.LastOutput[i] - 1 : 0;
                c.LastOutput[i] = e.Output[i];
            }
        PaySupport(world, country, c, e, b);
        if (world.PlayerCountry == country.Id)
            Alert(world, country.Id, c, table, b);
    }

    /// <summary>Насколько выросли затраты отрасли на товары и электричество (доля её полной стоимости).</summary>
    static double CostChange(GameData data, Table table, WorldIndustry w, CountryIndustry c, int industry, double power)
    {
        var sum = 0.0;
        for (var g = 0; g < c.PriceGoods.Length; g++)
            sum += table.Needs[industry][g] * w.Scale[g] * (SupplyDeals.Paid(c, g) - 1);
        var electricity = 0.03 * data.Energy.Intensity.GetValueOrDefault(data.Industries.Industries[industry].Id, 1);
        return (sum + electricity * (power - 1)) / (1 + table.Sum[industry]);
    }

    /// <summary>Деньги поддержки уходят из бюджета и становятся новыми мощностями отрасли; часть теряется из-за коррупции.</summary>
    static void PaySupport(World world, Country country, CountryIndustry c, CountryEconomy e, IndustryBalance b)
    {
        if (c.Support.Count == 0)
            return;
        var corruption = country.Stat("corruption_index") is var v && double.IsFinite(v) ? v : 50;
        var yield = b.SupportReturn * (1 - b.SupportCorruption * Math.Clamp(corruption / 100, 0, 1));
        foreach (var (id, level) in c.Support)
        {
            var i = Index(world.Data, id);
            e.Capital[i] += b.SupportRates[level] * e.Output[i] * yield / 12;
        }
        Recompute(world, country.Id);
    }

    /// <summary>Цена поддержки одной отрасли на ступени, % ВВП в год.</summary>
    public static double SupportCost(World world, string country, string industry, int level)
    {
        var e = world.Economy![country];
        var i = Index(world.Data, industry);
        return i >= 0 && e.RealGdp > 0 ? world.Data.IndustryBalance.SupportRates[level] * e.Output[i] / e.RealGdp * 100 : 0;
    }

    internal static void Recompute(World world, string country)
    {
        var c = world.Industry![country];
        c.Effects.Clear();
        foreach (var (id, level) in c.Support)
        {
            var key = id == "agriculture" ? "spending.agriculture" : "spending.industry";
            c.Effects[key] = c.Effects.GetValueOrDefault(key) + SupportCost(world, country, id, level);
        }
        SupplyDeals.AddEffect(world, country, c);
    }

    /// <summary>Можно ли поддерживать отрасль: не бюджетная, есть в стране, и не занято ли место другими; null — можно.</summary>
    public static string? WhyNot(World world, string country, string industry)
    {
        var i = Index(world.Data, industry);
        if (i < 0 || world.Industry?.Countries.GetValueOrDefault(country) is not { } c)
            return "нет такой отрасли";
        if (world.Data.Industries.Industries[i].Kind == "public")
            return "эта отрасль и так живёт на деньги бюджета";
        if (world.Economy![country].Tfp[i] <= 0)
            return "в стране нет этой отрасли";
        return !c.Support.ContainsKey(industry) && c.Support.Count >= world.Data.IndustryBalance.SupportLimit
            ? $"приоритетных отраслей не больше {world.Data.IndustryBalance.SupportLimit}" : null;
    }

    /// <summary>Игрок назначает ступень поддержки (0 — снять). Действует сразу, без парламента, как программы ведомств.</summary>
    public static bool SetSupport(World world, string country, string industry, int level)
    {
        if (world.PlayerCountry != country || level < 0 || level >= world.Data.IndustryBalance.SupportRates.Count
            || world.Industry?.Countries.GetValueOrDefault(country) is not { } c || c.Support.GetValueOrDefault(industry) == level
            || level > 0 && WhyNot(world, country, industry) != null)
            return false;
        if (level == 0)
            c.Support.Remove(industry);
        else
            c.Support[industry] = level;
        Recompute(world, country);
        var name = Fmt.Quote(world.Data.Industries.Industries[Index(world.Data, industry)].Name);
        world.Log(country, "industry", level == 0
            ? $"Государство больше не поддерживает отрасль {name}."
            : $"Приоритетная отрасль {name}: поддержка — {Fmt.Number(SupportCost(world, country, industry, level), 2)}% ВВП в год.");
        return true;
    }

    static void Alert(World world, string country, CountryIndustry c, Table table, IndustryBalance b)
    {
        var industries = world.Data.Industries.Industries;
        for (var i = 0; i < industries.Count; i++)
        {
            var id = industries[i].Id;
            if (c.Cut[i] < b.AlertCut / 2)
                c.Alerts.Remove(id);
            if (c.Cut[i] < b.AlertCut || !c.Alerts.Add(id))
                continue;
            var worst = 0;
            for (var g = 1; g < c.MissingGoods.Length; g++)
                if (table.Needs[i][g] * c.MissingGoods[g] > table.Needs[i][worst] * c.MissingGoods[worst])
                    worst = g;
            world.Log(country, "industry_shortage",
                $"Не хватает {world.Data.Chains.Goods[worst].Genitive}: отрасль {Fmt.Quote(industries[i].Name)} теряет {Fmt.Number(c.Cut[i] * 100, 0)}% выпуска.");
        }
    }
}
