using HockeyLiveScores.Nhl;
using HockeyLiveScores.Nhl.Models;
using HockeyLiveScores.Runtime;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class HockeyPollingPolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public void GetInterval_LiveGame_UsesTwentySeconds()
    {
        var snapshot = Resolved(Now, SyntheticNhlModels.Landing(1, "LIVE"));

        Assert.Equal(TimeSpan.FromSeconds(20), HockeyPollingPolicy.GetInterval(snapshot, Now));
    }

    [Fact]
    public void GetInterval_Intermission_UsesThirtySeconds()
    {
        var landing = SyntheticNhlModels.Landing(
            1,
            "LIVE",
            period: SyntheticNhlModels.Period(2, "REG"),
            clock: SyntheticNhlModels.Clock(600, running: false, inIntermission: true));

        Assert.Equal(
            TimeSpan.FromSeconds(30),
            HockeyPollingPolicy.GetInterval(Resolved(Now, landing), Now));
    }

    [Theory]
    [InlineData(30, 60)]      // 30 minutes -> 1 minute
    [InlineData(60, 60)]      // exactly the 1 hour boundary -> 1 minute
    [InlineData(61, 300)]     // just over 1 hour -> 5 minutes
    [InlineData(360, 300)]    // exactly 6 hours -> 5 minutes
    [InlineData(361, 900)]    // just over 6 hours -> 15 minutes
    [InlineData(1440, 900)]   // exactly 24 hours -> 15 minutes
    [InlineData(1441, 21600)]  // just over 24 hours -> 6 hours
    public void GetInterval_ScheduledGame_AdaptsToTimeUntilStart(int minutesUntilStart, int expectedSeconds)
    {
        var start = Now.AddMinutes(minutesUntilStart);
        var game = SyntheticNhlModels.ScheduleGame(1, "FUT", start);

        var snapshot = new HockeySnapshot
        {
            Status = HockeyDataStatus.Ok,
            Selection = GameSelection.Resolved(1, NhlGameState.Scheduled, scheduleGame: game),
            ObservedAtUtc = Now,
        };

        Assert.Equal(
            TimeSpan.FromSeconds(expectedSeconds),
            HockeyPollingPolicy.GetInterval(snapshot, Now));
    }

    [Fact]
    public void GetInterval_FinalWithinDisplayWindow_UsesThirtyMinutes()
    {
        var snapshot = FinalSnapshot(Now.AddMinutes(-90));

        Assert.Equal(
            TimeSpan.FromMinutes(30),
            HockeyPollingPolicy.GetInterval(snapshot, Now));
    }

    [Fact]
    public void GetInterval_FinalOutsideDisplayWindow_UsesTerminalInterval()
    {
        var snapshot = FinalSnapshot(Now.AddMinutes(-121));

        Assert.Equal(
            TimeSpan.FromHours(6),
            HockeyPollingPolicy.GetInterval(snapshot, Now));
    }

    [Fact]
    public void GetInterval_FinalWithoutObservation_UsesTerminalInterval()
    {
        var snapshot = FinalSnapshot(null);

        Assert.Equal(
            TimeSpan.FromHours(6),
            HockeyPollingPolicy.GetInterval(snapshot, Now));
    }

    [Theory]
    [InlineData("PPD")]
    [InlineData("CANC")]
    public void GetInterval_TerminalStates_UseSixHours(string state)
    {
        var game = SyntheticNhlModels.ScheduleGame(1, state, Now.AddHours(-1));
        var snapshot = new HockeySnapshot
        {
            Status = HockeyDataStatus.Ok,
            Selection = GameSelection.Resolved(
                1,
                NhlGameStateMapper.Map(game),
                scheduleGame: game),
            ObservedAtUtc = Now,
        };

        Assert.Equal(TimeSpan.FromHours(6), HockeyPollingPolicy.GetInterval(snapshot, Now));
    }

    [Fact]
    public void GetInterval_UnknownState_UsesFifteenMinutes()
    {
        var game = SyntheticNhlModels.ScheduleGame(1, "SUSP", Now.AddHours(-1));
        var snapshot = new HockeySnapshot
        {
            Status = HockeyDataStatus.Ok,
            Selection = GameSelection.Resolved(
                1,
                NhlGameStateMapper.Map(game),
                scheduleGame: game),
            ObservedAtUtc = Now,
        };

        Assert.Equal(TimeSpan.FromMinutes(15), HockeyPollingPolicy.GetInterval(snapshot, Now));
    }

    [Fact]
    public void GetInterval_Unconfigured_UsesTerminalInterval()
    {
        Assert.Equal(
            TimeSpan.FromHours(6),
            HockeyPollingPolicy.GetInterval(HockeySnapshot.Unconfigured, Now));
    }

    [Fact]
    public void GetInterval_NoSelection_UsesTerminalInterval()
    {
        var snapshot = new HockeySnapshot
        {
            Status = HockeyDataStatus.Ok,
            Selection = GameSelection.None(),
            ObservedAtUtc = Now,
        };

        Assert.Equal(
            TimeSpan.FromHours(6),
            HockeyPollingPolicy.GetInterval(snapshot, Now));
    }

    [Theory]
    [InlineData(1, 30)]
    [InlineData(2, 60)]
    [InlineData(3, 120)]
    [InlineData(4, 300)]
    [InlineData(5, 900)]
    [InlineData(10, 900)]
    public void GetBackoff_FollowsTheConfiguredSequenceAndCapsAtFifteenMinutes(
        int failures,
        int expectedSeconds)
    {
        Assert.Equal(
            TimeSpan.FromSeconds(expectedSeconds),
            HockeyPollingPolicy.GetBackoff(failures));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void GetBackoff_NoFailures_IsZero(int failures)
    {
        Assert.Equal(TimeSpan.Zero, HockeyPollingPolicy.GetBackoff(failures));
    }

    private static HockeySnapshot Resolved(DateTimeOffset observedAt, NhlGameLandingResponse landing) => new()
    {
        Status = HockeyDataStatus.Ok,
        Selection = GameSelection.Resolved(
            landing.Id,
            NhlGameStateMapper.Map(landing),
            landing: landing),
        ObservedAtUtc = observedAt,
    };

    private static HockeySnapshot FinalSnapshot(DateTimeOffset? firstObserved) => new()
    {
        Status = HockeyDataStatus.Ok,
        Selection = GameSelection.Resolved(
            1,
            NhlGameState.Final,
            scheduleGame: SyntheticNhlModels.ScheduleGame(1, "FINAL", Now.AddHours(-3))),
        ObservedAtUtc = Now,
        FinalFirstObservedUtc = firstObserved,
    };
}
