using HockeyLiveScores.Nba.Models;

namespace HockeyLiveScores.Nba;

public interface INbaApiClient
{
    Task<NbaScoreboardResponse> GetScoreboardAsync(
        DateOnly requestedDate,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads ESPN's summary for one event. It is the only source used for NBA scoring plays, assists
    /// and player box-score totals; the endpoint remains undocumented and unsupported.
    /// </summary>
    Task<NbaSummaryResponse> GetSummaryAsync(
        string eventId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads ESPN's team schedule for one season. This is the same undocumented ESPN source as the
    /// scoreboard; it is used only by the team-focused Sports Center view.
    /// </summary>
    Task<NbaScoreboardResponse> GetTeamScheduleAsync(
        string teamAbbreviation,
        int season,
        CancellationToken cancellationToken = default);
}
