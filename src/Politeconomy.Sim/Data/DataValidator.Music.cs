using Politeconomy.Sim.Audio;

namespace Politeconomy.Sim.Data;

public static partial class DataValidator
{
    static readonly string[] MusicLicenses = ["CC0", "общественное достояние"];

    /// <summary>Музыка и звуки (music.json и раздел music в balance.json).</summary>
    static void ValidateMusic(GameData data, Action<string, string> add)
    {
        const string file = "music.json";
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var t in data.Music.Tracks)
        {
            if (!ids.Add(t.Id))
                add(file, $"запись {t.Id} повторяется");
            if (!System.Text.RegularExpressions.Regex.IsMatch(t.Id, "^[a-z0-9_]+$"))
                add(file, $"запись {t.Id}: id — строчные латинские буквы, цифры и _ (это имя файла)");
            if (!MusicMoods.All.Contains(t.Mood))
                add(file, $"запись {t.Id}: неизвестное настроение {t.Mood}");
            if (!MusicLicenses.Contains(t.License))
                add(file, $"запись {t.Id}: лицензия только CC0 или общественное достояние");
            if (t.Composer.Length == 0 || t.Title.Length == 0 || t.Performer.Length == 0 || !t.Source.StartsWith("https://"))
                add(file, $"запись {t.Id}: нужны композитор, название, исполнитель и ссылка на источник");
        }
        foreach (var mood in MusicMoods.All.Where(m => data.Music.Tracks.All(t => t.Mood != m)))
            add(file, $"нет ни одной записи для настроения {mood}");
        foreach (var s in data.Music.Sounds)
            if (!ids.Add(s.Id) || s.Place.Length == 0 || s.Source.Length == 0 || s.License.Length == 0)
                add(file, $"звук {s.Id}: повторяется или нет места, источника, лицензии");
        foreach (var id in Sounds.Used.Where(id => data.Music.Sounds.All(s => s.Id != id)))
            add(file, $"нет звука {id}, который использует игра");

        var b = data.MusicBalance;
        if (b.ElectionDaysBefore < 0 || b.ElectionDaysAfter < 0)
            add("balance.json", "music: election_days_before и election_days_after не меньше 0");
        if (b.Crossfade is < 0 or > 30)
            add("balance.json", "music: crossfade от 0 до 30 секунд");
        if (b.Pause.Count != 2 || b.Pause[0] < 0 || b.Pause[1] < b.Pause[0])
            add("balance.json", "music: pause — два числа, от и до");
    }
}
