using System.Text.Json.Serialization;

namespace HockeyLiveScores.Mlb.Models;

/// <summary>
/// The subset of the MLB Stats API schedule response used by the MLB provider. The schedule is
/// requested with <c>hydrate=team,linescore</c>.
/// </summary>
public sealed class MlbScheduleResponse
{
    [JsonPropertyName("dates")]
    public List<MlbDate>? Dates { get; init; }
}

public sealed class MlbDate
{
    [JsonPropertyName("date")]
    public string? Date { get; init; }

    [JsonPropertyName("games")]
    public List<MlbGame>? Games { get; init; }
}

public sealed class MlbGame
{
    [JsonPropertyName("gamePk")]
    public long? GamePk { get; init; }

    [JsonPropertyName("gameDate")]
    public DateTimeOffset? GameDate { get; init; }

    [JsonPropertyName("status")]
    public MlbStatus? Status { get; init; }

    [JsonPropertyName("teams")]
    public MlbTeams? Teams { get; init; }

    [JsonPropertyName("linescore")]
    public MlbLinescore? Linescore { get; init; }

    [JsonPropertyName("venue")]
    public MlbVenue? Venue { get; init; }
}

public sealed class MlbVenue
{
    [JsonPropertyName("name")]
    public string? Name { get; init; }
}

public sealed class MlbStatus
{
    [JsonPropertyName("abstractGameState")]
    public string? AbstractGameState { get; init; }

    [JsonPropertyName("codedGameState")]
    public string? CodedGameState { get; init; }

    [JsonPropertyName("detailedState")]
    public string? DetailedState { get; init; }

    [JsonPropertyName("statusCode")]
    public string? StatusCode { get; init; }

    [JsonPropertyName("startTimeTBD")]
    public bool? StartTimeTbd { get; init; }
}

public sealed class MlbTeams
{
    [JsonPropertyName("home")]
    public MlbTeamSide? Home { get; init; }

    [JsonPropertyName("away")]
    public MlbTeamSide? Away { get; init; }
}

public sealed class MlbTeamSide
{
    [JsonPropertyName("score")]
    public int? Score { get; init; }

    [JsonPropertyName("team")]
    public MlbTeam? Team { get; init; }
}

public sealed class MlbTeam
{
    [JsonPropertyName("id")]
    public int? Id { get; init; }

    [JsonPropertyName("abbreviation")]
    public string? Abbreviation { get; init; }

    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonPropertyName("teamName")]
    public string? TeamName { get; init; }

    [JsonPropertyName("locationName")]
    public string? LocationName { get; init; }
}

public sealed class MlbLinescore
{
    [JsonPropertyName("currentInning")]
    public int? CurrentInning { get; init; }

    [JsonPropertyName("currentInningOrdinal")]
    public string? CurrentInningOrdinal { get; init; }

    [JsonPropertyName("inningState")]
    public string? InningState { get; init; }

    [JsonPropertyName("inningHalf")]
    public string? InningHalf { get; init; }

    [JsonPropertyName("isTopInning")]
    public bool? IsTopInning { get; init; }

    [JsonPropertyName("scheduledInnings")]
    public int? ScheduledInnings { get; init; }

    [JsonPropertyName("balls")]
    public int? Balls { get; init; }

    [JsonPropertyName("strikes")]
    public int? Strikes { get; init; }

    [JsonPropertyName("outs")]
    public int? Outs { get; init; }

    [JsonPropertyName("teams")]
    public MlbLineTeams? Teams { get; init; }

    [JsonPropertyName("offense")]
    public MlbOffense? Offense { get; init; }
}

public sealed class MlbLineTeams
{
    [JsonPropertyName("home")]
    public MlbLineTeam? Home { get; init; }

    [JsonPropertyName("away")]
    public MlbLineTeam? Away { get; init; }
}

public sealed class MlbLineTeam
{
    [JsonPropertyName("runs")]
    public int? Runs { get; init; }

    [JsonPropertyName("hits")]
    public int? Hits { get; init; }

    [JsonPropertyName("errors")]
    public int? Errors { get; init; }

    [JsonPropertyName("leftOnBase")]
    public int? LeftOnBase { get; init; }

    [JsonPropertyName("isWinner")]
    public bool? IsWinner { get; init; }
}

public sealed class MlbOffense
{
    [JsonPropertyName("first")]
    public MlbRunner? First { get; init; }

    [JsonPropertyName("second")]
    public MlbRunner? Second { get; init; }

    [JsonPropertyName("third")]
    public MlbRunner? Third { get; init; }
}

public sealed class MlbRunner
{
    [JsonPropertyName("id")]
    public int? Id { get; init; }

    [JsonPropertyName("fullName")]
    public string? FullName { get; init; }
}
