using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Laws;

/// <summary>
/// Откуда страна получает поправки к модели (<see cref="LawModel.Effect"/>). О поправках спрашивают десятки тысяч раз в месяц, поэтому
/// словари источников находятся один раз на страну, а не при каждом вопросе. Сами поправки не копируются: словари живые. Если системе
/// мира назначили новое состояние, источники находятся заново.
/// </summary>
internal sealed class EffectSources
{
    readonly object?[] _owners;
    readonly IReadOnlyDictionary<string, double>? _groups, _protests;
    readonly CountryLaws? _laws;
    /// <summary>Остальные источники — в том порядке, в котором складываются: от порядка зависят последние знаки суммы.</summary>
    readonly IReadOnlyDictionary<string, double>[] _rest;

    /// <summary>Состояние есть у каждой системы: иначе у страны оно может появиться позже, и запоминать источники рано.</summary>
    bool Complete { get; }

    EffectSources(World world, string id)
    {
        _owners = Owners(world);
        _laws = world.Laws?.Countries.GetValueOrDefault(id);
        var politics = world.Politics?.Countries.GetValueOrDefault(id);
        (_groups, _protests) = (politics?.GroupEffects, politics?.ProtestEffects);
        IReadOnlyDictionary<string, double>?[] rest =
        [
            world.Education?.Countries.GetValueOrDefault(id)?.Effects,
            world.Health?.Countries.GetValueOrDefault(id)?.Effects,
            world.Programs?.Countries.GetValueOrDefault(id)?.Effects,
            world.Living?.Countries.GetValueOrDefault(id)?.Effects,
            world.Energy?.Countries.GetValueOrDefault(id)?.Effects,
            world.Infrastructure?.Countries.GetValueOrDefault(id)?.Effects,
            world.Industry?.Countries.GetValueOrDefault(id)?.Effects,
            world.Companies?.Countries.GetValueOrDefault(id)?.Effects,
            world.RegionLife?.Countries.GetValueOrDefault(id)?.Effects,
            world.Science?.Countries.GetValueOrDefault(id)?.Effects,
            world.Diplomacy?.Countries.GetValueOrDefault(id)?.Effects,
            world.War?.Armies.GetValueOrDefault(id)?.Effects,
            world.Intelligence?.Countries.GetValueOrDefault(id)?.Effects,
            world.Events?.Countries.GetValueOrDefault(id)?.Effects,
        ];
        _rest = rest.OfType<IReadOnlyDictionary<string, double>>().ToArray();
        Complete = _laws != null && politics != null && _rest.Length == rest.Length;
    }

    static object?[] Owners(World w) =>
    [
        w.Laws, w.Politics, w.Education, w.Health, w.Programs, w.Living, w.Energy, w.Infrastructure, w.Industry, w.Companies, w.RegionLife,
        w.Science, w.Diplomacy, w.War, w.Intelligence, w.Events,
    ];

    bool Fits(World w)
    {
        var o = _owners;
        return o[0] == w.Laws && o[1] == w.Politics && o[2] == w.Education && o[3] == w.Health && o[4] == w.Programs && o[5] == w.Living
            && o[6] == w.Energy && o[7] == w.Infrastructure && o[8] == w.Industry && o[9] == w.Companies && o[10] == w.RegionLife
            && o[11] == w.Science && o[12] == w.Diplomacy && o[13] == w.War && o[14] == w.Intelligence && o[15] == w.Events;
    }

    /// <summary>Источники страны; id может быть и неизвестным — тогда поправок нет.</summary>
    internal static EffectSources Of(World world, string id)
    {
        if (world.ById(id) is not { } country)
            return new EffectSources(world, id);
        if (country.EffectSources is { } known && known.Fits(world))
            return known;
        var found = new EffectSources(world, id);
        if (found.Complete)
            country.EffectSources = found;
        return found;
    }

    internal double Sum(string key)
    {
        var sum = (_laws?.Effect(key) ?? 0) + ((_groups?.GetValueOrDefault(key) ?? 0) + (_protests?.GetValueOrDefault(key) ?? 0));
        foreach (var source in _rest)
            if (source.TryGetValue(key, out var value))
                sum += value;
        return sum;
    }
}
