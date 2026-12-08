using HockeyLiveScores.Nhl;
using HockeyLiveScores.Nhl.Models;

namespace HockeyLiveScores.Tests;

/// <summary>
/// Builders for resolver and formatter tests. Using model instances directly keeps those tests focused
/// on pure logic; the API client tests cover JSON deserialization separately.
/// </summary>
internal static class SyntheticNhlModels
{
    public static NhlTeam Team(
        string abbreviation,
        string? place = null,
        string? common = null,
        int? score = null,
        int? shotsOnGoal = null) =>
        new()
        {
            Abbreviation = abbreviation,
            PlaceName = place is null ? null : new NhlLocalizedName { Default = place },
            CommonName = common is null ? null : new NhlLocalizedName { Default = common },
            Score = score,
            ShotsOnGoal = shotsOnGoal,
        };

    public static NhlPeriodDescriptor Period(int? number, string? periodType) =>
        new()
        {
            Number = number,
            PeriodType = periodType,
            MaxRegulationPeriods = 3,
        };

    public static NhlClock Clock(int? secondsRemaining, bool? running, bool? inIntermission = false) =>
        new()
        {
            TimeRemaining = secondsRemaining is null
                ? null
                : ClockInterpolator.FormatClock(secondsRemaining.Value),
            SecondsRemaining = secondsRemaining,
            Running = running,
            InIntermission = inIntermission,
        };

    public static NhlScheduleGame ScheduleGame(
        long id,
        string state,
        DateTimeOffset? startTimeUtc,
        string homeAbbreviation = "TOR",
        string awayAbbreviation = "FLA",
        string scheduleState = "OK",
        string? homePlace = null,
        string? homeCommon = null,
        string? awayPlace = null,
        string? awayCommon = null,
        int? homeScore = null,
        int? awayScore = null,
        int? homeShotsOnGoal = null,
        int? awayShotsOnGoal = null,
        NhlPeriodDescriptor? period = null,
        NhlClock? clock = null,
        NhlGameOutcome? gameOutcome = null) =>
        new()
        {
            Id = id,
            GameState = state,
            GameScheduleState = scheduleState,
            StartTimeUtc = startTimeUtc,
            PeriodDescriptor = period,
            Clock = clock,
            GameOutcome = gameOutcome,
            HomeTeam = Team(homeAbbreviation, homePlace, homeCommon, homeScore, homeShotsOnGoal),
            AwayTeam = Team(awayAbbreviation, awayPlace, awayCommon, awayScore, awayShotsOnGoal),
        };

    public static NhlClubScheduleResponse Schedule(params NhlScheduleGame[] games) =>
        new()
        {
            Games = [.. games],
        };

    public static NhlDailyScoreResponse Daily(params NhlScheduleGame[] games) =>
        new()
        {
            Games = [.. games],
        };

    public static NhlGameLandingResponse Landing(
        long id,
        string state,
        DateTimeOffset? startTimeUtc = null,
        NhlPeriodDescriptor? period = null,
        NhlClock? clock = null,
        NhlTeam? home = null,
        NhlTeam? away = null,
        string scheduleState = "OK") =>
        new()
        {
            Id = id,
            GameState = state,
            GameScheduleState = scheduleState,
            StartTimeUtc = startTimeUtc,
            PeriodDescriptor = period,
            Clock = clock,
            HomeTeam = home ?? Team("TOR", "Toronto", "Maple Leafs"),
            AwayTeam = away ?? Team("FLA", "Florida", "Panthers"),
        };

    public static GameSelection Resolve(NhlGameLandingResponse landing) =>
        GameSelection.Resolved(
            landing.Id,
            NhlGameStateMapper.Map(landing),
            landing: landing);
}
