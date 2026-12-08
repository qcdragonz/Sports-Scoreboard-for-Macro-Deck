using HockeyLiveScores.Soccer.Models;

namespace HockeyLiveScores.Soccer;

public interface ISoccerApiClient
{
    Task<IReadOnlyList<SoccerLeagueDto>> GetAvailableLeaguesAsync(
        int season,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SoccerTeamDto>> GetAvailableTeamsAsync(
        string leagueShortcut,
        int season,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SoccerMatchDto>> GetMatchesAsync(
        string leagueShortcut,
        int season,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SoccerMatchDto>> GetMatchesAsync(
        string leagueShortcut,
        int season,
        int groupOrderId,
        CancellationToken cancellationToken = default);

    Task<SoccerMatchDto?> GetMatchAsync(
        long matchId,
        CancellationToken cancellationToken = default);

    Task<string?> GetLastChangeAsync(
        string leagueShortcut,
        int season,
        int groupOrderId,
        CancellationToken cancellationToken = default);
}
