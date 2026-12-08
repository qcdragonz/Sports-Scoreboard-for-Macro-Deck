using HockeyLiveScores.Nhl;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class ClockInterpolatorTests
{
    private static readonly DateTimeOffset Observed =
        new(2026, 12, 5, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public void InterpolateSecondsRemaining_CountsDownWhileRunning()
    {
        Assert.Equal(
            635,
            ClockInterpolator.InterpolateSecondsRemaining(
                645,
                true,
                Observed,
                Observed.AddSeconds(10)));
    }

    [Fact]
    public void InterpolateSecondsRemaining_FloorsFractionalElapsedTime()
    {
        Assert.Equal(
            643,
            ClockInterpolator.InterpolateSecondsRemaining(
                645,
                true,
                Observed,
                Observed.AddSeconds(1.9)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(null)]
    public void InterpolateSecondsRemaining_DoesNotMoveWhenNotRunning(bool? running)
    {
        Assert.Equal(
            645,
            ClockInterpolator.InterpolateSecondsRemaining(
                645,
                running,
                Observed,
                Observed.AddSeconds(10)));
    }

    [Fact]
    public void InterpolateSecondsRemaining_DoesNotMoveWithoutObservation()
    {
        Assert.Equal(
            645,
            ClockInterpolator.InterpolateSecondsRemaining(
                645,
                true,
                null,
                Observed.AddSeconds(10)));
    }

    [Fact]
    public void InterpolateSecondsRemaining_StopsAtZero()
    {
        Assert.Equal(
            0,
            ClockInterpolator.InterpolateSecondsRemaining(
                10,
                true,
                Observed,
                Observed.AddSeconds(20)));
    }

    [Fact]
    public void InterpolateSecondsRemaining_DoesNotRunBackwards()
    {
        Assert.Equal(
            645,
            ClockInterpolator.InterpolateSecondsRemaining(
                645,
                true,
                Observed,
                Observed.AddSeconds(-5)));
    }

    [Fact]
    public void InterpolateSecondsRemaining_ReturnsNullWhenSecondsAreMissing()
    {
        Assert.Null(
            ClockInterpolator.InterpolateSecondsRemaining(
                null,
                true,
                Observed,
                Observed.AddSeconds(10)));
    }

    [Theory]
    [InlineData(0, "00:00")]
    [InlineData(78, "01:18")]
    [InlineData(645, "10:45")]
    [InlineData(3600, "60:00")]
    [InlineData(-5, "00:00")]
    public void FormatClock_FormatsMinutesAndSeconds(int seconds, string expected)
    {
        Assert.Equal(expected, ClockInterpolator.FormatClock(seconds));
    }
}
