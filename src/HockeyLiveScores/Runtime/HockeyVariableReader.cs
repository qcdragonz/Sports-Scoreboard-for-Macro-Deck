using System.Globalization;
using HockeyLiveScores.Nhl;
using MacroDeck.Sdk.Variables;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// Produces cached variable readings. Missing values stay unavailable instead of becoming zero or an
/// empty string; only <c>hockey_state</c> and <c>hockey_data_status</c> have a value without a game.
/// </summary>
public static class HockeyVariableReader
{
    public static VariableReading Read(
        string localId,
        HockeySnapshot snapshot,
        DateTimeOffset nowUtc,
        TimeZoneInfo localTimeZone,
        CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(localTimeZone);
        ArgumentNullException.ThrowIfNull(culture);

        if (string.Equals(localId, HockeyVariableCatalog.StateId, StringComparison.Ordinal))
        {
            return VariableReading.Of(GameStatePresenter.GetStateId(snapshot));
        }

        if (string.Equals(localId, HockeyVariableCatalog.DataStatusId, StringComparison.Ordinal))
        {
            return VariableReading.Of(DataStatusText(snapshot.Status));
        }

        if (snapshot.Selection is not { Status: GameSelectionStatus.Resolved } selection)
        {
            return VariableReading.Unavailable;
        }

        var formatted = ScoreFormatter.Format(
            selection,
            nowUtc,
            localTimeZone,
            snapshot.ObservedAtUtc,
            culture);

        var awayTeam = selection.Landing?.AwayTeam ?? selection.ScheduleGame?.AwayTeam;
        var homeTeam = selection.Landing?.HomeTeam ?? selection.ScheduleGame?.HomeTeam;

        return localId switch
        {
            HockeyVariableCatalog.GameStatusId => Text(formatted.Status),
            HockeyVariableCatalog.StatusLineId => Text(StatusLine(formatted)),
            HockeyVariableCatalog.MatchupId => Text(formatted.Matchup),
            HockeyVariableCatalog.AwayTeamId => Text(awayTeam?.Abbreviation),
            HockeyVariableCatalog.HomeTeamId => Text(homeTeam?.Abbreviation),
            HockeyVariableCatalog.AwayScoreId => Number(formatted.AwayScore),
            HockeyVariableCatalog.HomeScoreId => Number(formatted.HomeScore),
            HockeyVariableCatalog.AwayShotsId => Number(formatted.AwayShotsOnGoal),
            HockeyVariableCatalog.HomeShotsId => Number(formatted.HomeShotsOnGoal),
            HockeyVariableCatalog.PeriodId => Text(formatted.Period),
            HockeyVariableCatalog.ClockId => Text(formatted.Clock),
            HockeyVariableCatalog.StartTimeId => Text(formatted.ScheduledStartLocal),
            HockeyVariableCatalog.ScorelineId => Text(formatted.Scoreline),
            HockeyVariableCatalog.ShotsId => Text(formatted.ShotsLine),
            HockeyVariableCatalog.IsLiveId => Boolean(
                selection.State.IsLive() || formatted.Status == "Intermission"),
            HockeyVariableCatalog.IsIntermissionId => Boolean(formatted.IsIntermission),
            HockeyVariableCatalog.GameIdId => Text(
                selection.GameId?.ToString(CultureInfo.InvariantCulture)),
            HockeyVariableCatalog.DetailId => Text(formatted.Detail ?? snapshot.ErrorMessage),
            _ => VariableReading.Unavailable,
        };
    }

    private static string DataStatusText(HockeyDataStatus status) => status switch
    {
        HockeyDataStatus.Ok => "ok",
        HockeyDataStatus.Stale => "stale",
        HockeyDataStatus.Unavailable => "unavailable",
        _ => "unconfigured",
    };

    private static string? StatusLine(FormattedGame formatted)
    {
        if (!string.Equals(formatted.Status, "Live", StringComparison.Ordinal))
        {
            return formatted.Status;
        }

        var detail = string.Join(
            ' ',
            new[] { formatted.Period, formatted.Clock }
                .Where(part => !string.IsNullOrWhiteSpace(part)));

        return detail.Length == 0 ? formatted.Status : $"Live {detail}";
    }

    private static VariableReading Text(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? VariableReading.Unavailable
            : VariableReading.Of(value);

    private static VariableReading Number(int? value) =>
        value is null ? VariableReading.Unavailable : VariableReading.Of(value.Value);

    private static VariableReading Boolean(bool? value) =>
        value is null ? VariableReading.Unavailable : VariableReading.Of(value.Value);
}
