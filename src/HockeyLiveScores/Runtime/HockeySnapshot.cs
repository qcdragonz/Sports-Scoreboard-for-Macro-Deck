using HockeyLiveScores.Nhl;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// An immutable, cached view of the featured game. <see cref="Selection"/> is the last successfully
/// verified response and may be retained on <see cref="HockeyDataStatus.Stale"/>; the status is the
/// current verification result, not part of the game data.
/// </summary>
public sealed record HockeySnapshot
{
    public static readonly HockeySnapshot Unconfigured = new()
    {
        Status = HockeyDataStatus.Unconfigured,
    };

    public static readonly HockeySnapshot Unavailable = new()
    {
        Status = HockeyDataStatus.Unavailable,
    };

    public HockeyDataStatus Status { get; init; } = HockeyDataStatus.Unavailable;

    public GameSelection? Selection { get; init; }

    public DateTimeOffset? ObservedAtUtc { get; init; }

    public DateTimeOffset? LastSuccessUtc { get; init; }

    public DateTimeOffset? LastAttemptUtc { get; init; }

    public DateTimeOffset? FinalFirstObservedUtc { get; init; }

    public DateTimeOffset? RetryAfterUtc { get; init; }

    public int ConsecutiveFailures { get; init; }

    public string? ErrorMessage { get; init; }

    /// <summary>
    /// One of the ten static state-provider labels. Computed from the immutable snapshot so readers do
    /// not need a lock.
    /// </summary>
    public string StateId => GameStatePresenter.GetStateId(this);

    public bool HasGame => Selection is { Status: GameSelectionStatus.Resolved };
}
