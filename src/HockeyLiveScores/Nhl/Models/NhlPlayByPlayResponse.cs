using System.Text.Json.Serialization;

namespace HockeyLiveScores.Nhl.Models;

/// <summary>
/// The subset of <c>GET /v1/gamecenter/{gameId}/play-by-play</c> used by Game Center. Goals carry the
/// scorer and up to two assist ids; the roster spots map every player id to a display name.
/// </summary>
public sealed class NhlPlayByPlayResponse
{
    [JsonPropertyName("id")]
    public long? GameId { get; init; }

    [JsonPropertyName("gameState")]
    public string? GameState { get; init; }

    [JsonPropertyName("awayTeam")]
    public NhlTeam? AwayTeam { get; init; }

    [JsonPropertyName("homeTeam")]
    public NhlTeam? HomeTeam { get; init; }

    [JsonPropertyName("plays")]
    public List<NhlPlay>? Plays { get; init; }

    [JsonPropertyName("rosterSpots")]
    public List<NhlRosterSpot>? RosterSpots { get; init; }
}

public sealed class NhlPlay
{
    [JsonPropertyName("eventId")]
    public int? EventId { get; init; }

    [JsonPropertyName("periodDescriptor")]
    public NhlPeriodDescriptor? PeriodDescriptor { get; init; }

    [JsonPropertyName("timeInPeriod")]
    public string? TimeInPeriod { get; init; }

    [JsonPropertyName("sortOrder")]
    public int? SortOrder { get; init; }

    [JsonPropertyName("typeDescKey")]
    public string? TypeDescriptionKey { get; init; }

    [JsonPropertyName("situationCode")]
    public string? SituationCode { get; init; }

    [JsonPropertyName("details")]
    public NhlPlayDetails? Details { get; init; }
}

public sealed class NhlPlayDetails
{
    [JsonPropertyName("scoringPlayerId")]
    public long? ScoringPlayerId { get; init; }

    [JsonPropertyName("assist1PlayerId")]
    public long? Assist1PlayerId { get; init; }

    [JsonPropertyName("assist2PlayerId")]
    public long? Assist2PlayerId { get; init; }

    [JsonPropertyName("awayScore")]
    public int? AwayScore { get; init; }

    [JsonPropertyName("homeScore")]
    public int? HomeScore { get; init; }

    [JsonPropertyName("eventOwnerTeamId")]
    public int? EventOwnerTeamId { get; init; }

    [JsonPropertyName("committedByPlayerId")]
    public long? CommittedByPlayerId { get; init; }

    [JsonPropertyName("drawnByPlayerId")]
    public long? DrawnByPlayerId { get; init; }

    [JsonPropertyName("descKey")]
    public string? DescriptionKey { get; init; }

    [JsonPropertyName("duration")]
    public int? Duration { get; init; }

    [JsonPropertyName("typeCode")]
    public string? PenaltyTypeCode { get; init; }
}

public sealed class NhlRosterSpot
{
    [JsonPropertyName("teamId")]
    public int? TeamId { get; init; }

    [JsonPropertyName("playerId")]
    public long? PlayerId { get; init; }

    [JsonPropertyName("firstName")]
    public NhlLocalizedName? FirstName { get; init; }

    [JsonPropertyName("lastName")]
    public NhlLocalizedName? LastName { get; init; }

    [JsonPropertyName("sweaterNumber")]
    public int? SweaterNumber { get; init; }

    [JsonPropertyName("positionCode")]
    public string? PositionCode { get; init; }
}
