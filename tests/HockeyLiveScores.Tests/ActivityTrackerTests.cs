using HockeyLiveScores.Runtime;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class ActivityTrackerTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 5, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public void NoObservedReads_IsTreatedAsActive()
    {
        var tracker = new ActivityTracker();

        Assert.True(tracker.ShouldPoll(Start));
        Assert.False(tracker.IsIdle(Start));
    }

    [Fact]
    public void FirstRead_IsTreatedAsActivity()
    {
        var tracker = new ActivityTracker();

        Assert.True(tracker.RecordStateRead(Start));
        Assert.True(tracker.ShouldPoll(Start));
    }

    [Fact]
    public void ConsecutiveReadsWithinTenSeconds_KeepThePluginActive()
    {
        var tracker = new ActivityTracker();
        tracker.RecordStateRead(Start);

        for (var second = 2; second <= 60; second += 2)
        {
            tracker.RecordStateRead(Start.AddSeconds(second));
        }

        Assert.True(tracker.ShouldPoll(Start.AddMinutes(9)));
        Assert.False(tracker.IsIdle(Start.AddMinutes(9)));
    }

    [Fact]
    public void AReadExactlyAtTheTenSecondBoundary_RefreshesTheActiveTimestamp()
    {
        var tracker = new ActivityTracker();
        tracker.RecordStateRead(Start);

        tracker.RecordStateRead(Start.AddSeconds(10));

        // Ten minutes after the boundary read is still active; ten minutes after the original read
        // would not be.
        Assert.True(tracker.ShouldPoll(Start.AddSeconds(10).AddMinutes(10)));
    }

    [Fact]
    public void NoFastReadForTenMinutes_StopsPolling()
    {
        var tracker = new ActivityTracker();
        tracker.RecordStateRead(Start);

        Assert.True(tracker.ShouldPoll(Start.AddMinutes(10)));
        Assert.False(tracker.ShouldPoll(Start.AddMinutes(10).AddSeconds(1)));
        Assert.True(tracker.IsIdle(Start.AddMinutes(10).AddSeconds(1)));
    }

    [Fact]
    public void IdleHeartbeatReads_DoNotCountAsActivity()
    {
        var tracker = new ActivityTracker();
        tracker.RecordStateRead(Start);

        for (var second = 30; second <= 600; second += 30)
        {
            Assert.False(tracker.RecordStateRead(Start.AddSeconds(second)));
        }

        Assert.True(tracker.IsIdle(Start.AddSeconds(601)));
    }

    [Fact]
    public void FirstReadAfterAnIdleGap_DoesNotPermanentlyPreventWakeup()
    {
        var tracker = new ActivityTracker();
        tracker.RecordStateRead(Start);

        var wakeAttempt = Start.AddMinutes(11);

        // The first read after an idle heartbeat gap is not enough proof on its own.
        Assert.False(tracker.RecordStateRead(wakeAttempt));
        Assert.True(tracker.IsIdle(wakeAttempt));

        // A following read at the active cadence proves the host is being used again.
        Assert.True(tracker.RecordStateRead(wakeAttempt.AddSeconds(2)));
        Assert.True(tracker.ShouldPoll(wakeAttempt.AddSeconds(2)));
    }

    [Fact]
    public void ExternalActivity_WakesAnIdleTracker()
    {
        var tracker = new ActivityTracker();
        tracker.RecordStateRead(Start);

        var wake = Start.AddMinutes(15);

        Assert.True(tracker.IsIdle(wake));
        Assert.True(tracker.RecordExternalActivity(wake));
        Assert.True(tracker.ShouldPoll(wake));
    }

    [Fact]
    public void Reset_ForgetsPreviousActivity()
    {
        var tracker = new ActivityTracker();
        tracker.RecordStateRead(Start);
        Assert.True(tracker.IsIdle(Start.AddMinutes(15)));

        tracker.Reset();

        Assert.True(tracker.ShouldPoll(Start.AddMinutes(15)));
        Assert.True(tracker.RecordStateRead(Start.AddMinutes(15)));
    }
}
