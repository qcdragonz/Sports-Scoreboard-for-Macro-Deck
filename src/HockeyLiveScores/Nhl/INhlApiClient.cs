using HockeyLiveScores.Nhl.Models;

namespace HockeyLiveScores.Nhl;

/// <summary>
/// The two approved NHL data operations. The client has no polling loop and makes no request on its
/// own; callers decide when to call it.
/// </summary>
public interface INhlApiClient
{
    Task<NhlGameLandingResponse> GetGameLandingAsync(long gameId, CancellationToken cancellationToken = default);

    Task<NhlClubScheduleResponse> GetClubScheduleAsync(string teamAbbreviation, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads every game for one explicit local date. The date is always formatted explicitly; the
    /// plugin never uses the API's <c>now</c> shortcut.
    /// </summary>
    Task<NhlDailyScoreResponse> GetDailyScoresAsync(DateOnly requestedDate, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the play-by-play stream for one game. This is the only source used for the Game Center
    /// scoring timeline, goal assists and penalties.
    /// </summary>
    Task<NhlPlayByPlayResponse> GetPlayByPlayAsync(long gameId, CancellationToken cancellationToken = default);
}
