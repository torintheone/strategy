namespace Politeconomy.Sim.Data;

public static partial class DataValidator
{
    static readonly HashSet<string> MapKinds = ["political", "bins", "diverging", "politics", "income", "region_density", "region_bins", "region_diverging", "parties", "elections", "blocs", "alliances", "war"];

    /// <summary>Режимы карты (map_modes.json): палитры светлого и тёмного стиля, разделы меню, пороги.</summary>
    static void ValidateMapModes(GameData data, IReadOnlySet<string> indicators, Action<string, string> add)
    {
        const string file = "map_modes.json";
        var modes = data.MapModes;
        foreach (var (style, pal) in new[] { ("light", modes.Palettes.Light), ("dark", modes.Palettes.Dark) })
        {
            foreach (var color in pal.Political.Concat(pal.Sequential).Concat(pal.DivergingNegative).Concat(pal.DivergingPositive).Concat(pal.Income)
                         .Append(pal.Own).Append(pal.DivergingNeutral).Append(pal.NoData).Append(pal.Territory))
                if (!HexColor().IsMatch(color))
                    add(file, $"палитра {style}: цвет «{color}» не в формате #rrggbb");
            if (pal.Political.Count < data.Map.PoliticalColors)
                add(file, $"палитра {style}: в political {pal.Political.Count} цветов, карте нужно {data.Map.PoliticalColors}");
            if (pal.Income.Count != modes.IncomeGroups.Count)
                add(file, $"палитра {style}: в income {pal.Income.Count} цветов, а групп дохода {modes.IncomeGroups.Count}");
            foreach (var m in modes.Modes)
            {
                var count = m.Thresholds?.Count ?? 0;
                if (m.Kind is "bins" or "region_density" or "region_bins" && count + 1 > pal.Sequential.Count)
                    add(file, $"режим {m.Id}: классов {count + 1}, а цветов в sequential палитры {style} — {pal.Sequential.Count}");
                if (m.Kind is "diverging" or "region_diverging" && (count % 2 != 0 || count / 2 != pal.DivergingNegative.Count || count / 2 != pal.DivergingPositive.Count))
                    add(file, $"режим {m.Id}: число порогов не совпадает с плечами расходящейся палитры {style}");
            }
        }
        foreach (var color in modes.PoliticsColors.Values.Where(c => !HexColor().IsMatch(c)))
            add(file, $"цвет «{color}» не в формате #rrggbb");

        var groups = new HashSet<string>(StringComparer.Ordinal);
        foreach (var g in modes.Groups)
        {
            if (!groups.Add(g.Id))
                add(file, $"раздел меню {g.Id} описан дважды");
            if (modes.Modes.All(m => m.Group != g.Id))
                add(file, $"в разделе меню {g.Id} нет режимов");
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var m in modes.Modes)
        {
            if (!ids.Add(m.Id))
                add(file, $"режим {m.Id} описан дважды");
            if (!groups.Contains(m.Group))
                add(file, $"режим {m.Id}: нет раздела меню «{m.Group}»");
            if (!MapKinds.Contains(m.Kind))
                add(file, $"режим {m.Id}: неизвестный вид «{m.Kind}»");
            if (m.Kind is not ("bins" or "diverging" or "region_density" or "region_bins" or "region_diverging"))
                continue;
            if (m.Kind != "region_density" && (m.Indicator is null || !indicators.Contains(m.Indicator)))
                add(file, $"режим {m.Id}: показатель «{m.Indicator}» не описан в indicators.json");
            if (m.Kind.StartsWith("region_", StringComparison.Ordinal) && m.Kind != "region_density" && m.Indicator is not ("household_income_ppp" or "unemployment_pct" or "satisfaction"))
                add(file, $"режим {m.Id}: по регионам есть только доход, безработица и настроение");
            var t = m.Thresholds ?? [];
            if (t.Count == 0)
                add(file, $"режим {m.Id}: нет порогов");
            for (var i = 1; i < t.Count; i++)
                if (t[i] <= t[i - 1])
                    add(file, $"режим {m.Id}: пороги должны расти");
        }
        foreach (var system in data.Politics.Systems.Keys.Where(k => !modes.PoliticsColors.ContainsKey(k)))
            add(file, $"нет цвета для политической системы {system}");
    }
}
