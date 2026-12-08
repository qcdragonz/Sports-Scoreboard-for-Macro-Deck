using System.Text.Json.Serialization;

namespace HockeyLiveScores.Nhl.Models;

/// <summary>
/// Period metadata. <c>periodType</c> is <c>REG</c>, <c>OT</c> or <c>SO</c> in the observed responses.
/// </summary>
public sealed class NhlPeriodDescriptor
{
    [JsonPropertyName("number")]
    public int? Number { get; init; }

    [JsonPropertyName("periodType")]
    public string? PeriodType { get; init; }

    [JsonPropertyName("maxRegulationPeriods")]
    public int? MaxRegulationPeriods { get; init; }
}
