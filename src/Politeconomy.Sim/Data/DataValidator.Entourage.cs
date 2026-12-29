namespace Politeconomy.Sim.Data;

public static partial class DataValidator
{
    static readonly string[] TieConditions = ["any", "party", "close", "far", "ministers", "post", "feud"];

    /// <summary>entourage.json и раздел entourage в balance.json: цели и причины на месте, посты существуют, пределы разумны.</summary>
    static void ValidateEntourage(GameData data, Action<string, string> add)
    {
        const string file = "entourage.json";
        var f = data.Entourage;
        foreach (var goal in new[] { "top", "post", "party", "money", "service" })
            if (f.Goals.Count(g => g.Id == goal) != 1)
                add(file, $"цель {goal} должна быть описана один раз");
        foreach (var g in f.Goals.Where(g => string.IsNullOrWhiteSpace(g.Name) || string.IsNullOrWhiteSpace(g.Text)))
            add(file, $"цель {g.Id}: нужны название и пояснение");
        foreach (var post in f.Prestige.Where(p => data.Government.Posts.All(x => x.Id != p)))
            add(file, $"prestige: нет поста {post}");
        foreach (var t in f.Ties)
            if (t.Kind is not ("friend" or "rival") || !TieConditions.Contains(t.When) || t.Weight <= 0 || string.IsNullOrWhiteSpace(t.Text))
                add(file, $"связь {t.Id}: нужны вид (friend, rival), условие, вес и текст");
        foreach (var kind in new[] { "friend", "rival" })
            if (!f.Ties.Any(t => t.Kind == kind && t.When == "any"))
                add(file, $"нет причины вида {kind}, которая подходит всем");
        foreach (var id in new[] { "post", "feud" })
            if (f.Ties.Count(t => t.Id == id) != 1)
                add(file, $"нужна связь {id}");
        if (f.Ties.GroupBy(t => t.Id, StringComparer.Ordinal).Any(g => g.Count() > 1))
            add(file, "повторяются id");
        if (data.EntourageBalance is var b && (b.Close >= b.Far || b.TiesMax < 1 || b.TeamMax <= 0 || b.RecallGrudge >= b.LeaveGrudge || b.PostAmbition > b.TopAmbition))
            add("balance.json", "entourage: неверные пределы");
    }
}
