using System.Text.Json.Serialization;

namespace HockeyLiveScores.Nba.Models;

/// <summary>
/// The subset of the ESPN NBA summary response used by Game Center. ESPN's endpoint is undocumented
/// and unsupported; the provider isolates every assumption about its play and box-score shapes.
/// </summary>
public sealed class NbaSummaryResponse
{
    [JsonPropertyName("header")]
    public NbaSummaryHeader? Header { get; init; }

    [JsonPropertyName("plays")]
    public List<NbaPlay>? Plays { get; init; }

    [JsonPropertyName("boxscore")]
    public NbaBoxscore? Boxscore { get; init; }
}

public sealed class NbaSummaryHeader
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    [JsonPropertyName("competitions")]
    public List<NbaSummaryCompetition>? Competitions { get; init; }
}

public sealed class NbaSummaryCompetition
{
    [JsonPropertyName("status")]
    public NbaStatus? Status { get; init; }

    [JsonPropertyName("competitors")]
    public List<NbaCompetitor>? Competitors { get; init; }
}

public sealed class NbaPlay
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    [JsonPropertyName("sequenceNumber")]
    public string? SequenceNumber { get; init; }

    [JsonPropertyName("type")]
    public NbaPlayType? Type { get; init; }

    [JsonPropertyName("text")]
    public string? Text { get; init; }

    [JsonPropertyName("awayScore")]
    public int? AwayScore { get; init; }

    [JsonPropertyName("homeScore")]
    public int? HomeScore { get; init; }

    [JsonPropertyName("period")]
    public NbaPlayPeriod? Period { get; init; }

    [JsonPropertyName("clock")]
    public NbaPlayClock? Clock { get; init; }

    [JsonPropertyName("scoringPlay")]
    public bool? ScoringPlay { get; init; }

    [JsonPropertyName("scoreValue")]
    public int? ScoreValue { get; init; }

    [JsonPropertyName("team")]
    public NbaPlayTeam? Team { get; init; }

    [JsonPropertyName("participants")]
    public List<NbaParticipant>? Participants { get; init; }
}

public sealed class NbaPlayType
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    [JsonPropertyName("text")]
    public string? Text { get; init; }
}

public sealed class NbaPlayPeriod
{
    [JsonPropertyName("number")]
    public int? Number { get; init; }

    [JsonPropertyName("displayValue")]
    public string? DisplayValue { get; init; }
}

public sealed class NbaPlayClock
{
    [JsonPropertyName("displayValue")]
    public string? DisplayValue { get; init; }
}

public sealed class NbaPlayTeam
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }
}

public sealed class NbaParticipant
{
    [JsonPropertyName("athlete")]
    public NbaParticipantAthlete? Athlete { get; init; }
}

public sealed class NbaParticipantAthlete
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }
}

public sealed class NbaBoxscore
{
    [JsonPropertyName("players")]
    public List<NbaBoxscoreTeam>? Players { get; init; }
}

public sealed class NbaBoxscoreTeam
{
    [JsonPropertyName("team")]
    public NbaBoxscoreTeamInfo? Team { get; init; }

    [JsonPropertyName("statistics")]
    public List<NbaBoxscoreStatistics>? Statistics { get; init; }
}

public sealed class NbaBoxscoreTeamInfo
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    [JsonPropertyName("abbreviation")]
    public string? Abbreviation { get; init; }

    [JsonPropertyName("displayName")]
    public string? DisplayName { get; init; }

    [JsonPropertyName("shortDisplayName")]
    public string? ShortDisplayName { get; init; }
}

public sealed class NbaBoxscoreStatistics
{
    [JsonPropertyName("keys")]
    public List<string>? Keys { get; init; }

    [JsonPropertyName("labels")]
    public List<string>? Labels { get; init; }

    [JsonPropertyName("athletes")]
    public List<NbaBoxscoreAthlete>? Athletes { get; init; }

    [JsonPropertyName("totals")]
    public List<string>? Totals { get; init; }
}

public sealed class NbaBoxscoreAthlete
{
    [JsonPropertyName("athlete")]
    public NbaAthlete? Athlete { get; init; }

    [JsonPropertyName("stats")]
    public List<string>? Stats { get; init; }

    [JsonPropertyName("starter")]
    public bool? Starter { get; init; }

    [JsonPropertyName("didNotPlay")]
    public bool? DidNotPlay { get; init; }
}

public sealed class NbaAthlete
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    [JsonPropertyName("displayName")]
    public string? DisplayName { get; init; }

    [JsonPropertyName("shortName")]
    public string? ShortName { get; init; }

    [JsonPropertyName("jersey")]
    public string? Jersey { get; init; }

    [JsonPropertyName("position")]
    public NbaPosition? Position { get; init; }
}

public sealed class NbaPosition
{
    [JsonPropertyName("abbreviation")]
    public string? Abbreviation { get; init; }
}
