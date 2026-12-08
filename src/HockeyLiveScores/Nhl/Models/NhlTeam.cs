using System.Text.Json.Serialization;

namespace HockeyLiveScores.Nhl.Models;

/// <summary>
/// The team object shared by landing and schedule responses. Scores and shots are absent on future
/// games, so every numeric field is nullable.
/// </summary>
public sealed class NhlTeam
{
    [JsonPropertyName("id")]
    public int? Id { get; init; }

    [JsonPropertyName("abbrev")]
    public string? Abbreviation { get; init; }

    [JsonPropertyName("commonName")]
    public NhlLocalizedName? CommonName { get; init; }

    [JsonPropertyName("placeName")]
    public NhlLocalizedName? PlaceName { get; init; }

    [JsonPropertyName("score")]
    public int? Score { get; init; }

    [JsonPropertyName("sog")]
    public int? ShotsOnGoal { get; init; }
}
