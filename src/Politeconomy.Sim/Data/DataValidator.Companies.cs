namespace Politeconomy.Sim.Data;

public static partial class DataValidator
{
    /// <summary>companies.json и раздел companies в balance.json: у каждой рыночной отрасли есть компании, направления сходятся с нормами отрасли.</summary>
    static void ValidateCompanies(GameData data, Action<string, string> add)
    {
        const string file = "companies.json";
        var f = data.Companies;
        if (f.Names.Count < 10 || f.Names.Distinct(StringComparer.Ordinal).Count() != f.Names.Count)
            add(file, "names: нужно хотя бы 10 разных слов");
        foreach (var culture in data.Cultures.Where(c => c.Surnames.Count(s => !f.Banned.Contains(s)) < 5))
            add(file, $"banned: у культуры {culture.Id} остаётся меньше 5 фамилий");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var i in f.Industries)
        {
            if (!seen.Add(i.Industry))
                add(file, $"отрасль {i.Industry} встречается дважды");
            if (data.Industries.Industries.FirstOrDefault(x => x.Id == i.Industry) is not { } industry)
            {
                add(file, $"нет отрасли «{i.Industry}» в industries.json");
                continue;
            }
            if (industry.Kind == "public")
                add(file, $"{i.Industry}: в бюджетной отрасли компаний нет");
            if (i.Big is <= 0 or >= 1 || i.State is < 0 or > 1 || i.Foreign is < 0 or > 1)
                add(file, $"{i.Industry}: big, state и foreign — доли");
            if (i.Branches.Count == 0 || i.Branches[0].MinOutput > 0)
            {
                add(file, $"{i.Industry}: нужно направление, и первое — без min_output");
                continue;
            }
            if (i.Branches.Select(b => b.Id).Distinct(StringComparer.Ordinal).Count() != i.Branches.Count)
                add(file, $"{i.Industry}: направления повторяются");
            foreach (var b in i.Branches)
            {
                if (string.IsNullOrWhiteSpace(b.Name) || b.Words.Count == 0 || b.Weight <= 0 || b.Power <= 0 || b.MinOutput < 0)
                    add(file, $"{i.Industry}/{b.Id}: нужны name, words и weight больше 0");
                foreach (var good in (b.Needs?.Keys ?? []).Where(g => g == i.Industry || data.Chains.Goods.All(x => x.Industry != g)))
                    add(file, $"{i.Industry}/{b.Id}: нет чужого товара «{good}»");
            }
            var chain = data.Chains.Industries.FirstOrDefault(c => c.Industry == i.Industry)?.Needs ?? new Dictionary<string, double>();
            var total = i.Branches.Sum(b => b.Weight);
            foreach (var good in data.Chains.Goods.Select(g => g.Industry))
            {
                var need = chain.GetValueOrDefault(good);
                var mean = i.Branches.Sum(b => b.Weight * (b.Needs ?? chain).GetValueOrDefault(good)) / total;
                if (Math.Abs(mean - need) > 0.02)
                    add(file, $"{i.Industry}: «{good}» в среднем по направлениям {mean:0.00}, а в chains.json {need:0.00}");
            }
        }
        foreach (var i in data.Industries.Industries.Where(i => i.Kind != "public" && !seen.Contains(i.Id)))
            add(file, $"нет компаний в отрасли «{i.Id}»");
        if (f.Directors.Count < 2 || f.Directors.Select(d => d.Id).Distinct(StringComparer.Ordinal).Count() != f.Directors.Count)
            add(file, "directors: нужно хотя бы два разных вида");
        foreach (var d in f.Directors)
            if (new[] { d.Competence, d.Corruption }.Any(q => q.Count != 2 || q[0] < 0 || q[0] > q[1] || q[1] > 100) || d.Scandal < 0
                || (d.Groups?.Keys ?? []).Any(g => data.InterestGroups.Groups.All(r => r.Id != g)))
                add(file, $"directors/{d.Id}: competence и corruption — пары от 0 до 100, groups — из interest_groups.json");
        ValidateCompanyDeals(data, add);
        var x = data.CompaniesBalance;
        if (x.RegimeState.Count != 3 || x.ForeignIncome.Count != 4 || !x.SizeSteps.SequenceEqual(x.SizeSteps.Order()))
            add("balance.json", "companies: regime_state — 3 числа, foreign_income — 4, size_steps — по возрастанию");
        if (x.EfficiencyMemory is < 0 or >= 1 || x.Tax is < 0 or > 0.9 || x.ShareMax is < 0 or >= 1 || x.LossYears < 1 || x.RateMin > x.RateMax)
            add("balance.json", "companies: efficiency_memory, tax и share_max — доли, loss_years ≥ 1, rate_min ≤ rate_max");
    }

    /// <summary>Решения игрока: на каждую сделку есть реакция, классы, группы и варианты закона существуют.</summary>
    static void ValidateCompanyDeals(GameData data, Action<string, string> add)
    {
        var b = data.CompaniesBalance;
        foreach (var id in Companies.CompanyControl.Actions)
        {
            if (!b.Deals.TryGetValue(id, out var deal))
            {
                add("balance.json", $"companies: нет реакции на сделку {id}");
                continue;
            }
            foreach (var c in deal.Classes.Keys.Where(c => data.Classes.Classes.All(x => x.Id != c)))
                add("balance.json", $"companies: deals/{id}: нет класса «{c}»");
            foreach (var g in deal.Groups.Keys.Where(g => data.InterestGroups.Groups.All(x => x.Id != g)))
                add("balance.json", $"companies: deals/{id}: нет группы «{g}»");
        }
        var law = data.Laws.Laws.FirstOrDefault(l => l.Id == Companies.CompanyControl.OwnershipLaw);
        if (law == null || !law.Variants.Select(v => v.Id).Order(StringComparer.Ordinal).SequenceEqual(b.LawPush.Keys.Order(StringComparer.Ordinal)))
            add("balance.json", "companies: law_push — по одному числу на вариант закона о государственной собственности");
        if (b.InvestRates.Count == 0 || b.InvestRates[0] != 0 || !b.InvestRates.SequenceEqual(b.InvestRates.Order()))
            add("balance.json", "companies: invest_rates — по возрастанию от 0");
        if (b.HomeOnly.Any(i => data.Industries.Industries.All(x => x.Id != i)))
            add("balance.json", "companies: home_only — отрасли из industries.json");
        if (b.BuyPremium < b.SellHome || b.BuyPremium < b.SellAbroad)
            add("balance.json", "companies: выкупать не дешевле, чем продавать, иначе на перепродаже можно зарабатывать");
        if (b.DirectorMonths < 1 || b.OutputMonths < 1 || b.ReactionShare <= 0 || b.ReactionDecay is < 0 or >= 1 || b.FearDecay is < 0 or >= 1)
            add("balance.json", "companies: сроки ≥ 1, reaction_share больше 0, *_decay — от 0 до 1");
    }
}
