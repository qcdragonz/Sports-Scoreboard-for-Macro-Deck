using System.Text.Json.Serialization;

namespace HockeyLiveScores.Nhl.Models;

/// <summary>
/// The live clock. <c>running</c> is false during intermission and when play is stopped.
/// </summary>
public sealed class NhlClock
{
    [JsonPropertyName("timeRemaining")]
    public string? TimeRemaining { get; init; }

    [JsonPropertyName("secondsRemaining")]
    public int? SecondsRemaining { get; init; }

    [JsonPropertyName("running")]
    public bool? Running { get; init; }

    [JsonPropertyName("inIntermission")]
    public bool? InIntermission { get; init; }
}
