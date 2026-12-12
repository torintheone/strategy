namespace Politeconomy.Sim.Voice;

/// <summary>Кто говорит заранее записанную фразу: голос за кадром или ведущий новостей.</summary>
public static class VoiceSpeakers
{
    public const string Narrator = "narrator";
    public const string Anchor = "anchor";

    public static readonly IReadOnlyList<string> All = [Narrator, Anchor];
}

/// <summary>
/// Фразы из data/voice.json, которые игра произносит в определённых местах. Проверка данных требует, чтобы все они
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
    public const string Test = "voice_test";

    public static readonly IReadOnlyList<string> Used =
        [Welcome, TakePower, ElectionResults, PowerLost, CoalitionTalks, CampaignStart, DebateStart, Protest, PeaceOffer, ReignSummary, Newspaper, Test];
}
