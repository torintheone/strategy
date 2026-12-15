using System.Runtime.CompilerServices;
using Politeconomy.Sim.Data;
using Politeconomy.Sim.Model;

namespace Politeconomy.Sim.Portraits;

/// <summary>Роли портретов в data/portraits.json.</summary>
public static class PortraitRoles
{
    public const string Politician = "pol";
    public const string Military = "mil";
    public const string Anchor = "tv";
    public const string Scientist = "sci";

    public static readonly IReadOnlyList<string> All = [Politician, Military, Anchor, Scientist];
}

/// <summary>
/// Подбор портрета персонажу (MODEL.md, «Портреты»): регион внешности по стране, роль, пол и возраст; из подходящих —
/// один по номеру человека, поэтому у человека всегда одно и то же лицо. Нет точного совпадения — ближайший возраст той же
/// роли, затем портрет политика; нет и такого — null (игра рисует силуэт).
/// </summary>
public static class PortraitModel
{
    public static readonly IReadOnlyList<string> Ages = ["young", "mid", "old"];

    /// <summary>Посты, на которых в военном режиме сидят военные (вместе с главой страны).</summary>
    static readonly HashSet<string> JuntaPosts = new(StringComparer.Ordinal) { "defense", "interior", "intelligence" };

    static readonly ConditionalWeakTable<PortraitsFile, Index> Indexes = new();

    /// <summary>Возрастная группа портрета: до 45 — young, до 60 — mid, старше — old.</summary>
    public static string AgeGroup(int age) => age < 45 ? "young" : age < 60 ? "mid" : "old";

    /// <summary>
    /// Роль портрета для члена правительства: в военном режиме глава (post null) и силовые министры — военные, остальные —
    /// политики (D-286). Министр обороны в гражданской стране — политик.
    /// </summary>
    public static string Role(PoliticalSystem system, string? post) =>
        system == PoliticalSystem.MilitaryRegime && (post == null || JuntaPosts.Contains(post)) ? PortraitRoles.Military : PortraitRoles.Politician;

    /// <summary>Регион внешности страны; null — страны нет в списке.</summary>
    public static string? Region(PortraitsFile file, string country) => Indexes.GetValue(file, f => new Index(f)).Regions.GetValueOrDefault(country);

    /// <summary>Id портрета (game/assets/portraits/&lt;id&gt;.webp) или null — портрета нет, нужен силуэт.</summary>
    public static string? Pick(PortraitsFile file, string country, string role, bool female, int age, int seed)
    {
        var index = Indexes.GetValue(file, f => new Index(f));
        if (!index.Regions.TryGetValue(country, out var region))
            return null;
        var gender = female ? "f" : "m";
        var wanted = Array.IndexOf(Ages.ToArray(), AgeGroup(age));
        foreach (var r in role == PortraitRoles.Politician ? [role] : new[] { role, PortraitRoles.Politician })
        {
            // Сначала точный возраст, затем соседние группы (сперва старше: седина лучше, чем слишком молодое лицо).
            foreach (var a in Ages.Select((_, i) => i).OrderBy(i => Math.Abs(i - wanted) * 2 - (i > wanted ? 1 : 0)))
                if (index.Groups.TryGetValue((region, r, gender, Ages[a]), out var list))
                    return list[(int)(Mix((uint)seed) % (uint)list.Count)];
        }
        return null;
    }

    /// <summary>Перемешивание номера, чтобы соседние номера не брали соседние портреты.</summary>
    static uint Mix(uint x)
    {
        x ^= x >> 16;
        x *= 0x7feb352d;
        x ^= x >> 15;
        x *= 0x846ca68b;
        x ^= x >> 16;
        return x;
    }

    sealed class Index
    {
        public readonly Dictionary<string, string> Regions = new(StringComparer.Ordinal);
        public readonly Dictionary<(string Region, string Role, string Gender, string Age), List<string>> Groups = [];

        public Index(PortraitsFile file)
        {
            foreach (var r in file.Regions)
                foreach (var c in r.Countries)
                    Regions[c] = r.Id;
            foreach (var p in file.Portraits.OrderBy(p => p.Id, StringComparer.Ordinal))
            {
                var key = (p.Region, p.Role, p.Gender, p.Age);
                if (!Groups.TryGetValue(key, out var list))
                    Groups[key] = list = [];
                list.Add(p.Id);
            }
        }
    }
}
