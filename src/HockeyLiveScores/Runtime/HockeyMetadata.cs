namespace HockeyLiveScores.Runtime;

/// <summary>
/// The minimum metadata persisted across restarts. No scores, team snapshots or response bodies are
/// stored here.
/// </summary>
public sealed record HockeyMetadata
{
    public static readonly HockeyMetadata Empty = new();

    public string? ConfigurationFingerprint { get; init; }

    public long? FeaturedGameId { get; init; }

    public DateTimeOffset? FirstSeenFinalUtc { get; init; }

    public DateTimeOffset? LastSuccessfulRefreshUtc { get; init; }
}
