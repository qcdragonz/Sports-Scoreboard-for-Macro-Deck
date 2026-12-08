using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HockeyLiveScores.Soccer.Models;

/// <summary>
/// The subset of the OpenLigaDB response used by the Soccer provider. All identifiers and names are
/// source-provided; absent properties remain null instead of being defaulted.
/// </summary>
public sealed class SoccerLeagueDto
{
    [JsonPropertyName("leagueId")]
    public int? LeagueId { get; init; }

    [JsonPropertyName("leagueName")]
    public string? LeagueName { get; init; }

    [JsonPropertyName("leagueShortcut")]
    public string? LeagueShortcut { get; init; }

    [JsonPropertyName("leagueSeason")]
    public string? LeagueSeason { get; init; }

    [JsonPropertyName("sport")]
    public SoccerSportDto? Sport { get; init; }
}

public sealed class SoccerSportDto
{
    [JsonPropertyName("sportId")]
    public int? SportId { get; init; }

    [JsonPropertyName("sportName")]
    public string? SportName { get; init; }
}

public sealed class SoccerTeamDto
{
    [JsonPropertyName("teamId")]
    public int? TeamId { get; init; }

    [JsonPropertyName("teamName")]
    public string? TeamName { get; init; }

    [JsonPropertyName("shortName")]
    public string? ShortName { get; init; }

    [JsonPropertyName("tla")]
    public string? Tla { get; init; }

    // TeamIconUrl is intentionally not modelled: the data licence does not cover the linked artwork.
}

public sealed class SoccerGroupDto
{
    [JsonPropertyName("groupName")]
    public string? GroupName { get; init; }

    [JsonPropertyName("groupOrderID")]
    public int? GroupOrderId { get; init; }

    [JsonPropertyName("groupID")]
    public int? GroupId { get; init; }
}

public sealed class SoccerMatchDto
{
    [JsonPropertyName("matchID")]
    public long? MatchId { get; init; }

    [JsonPropertyName("matchDateTime")]
    public string? MatchDateTime { get; init; }

    [JsonPropertyName("matchDateTimeUTC")]
    public string? MatchDateTimeUtc { get; init; }

    [JsonPropertyName("timeZoneID")]
    public string? TimeZoneId { get; init; }

    [JsonPropertyName("leagueId")]
    public int? LeagueId { get; init; }

    [JsonPropertyName("leagueName")]
    public string? LeagueName { get; init; }

    [JsonPropertyName("leagueShortcut")]
    public string? LeagueShortcut { get; init; }

    [JsonPropertyName("leagueSeason")]
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public int? LeagueSeason { get; init; }

    [JsonPropertyName("group")]
    public SoccerGroupDto? Group { get; init; }

    [JsonPropertyName("team1")]
    public SoccerTeamDto? Team1 { get; init; }

    [JsonPropertyName("team2")]
    public SoccerTeamDto? Team2 { get; init; }

    [JsonPropertyName("matchIsFinished")]
    public bool? MatchIsFinished { get; init; }

    [JsonPropertyName("matchResults")]
    public List<SoccerResultDto>? MatchResults { get; init; }

    [JsonPropertyName("goals")]
    public List<SoccerGoalDto>? Goals { get; init; }

    [JsonPropertyName("lastUpdateDateTime")]
    public string? LastUpdateDateTime { get; init; }
}

public sealed class SoccerResultDto
{
    [JsonPropertyName("resultTypeID")]
    public int? ResultTypeId { get; init; }

    [JsonPropertyName("resultTypeKind")]
    public string? ResultTypeKind { get; init; }

    [JsonPropertyName("pointsTeam1")]
    public int? PointsTeam1 { get; init; }

    [JsonPropertyName("pointsTeam2")]
    public int? PointsTeam2 { get; init; }

    [JsonPropertyName("resultOrderID")]
    public int? ResultOrderId { get; init; }
}

public sealed class SoccerGoalDto
{
    [JsonPropertyName("goalID")]
    public long? GoalId { get; init; }

    [JsonPropertyName("matchMinute")]
    [JsonConverter(typeof(FlexibleNullableIntConverter))]
    public int? MatchMinute { get; init; }

    [JsonPropertyName("goalGetterID")]
    public int? GoalGetterId { get; init; }

    [JsonPropertyName("goalGetterName")]
    public string? GoalGetterName { get; init; }

    [JsonPropertyName("scoringTeamId")]
    public int? ScoringTeamId { get; init; }

    [JsonPropertyName("scoreTeam1")]
    public int? ScoreTeam1 { get; init; }

    [JsonPropertyName("scoreTeam2")]
    public int? ScoreTeam2 { get; init; }

    [JsonPropertyName("isPenalty")]
    public bool? IsPenalty { get; init; }

    [JsonPropertyName("isOwnGoal")]
    public bool? IsOwnGoal { get; init; }

    [JsonPropertyName("isOvertime")]
    public bool? IsOvertime { get; init; }

    [JsonPropertyName("comment")]
    public string? Comment { get; init; }
}

/// <summary>
/// Reads numeric or numeric-string values, and defensively treats values such as "45+2" as 45. A
/// non-numeric value becomes null rather than failing the whole response.
/// </summary>
public sealed class FlexibleNullableIntConverter : JsonConverter<int?>
{
    public override int? Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Null:
                return null;
            case JsonTokenType.Number:
                if (reader.TryGetInt32(out var number))
                {
                    return number;
                }

                if (reader.TryGetDouble(out var real)
                    && real <= int.MaxValue
                    && real >= int.MinValue)
                {
                    return (int)Math.Round(real, MidpointRounding.AwayFromZero);
                }

                return null;
            case JsonTokenType.String:
                var text = reader.GetString();
                if (string.IsNullOrWhiteSpace(text))
                {
                    return null;
                }

                var span = text.AsSpan().TrimStart();
                var length = 0;
                while (length < span.Length && char.IsDigit(span[length]))
                {
                    length++;
                }

                return length > 0
                    && int.TryParse(
                        span[..length],
                        NumberStyles.Integer,
                        CultureInfo.InvariantCulture,
                        out var parsed)
                    ? parsed
                    : null;
            default:
                reader.Skip();
                return null;
        }
    }

    public override void Write(
        Utf8JsonWriter writer,
        int? value,
        JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteNumberValue(value.Value);
    }
}
