namespace Politeconomy.Sim.Data;

// Портреты персонажей. Файл пишет tools/process_art.py; поля описаны в data/README.md, смысл — в MODEL.md, «Портреты».

/// <summary>data/portraits.json: регионы внешности (страны) и готовые портреты с тегами.</summary>
public sealed record PortraitsFile(IReadOnlyList<PortraitRegionRecord> Regions, IReadOnlyList<PortraitRecord> Portraits);

/// <summary>Регион внешности: id и коды стран (art/portrait_regions.json, DECISIONS D-220).</summary>
public sealed record PortraitRegionRecord(string Id, IReadOnlyList<string> Countries);

/// <summary>
/// Портрет: id (файл game/assets/portraits/&lt;id&gt;.webp), регион, роль (<see cref="Portraits.PortraitRoles"/>),
/// пол (m, f) и возраст (young 30–44, mid 45–59, old 60–75).
/// </summary>
public sealed record PortraitRecord(string Id, string Region, string Role, string Gender, string Age);
