using System.Text.Json.Serialization;

namespace HockeyLiveScores.Nhl.Models;

/// <summary>
/// Schedule-only outcome metadata. The landing response does not include this object.
/// </summary>
public sealed class NhlGameOutcome
{
    [JsonPropertyName("lastPeriodType")]
    public string? LastPeriodType { get; init; }
}
