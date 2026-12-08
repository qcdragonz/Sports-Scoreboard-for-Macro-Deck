using System.Text.Json.Serialization;

namespace HockeyLiveScores.Nba.Models;

/// <summary>
/// The subset of the ESPN NBA scoreboard response used by this plugin. Unknown members (logos,
/// statistics, betting odds, broadcasts) are ignored.
/// </summary>
public sealed class NbaScoreboardResponse
{
    [JsonPropertyName("events")]
    public List<NbaEvent>? Events { get; init; }
}

public sealed class NbaEvent
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    [JsonPropertyName("date")]
    public DateTimeOffset? Date { get; init; }

    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonPropertyName("status")]
    public NbaStatus? Status { get; init; }

    [JsonPropertyName("competitions")]
    public List<NbaCompetition>? Competitions { get; init; }
}

public sealed class NbaCompetition
{
    [JsonPropertyName("date")]
    public DateTimeOffset? Date { get; init; }

    [JsonPropertyName("status")]
    public NbaStatus? Status { get; init; }

    [JsonPropertyName("competitors")]
    public List<NbaCompetitor>? Competitors { get; init; }
}

public sealed class NbaCompetitor
{
    [JsonPropertyName("homeAway")]
    public string? HomeAway { get; init; }

    [JsonPropertyName("score")]
    [JsonConverter(typeof(NbaFlexibleScoreConverter))]
    public string? Score { get; init; }

    [JsonPropertyName("team")]
    public NbaTeam? Team { get; init; }
}

public sealed class NbaTeam
{
    [JsonPropertyName("abbreviation")]
    public string? Abbreviation { get; init; }

    [JsonPropertyName("displayName")]
    public string? DisplayName { get; init; }

    [JsonPropertyName("shortDisplayName")]
    public string? ShortDisplayName { get; init; }
}

public sealed class NbaStatus
{
    [JsonPropertyName("clock")]
    public double? Clock { get; init; }

    [JsonPropertyName("displayClock")]
    public string? DisplayClock { get; init; }

    [JsonPropertyName("period")]
    public int? Period { get; init; }

    [JsonPropertyName("type")]
    public NbaStatusType? Type { get; init; }
}

public sealed class NbaStatusType
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonPropertyName("state")]
    public string? State { get; init; }

    [JsonPropertyName("completed")]
    public bool? Completed { get; init; }

    [JsonPropertyName("description")]
    public string? Description { get; init; }

    [JsonPropertyName("detail")]
    public string? Detail { get; init; }

    [JsonPropertyName("shortDetail")]
    public string? ShortDetail { get; init; }
}
