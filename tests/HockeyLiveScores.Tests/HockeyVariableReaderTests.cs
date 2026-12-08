using System.Globalization;
using HockeyLiveScores.Nhl;
using HockeyLiveScores.Runtime;
using MacroDeck.Sdk.Variables;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class HockeyVariableReaderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Unconfigured_ExposesStatusButNoGameValues()
    {
        var snapshot = HockeySnapshot.Unconfigured;

        Assert.Equal("unconfigured", Read(HockeyVariableCatalog.StateId, snapshot).Value);
        Assert.Equal("unconfigured", Read(HockeyVariableCatalog.DataStatusId, snapshot).Value);
        Assert.Null(Read(HockeyVariableCatalog.AwayScoreId, snapshot).Value);
        Assert.Null(Read(HockeyVariableCatalog.ClockId, snapshot).Value);
        Assert.Null(Read(HockeyVariableCatalog.IsLiveId, snapshot).Value);
        Assert.Null(Read(HockeyVariableCatalog.GameIdId, snapshot).Value);
    }

    [Fact]
    public void Unavailable_ExposesStatusButNoGameValues()
    {
        var snapshot = new HockeySnapshot
        {
            Status = HockeyDataStatus.Unavailable,
            ErrorMessage = "connection failed",
        };

        Assert.Equal("unavailable", Read(HockeyVariableCatalog.StateId, snapshot).Value);
        Assert.Equal("unavailable", Read(HockeyVariableCatalog.DataStatusId, snapshot).Value);
        Assert.Null(Read(HockeyVariableCatalog.AwayScoreId, snapshot).Value);
    }

    [Fact]
    public void NoGame_IsDistinctFromUnavailable()
    {
        var snapshot = new HockeySnapshot
        {
            Status = HockeyDataStatus.Ok,
            Selection = GameSelection.None(),
        };

        Assert.Equal("no-game", Read(HockeyVariableCatalog.StateId, snapshot).Value);
        Assert.Equal("ok", Read(HockeyVariableCatalog.DataStatusId, snapshot).Value);
        Assert.Null(Read(HockeyVariableCatalog.HomeScoreId, snapshot).Value);
    }

    [Fact]
    public void StaleSnapshot_ReportsStaleButKeepsTheLastVerifiedValues()
    {
        var snapshot = LiveSnapshot() with
        {
            Status = HockeyDataStatus.Stale,
            ErrorMessage = "timeout",
        };

        Assert.Equal("live", Read(HockeyVariableCatalog.StateId, snapshot).Value);
        Assert.Equal("stale", Read(HockeyVariableCatalog.DataStatusId, snapshot).Value);
        Assert.Equal(3, Read(HockeyVariableCatalog.HomeScoreId, snapshot).Value);
        Assert.Equal("TOR", Read(HockeyVariableCatalog.HomeTeamId, snapshot).Value);
    }

    [Fact]
    public void LiveGame_FormatsEveryVariableFromTheCachedSnapshot()
    {
        var snapshot = LiveSnapshot();

        Assert.Equal("live", Read(HockeyVariableCatalog.StateId, snapshot).Value);
        Assert.Equal("ok", Read(HockeyVariableCatalog.DataStatusId, snapshot).Value);
        Assert.Equal("Live", Read(HockeyVariableCatalog.GameStatusId, snapshot).Value);
        Assert.Equal("Live 2nd 10:00", Read(HockeyVariableCatalog.StatusLineId, snapshot).Value);
        Assert.Equal(
            "Florida Panthers at Toronto Maple Leafs",
            Read(HockeyVariableCatalog.MatchupId, snapshot).Value);
        Assert.Equal("FLA", Read(HockeyVariableCatalog.AwayTeamId, snapshot).Value);
        Assert.Equal("TOR", Read(HockeyVariableCatalog.HomeTeamId, snapshot).Value);
        Assert.Equal(2, Read(HockeyVariableCatalog.AwayScoreId, snapshot).Value);
        Assert.Equal(3, Read(HockeyVariableCatalog.HomeScoreId, snapshot).Value);
        Assert.Equal(14, Read(HockeyVariableCatalog.AwayShotsId, snapshot).Value);
        Assert.Equal(20, Read(HockeyVariableCatalog.HomeShotsId, snapshot).Value);
        Assert.Equal("2nd", Read(HockeyVariableCatalog.PeriodId, snapshot).Value);
        Assert.Equal("10:00", Read(HockeyVariableCatalog.ClockId, snapshot).Value);
        Assert.Equal("FLA 2 - 3 TOR", Read(HockeyVariableCatalog.ScorelineId, snapshot).Value);
        Assert.Equal(
            "Shots: FLA 14 - 20 TOR",
            Read(HockeyVariableCatalog.ShotsId, snapshot).Value);
        Assert.Equal(true, Read(HockeyVariableCatalog.IsLiveId, snapshot).Value);
        Assert.Equal(false, Read(HockeyVariableCatalog.IsIntermissionId, snapshot).Value);
        Assert.Equal("2026020471", Read(HockeyVariableCatalog.GameIdId, snapshot).Value);
    }

    [Fact]
    public void StartTime_UsesTheInvariantLayoutByDefault()
    {
        var snapshot = LiveSnapshot();

        Assert.Equal(
            "2026-12-05 19:00 +00:00",
            Read(HockeyVariableCatalog.StartTimeId, snapshot).Value);
    }

    [Fact]
    public void StartTime_UsesTheHostLocaleWhenOneIsSupplied()
    {
        var snapshot = LiveSnapshot();
        var reading = HockeyVariableReader.Read(
            HockeyVariableCatalog.StartTimeId,
            snapshot,
            Now,
            TimeZoneInfo.Utc,
            CultureInfo.GetCultureInfo("de-DE"));

        var value = Assert.IsType<string>(reading.Value);
        Assert.Contains("05.12.2026", value, StringComparison.Ordinal);
        Assert.Contains("19:00", value, StringComparison.Ordinal);
        Assert.NotEqual("2026-12-05 19:00 +00:00", value);
    }

    [Fact]
    public void MissingScoresAndShots_StayUnavailableRatherThanBecomingZero()
    {
        var snapshot = new HockeySnapshot
        {
            Status = HockeyDataStatus.Ok,
            Selection = GameSelection.Resolved(
                2026020471,
                NhlGameState.Live,
                landing: SyntheticNhlModels.Landing(
                    2026020471,
                    "LIVE",
                    startTimeUtc: Now.AddHours(-1),
                    period: SyntheticNhlModels.Period(1, "REG"),
                    clock: SyntheticNhlModels.Clock(1200, running: false))),
            ObservedAtUtc = Now,
        };

        Assert.Null(Read(HockeyVariableCatalog.AwayScoreId, snapshot).Value);
        Assert.Null(Read(HockeyVariableCatalog.HomeScoreId, snapshot).Value);
        Assert.Null(Read(HockeyVariableCatalog.AwayShotsId, snapshot).Value);
        Assert.Null(Read(HockeyVariableCatalog.HomeShotsId, snapshot).Value);
        Assert.Null(Read(HockeyVariableCatalog.ScorelineId, snapshot).Value);
        Assert.Null(Read(HockeyVariableCatalog.ShotsId, snapshot).Value);
    }

    [Fact]
    public void FinalGame_IsNotLive()
    {
        var landing = SyntheticNhlModels.Landing(
            2026020471,
            "FINAL",
            startTimeUtc: Now.AddHours(-3),
            home: SyntheticNhlModels.Team("TOR", score: 3, shotsOnGoal: 20),
            away: SyntheticNhlModels.Team("FLA", score: 2, shotsOnGoal: 14));

        var snapshot = new HockeySnapshot
        {
            Status = HockeyDataStatus.Ok,
            Selection = GameSelection.Resolved(2026020471, NhlGameState.Final, landing: landing),
            ObservedAtUtc = Now,
        };

        Assert.Equal("final", Read(HockeyVariableCatalog.StateId, snapshot).Value);
        Assert.Equal("Final", Read(HockeyVariableCatalog.StatusLineId, snapshot).Value);
        Assert.Equal(false, Read(HockeyVariableCatalog.IsLiveId, snapshot).Value);
        Assert.Equal(false, Read(HockeyVariableCatalog.IsIntermissionId, snapshot).Value);
    }

    [Fact]
    public void UnknownVariable_IsUnavailable()
    {
        Assert.Null(Read("not-a-variable", LiveSnapshot()).Value);
    }

    private static VariableReading Read(string localId, HockeySnapshot snapshot) =>
        HockeyVariableReader.Read(localId, snapshot, Now, TimeZoneInfo.Utc, CultureInfo.InvariantCulture);

    private static HockeySnapshot LiveSnapshot()
    {
        var landing = SyntheticNhlModels.Landing(
            2026020471,
            "LIVE",
            startTimeUtc: Now.AddHours(-1),
            period: SyntheticNhlModels.Period(2, "REG"),
            clock: SyntheticNhlModels.Clock(600, running: false),
            home: SyntheticNhlModels.Team("TOR", "Toronto", "Maple Leafs", score: 3, shotsOnGoal: 20),
            away: SyntheticNhlModels.Team("FLA", "Florida", "Panthers", score: 2, shotsOnGoal: 14));

        return new HockeySnapshot
        {
            Status = HockeyDataStatus.Ok,
            Selection = GameSelection.Resolved(2026020471, NhlGameState.Live, landing: landing),
            ObservedAtUtc = Now,
            LastSuccessUtc = Now,
        };
    }
}
