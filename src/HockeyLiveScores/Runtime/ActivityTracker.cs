namespace HockeyLiveScores.Runtime;

/// <summary>
/// Derives activity from the host's state-provider read cadence only. Variable reads are never used as
/// an activity signal because the host reads eager variables whether a button is displayed or not.
/// </summary>
/// <remarks>
/// An idle host polls a state provider roughly every 30 seconds. A read that follows the previous one
/// within <see cref="ActiveReadGap"/> is treated as active use; a slower read only records the
/// observation so the next fast read can wake the coordinator. If no read has ever been observed, the
/// plugin assumes it is active rather than idle.
/// </remarks>
public sealed class ActivityTracker
{
    public static readonly TimeSpan ActiveReadGap = TimeSpan.FromSeconds(10);

    public static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(10);

    private long _lastReadUtcTicks;
    private long _lastActiveUtcTicks;

    /// <summary>
    /// Records a state-provider read. Returns true when the read proves activity and the coordinator
    /// should be woken.
    /// </summary>
    public bool RecordStateRead(DateTimeOffset now)
    {
        var ticks = now.UtcTicks;
        var previousRead = Interlocked.Exchange(ref _lastReadUtcTicks, ticks);

        if (previousRead == 0)
        {
            // First read ever: assume active rather than idle.
            Interlocked.Exchange(ref _lastActiveUtcTicks, ticks);
            return true;
        }

        if (ticks - previousRead > ActiveReadGap.Ticks)
        {
            // A lone read after an idle heartbeat is not proof of continued inactivity forever; it is
            // simply not proof of activity yet. A following fast read will mark activity.
            return false;
        }

        var previousActive = Interlocked.Exchange(ref _lastActiveUtcTicks, ticks);
        var wasIdle = previousActive != 0 && ticks - previousActive > IdleTimeout.Ticks;
        return wasIdle;
    }

    /// <summary>
    /// Marks explicit use, such as a manual refresh, as activity regardless of the read cadence.
    /// </summary>
    public bool RecordExternalActivity(DateTimeOffset now)
    {
        var ticks = now.UtcTicks;
        var previous = Interlocked.Exchange(ref _lastActiveUtcTicks, ticks);
        return previous == 0 || ticks - previous > IdleTimeout.Ticks;
    }

    public bool ShouldPoll(DateTimeOffset now)
    {
        var lastActive = Interlocked.Read(ref _lastActiveUtcTicks);
        return lastActive == 0 || now.UtcTicks - lastActive <= IdleTimeout.Ticks;
    }

    public bool IsIdle(DateTimeOffset now) => !ShouldPoll(now);

    public void Reset()
    {
        Interlocked.Exchange(ref _lastReadUtcTicks, 0);
        Interlocked.Exchange(ref _lastActiveUtcTicks, 0);
    }
}
