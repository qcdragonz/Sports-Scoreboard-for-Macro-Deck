using System.Text.Json.Serialization;

namespace HockeyLiveScores.Nhl.Models;

/// <summary>
/// The subset of <c>GET /v1/club-schedule-season/{team}/now</c> used by v1.
/// </summary>
public sealed class NhlClubScheduleResponse
{
    [JsonPropertyName("currentSeason")]
    public int? CurrentSeason { get; init; }

    [JsonPropertyName("previousSeason")]
    public int? PreviousSeason { get; init; }

    [JsonPropertyName("clubTimezone")]
    public string? ClubTimeZone { get; init; }

    [JsonPropertyName("games")]
    public List<NhlScheduleGame>? Games { get; init; }
}
