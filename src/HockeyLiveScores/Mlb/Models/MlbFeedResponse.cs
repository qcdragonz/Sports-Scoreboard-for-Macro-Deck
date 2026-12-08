using System.Text.Json.Serialization;

namespace HockeyLiveScores.Mlb.Models;

/// <summary>
/// The subset of <c>GET /api/v1.1/game/{gamePk}/feed/live</c> used by Game Center. Scoring plays carry
/// the batter, the pitcher, the RBI, the inning, the outs and the runners who scored.
/// </summary>
public sealed class MlbFeedResponse
{
    [JsonPropertyName("gamePk")]
    public long? GamePk { get; init; }

    [JsonPropertyName("gameData")]
    public MlbFeedGameData? GameData { get; init; }

    [JsonPropertyName("liveData")]
    public MlbFeedLiveData? LiveData { get; init; }
}

public sealed class MlbFeedGameData
{
    [JsonPropertyName("status")]
    public MlbStatus? Status { get; init; }

    [JsonPropertyName("teams")]
    public MlbFeedTeams? Teams { get; init; }
}

public sealed class MlbFeedTeams
{
    [JsonPropertyName("away")]
    public MlbFeedTeamSide? Away { get; init; }

    [JsonPropertyName("home")]
    public MlbFeedTeamSide? Home { get; init; }
}

public sealed class MlbFeedTeamSide
{
    [JsonPropertyName("team")]
    public MlbTeam? Team { get; init; }
}

public sealed class MlbFeedLiveData
{
    [JsonPropertyName("plays")]
    public MlbFeedPlays? Plays { get; init; }

    [JsonPropertyName("linescore")]
    public MlbLinescore? Linescore { get; init; }

    [JsonPropertyName("decisions")]
    public MlbDecisions? Decisions { get; init; }
}

public sealed class MlbFeedPlays
{
    [JsonPropertyName("allPlays")]
    public List<MlbPlay>? AllPlays { get; init; }
}

public sealed class MlbPlay
{
    [JsonPropertyName("result")]
    public MlbPlayResult? Result { get; init; }

    [JsonPropertyName("about")]
    public MlbPlayAbout? About { get; init; }

    [JsonPropertyName("count")]
    public MlbPlayCount? Count { get; init; }

    [JsonPropertyName("matchup")]
    public MlbMatchup? Matchup { get; init; }

    [JsonPropertyName("runners")]
    public List<MlbRunnerMovement>? Runners { get; init; }
}

public sealed class MlbPlayResult
{
    [JsonPropertyName("type")]
    public string? Type { get; init; }

    [JsonPropertyName("event")]
    public string? Event { get; init; }

    [JsonPropertyName("eventType")]
    public string? EventType { get; init; }

    [JsonPropertyName("description")]
    public string? Description { get; init; }

    [JsonPropertyName("rbi")]
    public int? Rbi { get; init; }

    [JsonPropertyName("awayScore")]
    public int? AwayScore { get; init; }

    [JsonPropertyName("homeScore")]
    public int? HomeScore { get; init; }

    [JsonPropertyName("isOut")]
    public bool? IsOut { get; init; }
}

public sealed class MlbPlayAbout
{
    [JsonPropertyName("atBatIndex")]
    public int? AtBatIndex { get; init; }

    [JsonPropertyName("halfInning")]
    public string? HalfInning { get; init; }

    [JsonPropertyName("isTopInning")]
    public bool? IsTopInning { get; init; }

    [JsonPropertyName("inning")]
    public int? Inning { get; init; }

    [JsonPropertyName("isScoringPlay")]
    public bool? IsScoringPlay { get; init; }
}

public sealed class MlbPlayCount
{
    [JsonPropertyName("outs")]
    public int? Outs { get; init; }
}

public sealed class MlbMatchup
{
    [JsonPropertyName("batter")]
    public MlbPerson? Batter { get; init; }

    [JsonPropertyName("pitcher")]
    public MlbPerson? Pitcher { get; init; }
}

public sealed class MlbPerson
{
    [JsonPropertyName("id")]
    public int? Id { get; init; }

    [JsonPropertyName("fullName")]
    public string? FullName { get; init; }
}

public sealed class MlbRunnerMovement
{
    [JsonPropertyName("movement")]
    public MlbRunnerMovementDetails? Movement { get; init; }

    [JsonPropertyName("details")]
    public MlbRunnerDetails? Details { get; init; }
}

public sealed class MlbRunnerMovementDetails
{
    [JsonPropertyName("end")]
    public string? End { get; init; }

    [JsonPropertyName("isOut")]
    public bool? IsOut { get; init; }
}

public sealed class MlbRunnerDetails
{
    [JsonPropertyName("runner")]
    public MlbPerson? Runner { get; init; }

    [JsonPropertyName("isScoringEvent")]
    public bool? IsScoringEvent { get; init; }

    [JsonPropertyName("rbi")]
    public bool? Rbi { get; init; }
}

public sealed class MlbDecisions
{
    [JsonPropertyName("winner")]
    public MlbPerson? Winner { get; init; }

    [JsonPropertyName("loser")]
    public MlbPerson? Loser { get; init; }

    [JsonPropertyName("save")]
    public MlbPerson? Save { get; init; }
}
