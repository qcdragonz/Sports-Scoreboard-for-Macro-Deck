using HockeyLiveScores.Mlb.Models;

namespace HockeyLiveScores.Mlb;

public interface IMlbApiClient
{
    Task<MlbScheduleResponse> GetScheduleAsync(
        DateOnly requestedDate,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the live feed for one game. It is the only source used for MLB scoring plays, batters,
    /// pitchers, RBIs, innings and outs.
    /// </summary>
    Task<MlbFeedResponse> GetFeedLiveAsync(
        long gamePk,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the MLB Stats schedule for one team over a date range. It is the same public Stats API
    /// source as the daily schedule and is used only by the team-focused Sports Center view.
    /// </summary>
    Task<MlbScheduleResponse> GetTeamScheduleAsync(
        string teamAbbreviation,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken = default);
}
