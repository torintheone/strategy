using Politeconomy.Sim.Portraits;

namespace Politeconomy.Sim.Data;

public static partial class DataValidator
{
    /// <summary>Портреты (portraits.json) и иллюстрации событий (поле image в events.json).</summary>
    static void ValidatePortraits(GameData data, Action<string, string> add)
    {
        const string file = "portraits.json";
        var regions = new HashSet<string>(StringComparer.Ordinal);
        var countries = new HashSet<string>(StringComparer.Ordinal);
        foreach (var r in data.Portraits.Regions)
        {
            if (!regions.Add(r.Id))
                add(file, $"регион {r.Id} повторяется");
            foreach (var c in r.Countries)
                if (!countries.Add(c))
                    add(file, $"страна {c} в двух регионах");
        }
        foreach (var c in data.Countries.Countries.Where(c => !countries.Contains(c.Id)))
            add(file, $"страна {c.Id} не входит ни в один регион внешности");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var p in data.Portraits.Portraits)
        {
            if (!ids.Add(p.Id) || !System.Text.RegularExpressions.Regex.IsMatch(p.Id, "^[a-z0-9_]+$"))
                add(file, $"портрет {p.Id}: повторяется или id не из строчных латинских букв, цифр и _");
            if (!regions.Contains(p.Region) || !PortraitRoles.All.Contains(p.Role) || p.Gender is not ("m" or "f") || !PortraitModel.Ages.Contains(p.Age))
                add(file, $"портрет {p.Id}: неизвестный регион, роль, пол или возраст");
        }
        foreach (var e in data.Events.Events.Where(e => e.Image != null && !System.Text.RegularExpressions.Regex.IsMatch(e.Image, "^[a-z0-9_]+$")))
            add("events.json", $"событие {e.Id}: image — имя файла из строчных латинских букв, цифр и _");
    }
}
