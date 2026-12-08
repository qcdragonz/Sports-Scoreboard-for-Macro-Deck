using System.Text.Json.Serialization;

namespace HockeyLiveScores.Nhl.Models;

/// <summary>
/// The subset of <c>GET /v1/gamecenter/{gameId}/landing</c> used by v1. Unknown JSON members are
/// ignored, and every optional member is nullable so a missing field never fabricates a value.
/// </summary>
public sealed class NhlGameLandingResponse
{
    [JsonPropertyName("id")]
    public long? Id { get; init; }

    [JsonPropertyName("gameState")]
    public string? GameState { get; init; }

    [JsonPropertyName("gameScheduleState")]
    public string? GameScheduleState { get; init; }

    [JsonPropertyName("gameDate")]
    public string? GameDate { get; init; }

    [JsonPropertyName("startTimeUTC")]
    public DateTimeOffset? StartTimeUtc { get; init; }

    [JsonPropertyName("gameType")]
    public int? GameType { get; init; }

    [JsonPropertyName("season")]
    public int? Season { get; init; }

    [JsonPropertyName("periodDescriptor")]
    public NhlPeriodDescriptor? PeriodDescriptor { get; init; }

    [JsonPropertyName("clock")]
    public NhlClock? Clock { get; init; }

    [JsonPropertyName("homeTeam")]
    public NhlTeam? HomeTeam { get; init; }

    [JsonPropertyName("awayTeam")]
    public NhlTeam? AwayTeam { get; init; }

    [JsonPropertyName("gameOutcome")]
    public NhlGameOutcome? GameOutcome { get; init; }
}
