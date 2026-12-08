using System.Globalization;
using HockeyLiveScores.Nhl.Models;

namespace HockeyLiveScores.Nhl;

/// <summary>
/// Turns a selected game into display-ready fields. The formatter is pure and does not fetch or cache
/// anything. Missing values remain null instead of being replaced with invented scores, clocks or
/// period labels.
/// </summary>
public static class ScoreFormatter
{
    public static FormattedGame Format(
        GameSelection selection,
        DateTimeOffset nowUtc,
        TimeZoneInfo? localTimeZone = null,
        DateTimeOffset? snapshotObservedAtUtc = null,
        CultureInfo? culture = null)
    {
        ArgumentNullException.ThrowIfNull(selection);

        if (selection.Status != GameSelectionStatus.Resolved)
        {
            return new FormattedGame
            {
                Status = selection.Status switch
                {
                    GameSelectionStatus.None => "No game",
                    GameSelectionStatus.InvalidRequest => "Invalid game",
                    GameSelectionStatus.Unavailable => "Unavailable",
                    _ => "Unknown",
                },
                Detail = selection.Message,
            };
        }

        var landing = selection.Landing;
        var schedule = selection.ScheduleGame;
        var home = landing?.HomeTeam ?? schedule?.HomeTeam;
        var away = landing?.AwayTeam ?? schedule?.AwayTeam;
        var periodDescriptor = landing?.PeriodDescriptor ?? schedule?.PeriodDescriptor;
        var state = selection.State;

        var homeScore = landing?.HomeTeam?.Score ?? schedule?.HomeTeam?.Score;
        var awayScore = landing?.AwayTeam?.Score ?? schedule?.AwayTeam?.Score;
        var homeShots = landing?.HomeTeam?.ShotsOnGoal ?? schedule?.HomeTeam?.ShotsOnGoal;
        var awayShots = landing?.AwayTeam?.ShotsOnGoal ?? schedule?.AwayTeam?.ShotsOnGoal;
        var homeAbbreviation = NormalizeAbbreviation(home?.Abbreviation);
        var awayAbbreviation = NormalizeAbbreviation(away?.Abbreviation);
        var startUtc = landing?.StartTimeUtc ?? schedule?.StartTimeUtc;
        var clock = landing?.Clock ?? schedule?.Clock;
        var timeZone = localTimeZone ?? TimeZoneInfo.Local;

        var formatted = new FormattedGame
        {
            Matchup = BuildMatchup(away, home),
            Scoreline = BuildScoreline(awayAbbreviation, awayScore, homeAbbreviation, homeScore),
            HomeScore = homeScore,
            AwayScore = awayScore,
            HomeShotsOnGoal = homeShots,
            AwayShotsOnGoal = awayShots,
            ShotsLine = BuildShotsLine(awayAbbreviation, awayShots, homeAbbreviation, homeShots),
            Period = FormatPeriod(periodDescriptor),
            ScheduledStartLocal = FormatLocalStart(startUtc, timeZone, culture ?? CultureInfo.InvariantCulture),
            Detail = selection.Message,
        };

        return state switch
        {
            NhlGameState.Scheduled or NhlGameState.PreGame => formatted with
            {
                Status = state == NhlGameState.PreGame ? "Pregame" : "Scheduled",
            },
            NhlGameState.Live or NhlGameState.Critical => FormatLive(
                formatted,
                clock,
                nowUtc,
                snapshotObservedAtUtc),
            NhlGameState.Final => formatted with
            {
                Status = FormatFinalStatus(periodDescriptor, schedule?.GameOutcome),
            },
            NhlGameState.Postponed => formatted with { Status = "Postponed" },
            NhlGameState.Canceled => formatted with { Status = "Canceled" },
            NhlGameState.Suspended => formatted with { Status = "Suspended" },
            _ => formatted with { Status = "Unknown" },
        };
    }

    private static FormattedGame FormatLive(
        FormattedGame formatted,
        NhlClock? clock,
        DateTimeOffset nowUtc,
        DateTimeOffset? snapshotObservedAtUtc)
    {
        if (clock?.InIntermission == true)
        {
            return formatted with
            {
                Status = "Intermission",
                IsIntermission = true,
                Clock = null,
            };
        }

        var interpolated = ClockInterpolator.InterpolateSecondsRemaining(
            clock?.SecondsRemaining,
            clock?.Running,
            snapshotObservedAtUtc,
            nowUtc);

        var clockText = interpolated is { } seconds
            ? ClockInterpolator.FormatClock(seconds)
            : clock?.TimeRemaining;

        return formatted with
        {
            Status = "Live",
            Clock = clockText,
        };
    }

    private static string? BuildMatchup(NhlTeam? away, NhlTeam? home)
    {
        var awayName = TeamName(away);
        var homeName = TeamName(home);

        return awayName is not null && homeName is not null
            ? $"{awayName} at {homeName}"
            : null;
    }

    private static string? TeamName(NhlTeam? team)
    {
        if (team is null)
        {
            return null;
        }

        var place = team.PlaceName?.Default?.Trim();
        var common = team.CommonName?.Default?.Trim();

        if (!string.IsNullOrEmpty(place) && !string.IsNullOrEmpty(common))
        {
            return $"{place} {common}";
        }

        if (!string.IsNullOrEmpty(common))
        {
            return common;
        }

        if (!string.IsNullOrEmpty(place))
        {
            return place;
        }

        return NormalizeAbbreviation(team.Abbreviation);
    }

    private static string? NormalizeAbbreviation(string? abbreviation) =>
        string.IsNullOrWhiteSpace(abbreviation)
            ? null
            : abbreviation.Trim().ToUpperInvariant();

    private static string? BuildScoreline(
        string? awayAbbreviation,
        int? awayScore,
        string? homeAbbreviation,
        int? homeScore)
    {
        if (awayAbbreviation is null
            || homeAbbreviation is null
            || awayScore is null
            || homeScore is null)
        {
            return null;
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{awayAbbreviation} {awayScore} - {homeScore} {homeAbbreviation}");
    }

    private static string? BuildShotsLine(
        string? awayAbbreviation,
        int? awayShots,
        string? homeAbbreviation,
        int? homeShots)
    {
        if (awayAbbreviation is null
            || homeAbbreviation is null
            || awayShots is null
            || homeShots is null)
        {
            return null;
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"Shots: {awayAbbreviation} {awayShots} - {homeShots} {homeAbbreviation}");
    }

    private static string? FormatPeriod(NhlPeriodDescriptor? descriptor)
    {
        if (descriptor is null)
        {
            return null;
        }

        var periodType = descriptor.PeriodType?.Trim().ToUpperInvariant();

        if (periodType == "OT")
        {
            return "OT";
        }

        if (periodType == "SO")
        {
            return "SO";
        }

        if (descriptor.Number is not (>= 1 and <= 3))
        {
            return null;
        }

        return descriptor.Number.Value switch
        {
            1 => "1st",
            2 => "2nd",
            3 => "3rd",
            _ => null,
        };
    }

    private static string FormatFinalStatus(
        NhlPeriodDescriptor? descriptor,
        NhlGameOutcome? outcome)
    {
        var descriptorType = descriptor?.PeriodType?.Trim().ToUpperInvariant();
        var outcomeType = outcome?.LastPeriodType?.Trim().ToUpperInvariant();

        if (descriptorType == "OT" || outcomeType == "OT")
        {
            return "Final (OT)";
        }

        if (descriptorType == "SO" || outcomeType == "SO")
        {
            return "Final (SO)";
        }

        return "Final";
    }

    private static string? FormatLocalStart(
        DateTimeOffset? startUtc,
        TimeZoneInfo timeZone,
        CultureInfo culture)
    {
        if (startUtc is null)
        {
            return null;
        }

        var local = TimeZoneInfo.ConvertTime(startUtc.Value, timeZone);

        // The invariant form is the stable Phase 2 representation used by logs and tests. A host locale
        // gets the user's short date/time layout plus the explicit UTC offset so the reading stays
        // unambiguous.
        return ReferenceEquals(culture, CultureInfo.InvariantCulture)
            ? local.ToString("yyyy-MM-dd HH:mm zzz", CultureInfo.InvariantCulture)
            : $"{local.ToString("g", culture)} {local.ToString("zzz", culture)}";
    }
}
