namespace HockeyLiveScores.Runtime;

public enum HockeyRefreshOutcome
{
    Success = 0,
    Skipped,
    NotConfigured,
    Failed,
}

/// <summary>
/// The result of one coordinator refresh attempt. <see cref="Requested"/> is false when an existing
/// request was reused or the minimum request spacing was still in effect.
/// </summary>
public sealed record HockeyRefreshResult
{
    public HockeyRefreshOutcome Outcome { get; init; } = HockeyRefreshOutcome.Failed;

    public HockeySnapshot Snapshot { get; init; } = HockeySnapshot.Unavailable;

    public string? ErrorMessage { get; init; }

    public TimeSpan? RetryAfter { get; init; }

    public bool Requested { get; init; }

    public static HockeyRefreshResult Success(HockeySnapshot snapshot) => new()
    {
        Outcome = HockeyRefreshOutcome.Success,
        Snapshot = snapshot,
        Requested = true,
    };

    public static HockeyRefreshResult Skipped(HockeySnapshot snapshot, TimeSpan retryAfter) => new()
    {
        Outcome = HockeyRefreshOutcome.Skipped,
        Snapshot = snapshot,
        RetryAfter = retryAfter,
        Requested = false,
    };

    public static HockeyRefreshResult NotConfigured() => new()
    {
        Outcome = HockeyRefreshOutcome.NotConfigured,
        Snapshot = HockeySnapshot.Unconfigured,
        Requested = false,
    };

    public static HockeyRefreshResult Failed(HockeySnapshot snapshot, string message, TimeSpan retryAfter) => new()
    {
        Outcome = HockeyRefreshOutcome.Failed,
        Snapshot = snapshot,
        ErrorMessage = message,
        RetryAfter = retryAfter,
        Requested = true,
    };
}
