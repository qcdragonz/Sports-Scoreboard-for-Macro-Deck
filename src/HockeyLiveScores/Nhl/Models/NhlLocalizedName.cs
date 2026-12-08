using System.Text.Json.Serialization;

namespace HockeyLiveScores.Nhl.Models;

/// <summary>
/// The localized-name shape used by the NHL API. v1 only reads the default (English) value.
/// </summary>
public sealed class NhlLocalizedName
{
    [JsonPropertyName("default")]
    public string? Default { get; init; }
}
