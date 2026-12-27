namespace Politeconomy.Sim.Voice;

/// <summary>Кто говорит записанную реплику: рассказчик или ведущая новостей.</summary>
public static class VoiceSpeakers
{
    public const string Narrator = "narrator";
    public const string Anchor = "anchor";

    public static readonly IReadOnlyList<string> All = [Narrator, Anchor];
}

/// <summary>
/// Реплики из data/voice.json, которые игра произносит в определённых местах. Проверка данных требует, чтобы все они
/// были в файле. MODEL.md, «Озвучка».
/// </summary>
public static class VoiceLines
{
    public const string Welcome = "welcome";
    public const string TakePower = "take_power";
    public const string ElectionResults = "election_results";
    public const string PowerLost = "power_lost";
    public const string CoalitionTalks = "coalition_talks";
    public const string CampaignStart = "campaign_start";
    public const string DebateStart = "debate_start";
    public const string Protest = "protest";
    public const string PeaceOffer = "peace_offer";
    public const string ReignSummary = "reign_summary";
    public const string Newspaper = "newspaper";
    public const string BroadcastClose = "broadcast_close";

    static readonly string[] BroadcastOpenings = ["broadcast_open_1", "broadcast_open_2"];

    /// <summary>Все реплики, кроме событий: у тех по одной на категорию (<see cref="Event"/>).</summary>
    public static readonly IReadOnlyList<string> Used =
        [Welcome, TakePower, ElectionResults, PowerLost, CoalitionTalks, CampaignStart, DebateStart, Protest, PeaceOffer, ReignSummary, Newspaper,
         .. BroadcastOpenings, BroadcastClose];

    /// <summary>Реплика к событию — по его категории из events.json.</summary>
    public static string Event(string category) => "event_" + category;

    /// <summary>Начало телевыпуска: приветствия чередуются по номеру выпуска.</summary>
    public static string BroadcastOpen(int broadcast) => BroadcastOpenings[Math.Abs(broadcast) % BroadcastOpenings.Length];
}
