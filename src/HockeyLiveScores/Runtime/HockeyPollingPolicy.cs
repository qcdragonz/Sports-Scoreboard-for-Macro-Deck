using HockeyLiveScores.Nhl;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// The Phase 0 adaptive polling policy. This type is pure so every interval and backoff can be tested
/// without a timer or a network request.
/// </summary>
public static class HockeyPollingPolicy
{
    public static readonly TimeSpan MinimumRequestSpacing = TimeSpan.FromSeconds(20);

    public static readonly TimeSpan LiveInterval = TimeSpan.FromSeconds(20);

    public static readonly TimeSpan IntermissionInterval = TimeSpan.FromSeconds(30);

    public static readonly TimeSpan StartingWithinOneHourInterval = TimeSpan.FromMinutes(1);

    public static readonly TimeSpan StartingWithinSixHoursInterval = TimeSpan.FromMinutes(5);

    public static readonly TimeSpan StartingWithinOneDayInterval = TimeSpan.FromMinutes(15);

    public static readonly TimeSpan FarAwayInterval = TimeSpan.FromHours(6);

    public static readonly TimeSpan FinalDisplayInterval = TimeSpan.FromMinutes(30);

    public static readonly TimeSpan UnknownInterval = TimeSpan.FromMinutes(15);

    public static readonly TimeSpan TerminalInterval = TimeSpan.FromHours(6);

    public static readonly TimeSpan FinalDisplayWindow = TimeSpan.FromHours(2);

    private static readonly TimeSpan[] BackoffIntervals =
    [
        TimeSpan.FromSeconds(30),
        TimeSpan.FromSeconds(60),
        TimeSpan.FromMinutes(2),
        TimeSpan.FromMinutes(5),
        TimeSpan.FromMinutes(15),
    ];

    public static TimeSpan GetBackoff(int consecutiveFailures)
    {
        if (consecutiveFailures <= 0)
        {
            return TimeSpan.Zero;
        }

        var index = Math.Min(consecutiveFailures - 1, BackoffIntervals.Length - 1);
        return BackoffIntervals[index];
    }

    public static TimeSpan GetInterval(HockeySnapshot snapshot, DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        if (snapshot.Status == HockeyDataStatus.Unconfigured)
        {
            return TerminalInterval;
        }

        var selection = snapshot.Selection;
        if (selection is null || selection.Status != GameSelectionStatus.Resolved)
        {
            return TerminalInterval;
        }

        var state = selection.State;

        if (state.IsLive())
        {
            return selection.Landing?.Clock?.InIntermission == true
                ? IntermissionInterval
                : LiveInterval;
        }

        if (state == NhlGameState.Final)
        {
            var firstObserved = snapshot.FinalFirstObservedUtc;
            return firstObserved is not null && nowUtc - firstObserved.Value <= FinalDisplayWindow
                ? FinalDisplayInterval
                : TerminalInterval;
        }

        if (state is NhlGameState.Scheduled or NhlGameState.PreGame)
        {
            var startUtc = selection.Landing?.StartTimeUtc ?? selection.ScheduleGame?.StartTimeUtc;
            if (startUtc is null)
            {
                return TerminalInterval;
            }

            var untilStart = startUtc.Value - nowUtc;
            if (untilStart <= TimeSpan.FromHours(1))
            {
                return StartingWithinOneHourInterval;
            }

            if (untilStart <= TimeSpan.FromHours(6))
            {
                return StartingWithinSixHoursInterval;
            }

            if (untilStart <= TimeSpan.FromHours(24))
            {
                return StartingWithinOneDayInterval;
            }

            return FarAwayInterval;
        }

        if (state is NhlGameState.Postponed or NhlGameState.Canceled)
        {
            return TerminalInterval;
        }

        return UnknownInterval;
    }
}
