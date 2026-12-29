using Politeconomy.Sim.Data;
using Politeconomy.Sim.Government;
using Politeconomy.Sim.Model;
using Politeconomy.Sim.Politics;
using Politeconomy.Sim.Regions;
using Politeconomy.Sim.Text;

namespace Politeconomy.Sim.Entourage;

/// <summary>
/// Преемник игрока: выбрать, готовить важными делами, передать власть. Он идёт на выборы вместо вас, когда ваши сроки кончились, и
/// сменяет вас после импичмента; окружение при этом остаётся. MODEL.md, «Преемник и интриги».
/// </summary>
public static class HeirModel
{
    static string? Wait(World world, DateOnly? last, int months, string what) =>
        last?.AddMonths(months) is { } next && next > world.Date ? $"{what}: снова можно с {Fmt.Date(next)}." : null;

    internal static Contact? Mine(World world, int person) => EntourageModel.Of(world) is { } e && e.People.ContainsKey(person)
        ? EntourageModel.Contacts(world, e.Country).FirstOrDefault(c => c.Person.Id == person && c.Kind is ("minister" or "governor")) : null;

    static void Changed(World world, string country) => world.Government![country].Version++;

    static void Popularity(Character p, double shift) => p.Popularity = Math.Clamp(p.Popularity + shift, 1, 99);

    // --- Выбрать

    /// <summary>Почему этот человек не может быть преемником; null — может.</summary>
    public static string? WhyNot(World world, WorldEntourage e, Contact c) =>
        c.Kind is not ("minister" or "governor") ? "Преемником может быть министр или губернатор."
        : world.Politics?.Countries.GetValueOrDefault(e.Country)?.Party(c.Person.Party) is { Ruling: false, Loyal: false } ? "Состоит в партии оппозиции."
        : Wait(world, e.HeirChanged, world.Data.IntriguesBalance.HeirMonths, "Вы недавно решали, кто преемник");

    public static bool Name(World world, string country, int person)
    {
        if (world.PlayerCountry != country || EntourageModel.Of(world) is not { } e || Mine(world, person) is not { } c || e.Heir?.Person == person || WhyNot(world, e, c) != null)
            return false;
        Crown(world, country, e, c);
        return true;
    }

    /// <summary>Объявить преемником; если он вёл заговор, заговор кончается.</summary>
    internal static void Crown(World world, string country, WorldEntourage e, Contact c)
    {
        var b = world.Data.IntriguesBalance;
        if (e.Heir != null)
            Drop(world, e);
        e.Heir = new Heir { Person = c.Person.Id, Since = world.Date, Ready = b.ReadyStart };
        e.HeirChanged = world.Date;
        foreach (var other in EntourageModel.Contacts(world, country).Where(x => x.Kind is "minister" or "governor"))
        {
            var a = e.People[other.Person.Id];
            var shift = other.Person.Id == c.Person.Id ? b.HeirLoyalty : a.Goal == "top" ? b.HeirEnvy : 0;
            if (EntourageModel.Between(e, c.Person.Id, other.Person.Id) is { } tie)
                shift += EntourageModel.Friends(world.Data, tie) ? b.HeirFriends : b.HeirRivals;
            if (shift != 0)
                EntourageModel.Change(world, a, other.Person, shift);
        }
        world.Log(country, "leader", $"{c.Person.Name} — ваш преемник. Те, кто сам метил на ваше место, недовольны.");
        if (e.Intrigues.FirstOrDefault(x => x.Kind == Intrigue.Plot && x.Leader == c.Person.Id) is { } plot)
            IntrigueModel.End(world, e, plot, $"{c.Person.Name} получает обещание вашего места. Заговора больше нет.");
        Changed(world, country);
    }

    /// <summary>Передумать: прежний преемник обижен и сам метит на ваше место.</summary>
    public static bool Cancel(World world, string country)
    {
        if (world.PlayerCountry != country || EntourageModel.Of(world) is not { Heir: not null } e || WhyNoCancel(world, e) != null)
            return false;
        Drop(world, e);
        e.HeirChanged = world.Date;
        Changed(world, country);
        return true;
    }

    public static string? WhyNoCancel(World world, WorldEntourage e) => Wait(world, e.HeirChanged, world.Data.IntriguesBalance.HeirMonths, "Вы недавно решали, кто преемник");

    static void Drop(World world, WorldEntourage e)
    {
        if (Mine(world, e.Heir!.Person) is { } c)
        {
            var a = e.People[c.Person.Id];
            EntourageModel.Change(world, a, c.Person, world.Data.IntriguesBalance.HeirDropped);
            (a.Goal, a.GoalPost) = ("top", null);
            EntourageModel.Log(world, e.Country, $"{c.Person.Name} больше не ваш преемник и этого не забудет.");
        }
        e.Heir = null;
    }

    // --- Готовить

    public static string? WhyNoTask(World world, Heir h) => Wait(world, h.Task, world.Data.IntriguesBalance.TaskMonths, "Прошлое дело ещё не закончено");

    public static double TaskChance(GameData data, double competence) => data.IntriguesBalance.TaskBase + data.IntriguesBalance.TaskSkill * competence / 100;

    /// <summary>Поручить важное дело: успех делает преемника готовее и известнее, неудача бьёт по вам обоим.</summary>
    public static bool Task(World world, string country)
    {
        if (world.PlayerCountry != country || EntourageModel.Of(world) is not { Heir: { } h } || WhyNoTask(world, h) != null || Mine(world, h.Person) is not { Person: var p })
            return false;
        var b = world.Data.IntriguesBalance;
        h.Task = world.Date;
        var won = EntourageModel.Rng(world, "task" + p.Id).Chance(TaskChance(world.Data, p.Competence));
        h.Ready = Math.Min(100, h.Ready + (won ? b.TaskReady : b.TaskFailReady));
        Popularity(p, won ? b.TaskPopularity : b.TaskFailPopularity);
        if (!won)
            Popularity(world.Government![country].Leader, b.TaskFailLeader);
        EntourageModel.Log(world, country, won
            ? $"Преемник справился с важным делом: {p.Name} набирается опыта, люди это заметили."
            : $"Преемник не справился с важным делом: {p.Name} теряет популярность, и вы вместе с ним.");
        Changed(world, country);
        return true;
    }

    internal static void Month(World world, string country, WorldEntourage e)
    {
        if (e.Heir is not { } h || Mine(world, h.Person) is not { Person: var p })
            return;
        var b = world.Data.IntriguesBalance;
        h.Ready = Math.Min(100, h.Ready + b.ReadyMonth * (0.5 + p.Competence / 100));
        Popularity(p, b.HeirPopularity);
        if (!Rushes(world, e, p))
        {
            h.Rushing = false;
            return;
        }
        EntourageModel.Change(world, e.People[p.Id], p, b.RushLoyalty);
        if (!h.Rushing)
            EntourageModel.Log(world, country, $"{p.Name} популярнее вас и не хочет долго ждать. Передайте власть или выберите другого преемника.");
        h.Rushing = true;
    }

    /// <summary>Преемник торопит: он честолюбив и заметно популярнее вас.</summary>
    static bool Rushes(World world, WorldEntourage e, Character p) => e.People[p.Id].Ambition >= world.Data.EntourageBalance.TopAmbition
        && p.Popularity > world.Government![e.Country].Leader.Popularity + world.Data.IntriguesBalance.RushPopularity;

    /// <summary>Преемник ушёл из вашей команды — преемника больше нет.</summary>
    internal static void Check(World world, string country, WorldEntourage e, IReadOnlyList<Contact> contacts)
    {
        if (e.Heir is not { } h || contacts.Any(c => c.Person.Id == h.Person && c.Kind is ("minister" or "governor")))
            return;
        e.Heir = null;
        EntourageModel.Log(world, country, "Ваш преемник больше не в вашей команде. Выберите нового.");
    }

    // --- Передать власть

    public static string? WhyNoHandOver(World world, WorldEntourage e)
    {
        var b = world.Data.IntriguesBalance;
        var leader = world.Government![e.Country].Leader;
        var p = world.Politics?.Countries.GetValueOrDefault(e.Country);
        return e.Heir is not { } h ? "Преемника нет."
            : h.Ready < b.HandReady ? $"Преемник ещё не готов: нужно {Fmt.Number(b.HandReady, 0)} из 100."
            : leader.Since.AddMonths(b.HandMonths) is var from && from > world.Date ? $"Вы у власти недавно: можно с {Fmt.Date(from)}."
            : p?.Campaign != null ? "Идёт предвыборная кампания: дождитесь выборов."
            : p?.Talks != null ? "Идут переговоры о коалиции." : null;
    }

    /// <summary>Уйти самому: страной правит преемник, игра продолжается за него.</summary>
    public static bool HandOver(World world, string country)
    {
        if (world.PlayerCountry != country || world.Defeat != null || EntourageModel.Of(world) is not { } e || WhyNoHandOver(world, e) != null || Nominate(world, country) is not { } heir)
            return false;
        PowerModel.HandToHeir(world, world[country], heir);
        EntourageModel.Sync(world);
        return true;
    }

    /// <summary>С какой популярностью преемник начнёт: готовый — выше, неготовый — ниже нынешней.</summary>
    public static double StartPopularity(GameData data, double popularity, double ready) => Math.Clamp(popularity + data.IntriguesBalance.TakeReady * (ready - 50), 1, 99);

    /// <summary>Преемник оставляет свой пост и готов возглавить страну или партию; null — игрок никого не готовил.</summary>
    internal static Character? Nominate(World world, string country)
    {
        if (EntourageModel.Of(world) is not { Heir: { } h } e || e.Country != country || Mine(world, h.Person) is not { } c)
            return null;
        c.Person.Popularity = StartPopularity(world.Data, c.Person.Popularity, h.Ready);
        c.Person.Party = world.Government![country].Leader.Party;
        Vacate(world, country, c);
        return c.Person;
    }

    /// <summary>Освободить место человека: приходит новый министр или губернатор.</summary>
    internal static void Vacate(World world, string country, Contact c)
    {
        if (c.Kind == "minister")
        {
            var post = world.Data.Government.Posts.First(p => p.Id == c.Place);
            EntourageFallout.Fill(world, country, post);
        }
        else if (GovernorModel.Of(world, c.Place) is { } g)
        {
            GovernorModel.Take(world, g, GovernorModel.Create(world, country, c.Place, "vacant"));
            RegionActions.Changed(world, country);
        }
    }

    /// <summary>Преемник стал главой: люди и отношения остаются, интриги против прежнего главы теряют смысл.</summary>
    internal static void TakeOver(World world, WorldEntourage e, Character leader)
    {
        e.Leader = leader.Id;
        (e.Heir, e.HeirChanged) = (null, null);
        e.Intrigues.Clear();
        e.Quiet.Clear();
        EntourageModel.Forget(e, leader.Id);
        foreach (var c in EntourageModel.Contacts(world, e.Country).Where(c => c.Kind is "minister" or "governor"))
            if (e.People.GetValueOrDefault(c.Person.Id) is { Goal: "top" } a)
                EntourageModel.Change(world, a, c.Person, world.Data.IntriguesBalance.HeirEnvy);
    }
}
