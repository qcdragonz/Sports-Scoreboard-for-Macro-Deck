using System.Text.Json.Serialization;

namespace HockeyLiveScores.Nhl.Models;

/// <summary>
/// The subset of <c>GET /v1/score/{YYYY-MM-DD}</c> used by the scoreboard. The response contains the
/// same game shape as the club schedule plus a live clock and final outcome, so the existing
/// <see cref="NhlScheduleGame"/> model is reused. Logos, odds and broadcast fields are ignored.
/// </summary>
public sealed class NhlDailyScoreResponse
{
    [JsonPropertyName("currentDate")]
    public string? CurrentDate { get; init; }

    [JsonPropertyName("games")]
    public List<NhlScheduleGame>? Games { get; init; }
}
