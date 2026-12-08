namespace HockeyLiveScores.Nhl;

/// <summary>
/// The first time the caller observed a particular game in the final state. The resolver uses this to
/// keep a final result visible for the configured window without guessing an end time from the
/// schedule response, which does not contain one.
/// </summary>
public sealed record FinalObservation(long GameId, DateTimeOffset FirstObservedFinalAtUtc);

/// <summary>
/// Inputs for favorite-team resolution. <see cref="NowUtc"/> is explicit so the resolver is pure and
/// unit-testable.
/// </summary>
public sealed record GameResolutionContext
{
    public static readonly TimeSpan DefaultFinalDisplayWindow = TimeSpan.FromHours(2);

    public required DateTimeOffset NowUtc { get; init; }

    public TimeSpan FinalDisplayWindow { get; init; } = DefaultFinalDisplayWindow;

    public FinalObservation? FinalObservation { get; init; }
}
