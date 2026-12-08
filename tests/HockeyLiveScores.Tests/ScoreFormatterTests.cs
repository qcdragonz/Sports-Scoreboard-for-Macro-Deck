using HockeyLiveScores.Nhl;
using HockeyLiveScores.Nhl.Models;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class ScoreFormatterTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 5, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Format_ScheduledGameWithoutClockDoesNotInventAValue()
    {
        var landing = SyntheticNhlModels.Landing(
            2026020471,
            "FUT",
            new DateTimeOffset(2026, 12, 6, 0, 0, 0, TimeSpan.Zero),
            home: SyntheticNhlModels.Team("CAR", "Carolina", "Hurricanes"),
            away: SyntheticNhlModels.Team("TOR", "Toronto", "Maple Leafs"));

        var formatted = ScoreFormatter.Format(
            SyntheticNhlModels.Resolve(landing),
            Now,
            FixedOffset("Test/MinusFive", -5));

        Assert.Equal("Toronto Maple Leafs at Carolina Hurricanes", formatted.Matchup);
        Assert.Equal("Scheduled", formatted.Status);
        Assert.Null(formatted.Clock);
        Assert.Null(formatted.Scoreline);
        Assert.Null(formatted.HomeScore);
        Assert.Null(formatted.AwayScore);
        Assert.Null(formatted.ShotsLine);
        Assert.Null(formatted.Period);
        Assert.Null(formatted.Detail);
        Assert.Equal("2026-12-05 19:00 -05:00", formatted.ScheduledStartLocal);
    }

    [Fact]
    public void Format_LiveGameInterpolatesClockAndShowsScoreAndShots()
    {
        var landing = SyntheticNhlModels.Landing(
            2026020467,
            "LIVE",
            Now,
            SyntheticNhlModels.Period(1, "REG"),
            SyntheticNhlModels.Clock(213, true),
            SyntheticNhlModels.Team("PIT", "Pittsburgh", "Penguins", 0, 9),
            SyntheticNhlModels.Team("NJD", "New Jersey", "Devils", 3, 12));

        var formatted = ScoreFormatter.Format(
            SyntheticNhlModels.Resolve(landing),
            Now.AddSeconds(13),
            snapshotObservedAtUtc: Now);

        Assert.Equal("Live", formatted.Status);
        Assert.Equal("1st", formatted.Period);
        Assert.Equal("03:20", formatted.Clock);
        Assert.Equal("NJD 3 - 0 PIT", formatted.Scoreline);
        Assert.Equal("Shots: NJD 12 - 9 PIT", formatted.ShotsLine);
        Assert.Equal(0, formatted.HomeScore);
        Assert.Equal(3, formatted.AwayScore);
        Assert.Equal(9, formatted.HomeShotsOnGoal);
        Assert.Equal(12, formatted.AwayShotsOnGoal);
    }

    [Fact]
    public void Format_IntermissionShowsIntermissionAndHidesClock()
    {
        var landing = SyntheticNhlModels.Landing(
            2026020466,
            "LIVE",
            Now,
            SyntheticNhlModels.Period(2, "REG"),
            SyntheticNhlModels.Clock(645, false, true),
            SyntheticNhlModels.Team("NSH", "Nashville", "Predators", 1, 12),
            SyntheticNhlModels.Team("CBJ", "Columbus", "Blue Jackets", 1, 17));

        var formatted = ScoreFormatter.Format(SyntheticNhlModels.Resolve(landing), Now);

        Assert.Equal("Intermission", formatted.Status);
        Assert.True(formatted.IsIntermission);
        Assert.Null(formatted.Clock);
        Assert.Equal("2nd", formatted.Period);
    }

    [Fact]
    public void Format_CriticalStateIsPresentedAsLive()
    {
        var landing = SyntheticNhlModels.Landing(
            2026020464,
            "CRIT",
            Now,
            SyntheticNhlModels.Period(3, "REG"),
            SyntheticNhlModels.Clock(78, true),
            SyntheticNhlModels.Team("BOS", "Boston", "Bruins", 6, 20),
            SyntheticNhlModels.Team("DET", "Detroit", "Red Wings", 3, 31));

        var formatted = ScoreFormatter.Format(
            SyntheticNhlModels.Resolve(landing),
            Now.AddSeconds(8),
            snapshotObservedAtUtc: Now);

        Assert.Equal("Live", formatted.Status);
        Assert.Equal("01:10", formatted.Clock);
    }

    [Fact]
    public void Format_LiveGameWithoutClockLeavesClockNull()
    {
        var landing = SyntheticNhlModels.Landing(
            1,
            "LIVE",
            Now,
            SyntheticNhlModels.Period(1, "REG"),
            clock: null,
            home: SyntheticNhlModels.Team("TOR", score: 1),
            away: SyntheticNhlModels.Team("FLA", score: 2));

        var formatted = ScoreFormatter.Format(SyntheticNhlModels.Resolve(landing), Now);

        Assert.Equal("Live", formatted.Status);
        Assert.Null(formatted.Clock);
    }

    [Fact]
    public void Format_FinalRegulation()
    {
        var landing = SyntheticNhlModels.Landing(
            2026020448,
            "FINAL",
            Now,
            SyntheticNhlModels.Period(3, "REG"),
            SyntheticNhlModels.Clock(0, false),
            SyntheticNhlModels.Team("TOR", "Toronto", "Maple Leafs", 1, 29),
            SyntheticNhlModels.Team("FLA", "Florida", "Panthers", 2, 24));

        var formatted = ScoreFormatter.Format(SyntheticNhlModels.Resolve(landing), Now);

        Assert.Equal("Final", formatted.Status);
        Assert.Equal("3rd", formatted.Period);
        Assert.Null(formatted.Clock);
        Assert.Equal("FLA 2 - 1 TOR", formatted.Scoreline);
    }

    [Fact]
    public void Format_OvertimeFinal()
    {
        var landing = SyntheticNhlModels.Landing(
            2026010007,
            "FINAL",
            Now,
            SyntheticNhlModels.Period(4, "OT"),
            SyntheticNhlModels.Clock(38, false),
            SyntheticNhlModels.Team("MTL", "Montreal", "Canadiens", 4, 30),
            SyntheticNhlModels.Team("TOR", "Toronto", "Maple Leafs", 3, 21));

        var formatted = ScoreFormatter.Format(SyntheticNhlModels.Resolve(landing), Now);

        Assert.Equal("Final (OT)", formatted.Status);
        Assert.Equal("OT", formatted.Period);
    }

    [Fact]
    public void Format_ShootoutFinal()
    {
        var landing = SyntheticNhlModels.Landing(
            2026020065,
            "OFF",
            Now,
            SyntheticNhlModels.Period(5, "SO"),
            SyntheticNhlModels.Clock(0, false),
            SyntheticNhlModels.Team("VGK", "Vegas", "Golden Knights", 4, 43),
            SyntheticNhlModels.Team("TOR", "Toronto", "Maple Leafs", 3, 24));

        var formatted = ScoreFormatter.Format(SyntheticNhlModels.Resolve(landing), Now);

        Assert.Equal("Final (SO)", formatted.Status);
        Assert.Equal("SO", formatted.Period);
    }

    [Fact]
    public void Format_FinalUsesScheduleOutcomeWhenLandingHasNoDescriptor()
    {
        var scheduleGame = new NhlScheduleGame
        {
            Id = 1,
            GameState = "OFF",
            GameOutcome = new NhlGameOutcome { LastPeriodType = "SO" },
            HomeTeam = SyntheticNhlModels.Team("TOR", score: 3, shotsOnGoal: 31),
            AwayTeam = SyntheticNhlModels.Team("FLA", score: 4, shotsOnGoal: 28),
        };

        var selection = GameSelection.Resolved(1, NhlGameState.Final, scheduleGame);
        var formatted = ScoreFormatter.Format(selection, Now);

        Assert.Equal("Final (SO)", formatted.Status);
        Assert.Null(formatted.Period);
        Assert.Equal("Shots: FLA 28 - 31 TOR", formatted.ShotsLine);
    }

    [Fact]
    public void Format_FinalUsesOutcomeWhenDescriptorIsRegulation()
    {
        var scheduleGame = new NhlScheduleGame
        {
            Id = 1,
            GameState = "FINAL",
            PeriodDescriptor = SyntheticNhlModels.Period(3, "REG"),
            GameOutcome = new NhlGameOutcome { LastPeriodType = "OT" },
            HomeTeam = SyntheticNhlModels.Team("TOR", score: 3),
            AwayTeam = SyntheticNhlModels.Team("FLA", score: 4),
        };

        var selection = GameSelection.Resolved(1, NhlGameState.Final, scheduleGame);
        var formatted = ScoreFormatter.Format(selection, Now);

        Assert.Equal("Final (OT)", formatted.Status);
        Assert.Equal("3rd", formatted.Period);
    }

    [Fact]
    public void Format_MissingFieldsStayNull()
    {
        var landing = new NhlGameLandingResponse
        {
            Id = 1,
            GameState = "FUT",
        };

        var selection = GameSelection.Resolved(1, NhlGameState.Scheduled, landing: landing);
        var formatted = ScoreFormatter.Format(selection, Now);

        Assert.Equal("Scheduled", formatted.Status);
        Assert.Null(formatted.Matchup);
        Assert.Null(formatted.Scoreline);
        Assert.Null(formatted.HomeScore);
        Assert.Null(formatted.AwayScore);
        Assert.Null(formatted.ShotsLine);
        Assert.Null(formatted.Period);
        Assert.Null(formatted.Clock);
        Assert.Null(formatted.ScheduledStartLocal);
    }

    [Fact]
    public void Format_UnknownStateIsNotPresentedAsLiveOrFinal()
    {
        var landing = SyntheticNhlModels.Landing(
            1,
            "XYZ",
            Now,
            home: SyntheticNhlModels.Team("TOR", score: 1),
            away: SyntheticNhlModels.Team("FLA", score: 2));

        var formatted = ScoreFormatter.Format(SyntheticNhlModels.Resolve(landing), Now);

        Assert.Equal("Unknown", formatted.Status);
        Assert.NotEqual("Live", formatted.Status);
        Assert.NotEqual("Final", formatted.Status);
        Assert.NotEqual("Postponed", formatted.Status);
        Assert.NotEqual("Canceled", formatted.Status);
    }

    [Theory]
    [InlineData("PRE", "Pregame")]
    [InlineData("PPD", "Postponed")]
    [InlineData("CANC", "Canceled")]
    [InlineData("SUSP", "Suspended")]
    public void Format_StatusCodesMapToConservativeLabels(string state, string expectedStatus)
    {
        var landing = SyntheticNhlModels.Landing(1, state, Now);
        var formatted = ScoreFormatter.Format(SyntheticNhlModels.Resolve(landing), Now);

        Assert.Equal(expectedStatus, formatted.Status);
    }

    [Fact]
    public void Format_PartialScoresDoNotProduceAnInventedScoreline()
    {
        var landing = SyntheticNhlModels.Landing(
            1,
            "LIVE",
            Now,
            SyntheticNhlModels.Period(1, "REG"),
            SyntheticNhlModels.Clock(100, true),
            home: SyntheticNhlModels.Team("TOR", score: 1),
            away: SyntheticNhlModels.Team("FLA"));

        var formatted = ScoreFormatter.Format(SyntheticNhlModels.Resolve(landing), Now);

        Assert.Null(formatted.Scoreline);
        Assert.Null(formatted.ShotsLine);
        Assert.Equal(1, formatted.HomeScore);
        Assert.Null(formatted.AwayScore);
    }

    [Fact]
    public void Format_ConvertsStartTimeAcrossMidnightForward()
    {
        var landing = SyntheticNhlModels.Landing(
            1,
            "FUT",
            new DateTimeOffset(2026, 12, 6, 0, 0, 0, TimeSpan.Zero));

        var formatted = ScoreFormatter.Format(
            SyntheticNhlModels.Resolve(landing),
            Now,
            FixedOffset("Test/PlusThirteen", 13));

        Assert.Equal("2026-12-06 13:00 +13:00", formatted.ScheduledStartLocal);
    }

    [Fact]
    public void Format_ConvertsStartTimeAcrossMidnightBackward()
    {
        var landing = SyntheticNhlModels.Landing(
            1,
            "FUT",
            new DateTimeOffset(2026, 12, 6, 0, 30, 0, TimeSpan.Zero));

        var formatted = ScoreFormatter.Format(
            SyntheticNhlModels.Resolve(landing),
            Now,
            FixedOffset("Test/MinusTen", -10));

        Assert.Equal("2026-12-05 14:30 -10:00", formatted.ScheduledStartLocal);
    }

    [Theory]
    [InlineData(GameSelectionStatus.None, "No game")]
    [InlineData(GameSelectionStatus.InvalidRequest, "Invalid game")]
    [InlineData(GameSelectionStatus.Unavailable, "Unavailable")]
    public void Format_NonResolvedSelectionProducesAStatus(
        GameSelectionStatus status,
        string expected)
    {
        var selection = new GameSelection
        {
            Status = status,
            Message = "detail",
        };

        var formatted = ScoreFormatter.Format(selection, Now);

        Assert.Equal(expected, formatted.Status);
        Assert.Equal("detail", formatted.Detail);
    }

    private static TimeZoneInfo FixedOffset(string id, double hours) =>
        TimeZoneInfo.CreateCustomTimeZone(
            id,
            TimeSpan.FromHours(hours),
            id,
            id);
}
