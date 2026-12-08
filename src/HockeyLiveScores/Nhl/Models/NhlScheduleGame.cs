using System.Text.Json.Serialization;

namespace HockeyLiveScores.Nhl.Models;

/// <summary>
/// A game in <c>GET /v1/club-schedule-season/{team}/now</c>. This response includes
/// <c>gameOutcome.lastPeriodType</c>, which the landing response does not expose.
/// </summary>
public sealed class NhlScheduleGame
{
    [JsonPropertyName("id")]
    public long? Id { get; init; }

    [JsonPropertyName("gameDate")]
    public string? GameDate { get; init; }

    [JsonPropertyName("startTimeUTC")]
    public DateTimeOffset? StartTimeUtc { get; init; }

    [JsonPropertyName("gameState")]
    public string? GameState { get; init; }

    [JsonPropertyName("gameScheduleState")]
    public string? GameScheduleState { get; init; }

    [JsonPropertyName("gameType")]
    public int? GameType { get; init; }

    [JsonPropertyName("periodDescriptor")]
    public NhlPeriodDescriptor? PeriodDescriptor { get; init; }

    /// <summary>
    /// The live clock. The club-schedule response omits it, while the daily score response carries it
    /// on each game, so it stays optional.
    /// </summary>
    [JsonPropertyName("clock")]
    public NhlClock? Clock { get; init; }

    [JsonPropertyName("gameOutcome")]
    public NhlGameOutcome? GameOutcome { get; init; }

    [JsonPropertyName("homeTeam")]
    public NhlTeam? HomeTeam { get; init; }

    [JsonPropertyName("awayTeam")]
    public NhlTeam? AwayTeam { get; init; }
}
