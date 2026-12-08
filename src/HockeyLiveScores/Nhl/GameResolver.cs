using HockeyLiveScores.Nhl.Models;

namespace HockeyLiveScores.Nhl;

/// <summary>
/// Pure game selection. It never performs HTTP; callers supply a schedule or landing response and the
/// current time. Pinned-game resolution never substitutes a different game: an invalid id, a missing
/// response, or a mismatched response is reported as a failure.
/// </summary>
public static class GameResolver
{
    /// <summary>
    /// How far in the past a non-final game is still considered current. This keeps a just-finished or
    /// just-postponed game visible while the API catches up, without hiding a genuinely upcoming game.
    /// </summary>
    private static readonly TimeSpan CurrentGameLookback = TimeSpan.FromHours(24);

    public static GameSelection ResolveFavoriteTeam(
        NhlClubScheduleResponse schedule,
        string teamAbbreviation,
        GameResolutionContext context)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentNullException.ThrowIfNull(context);

        if (context.FinalDisplayWindow < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(context),
                "The final display window cannot be negative.");
        }

        if (!NhlIdentifiers.TryNormalizeTeamAbbreviation(teamAbbreviation, out var normalized))
        {
            return GameSelection.InvalidRequest(
                $"'{teamAbbreviation}' is not a current NHL team abbreviation.");
        }

        var teamGames = (schedule.Games ?? [])
            .Where(game => IsTeamGame(game, normalized))
            .OrderBy(game => game.StartTimeUtc ?? DateTimeOffset.MaxValue)
            .ToList();

        if (teamGames.Count == 0)
        {
            return GameSelection.None("The schedule contains no games for the selected team.");
        }

        var liveGame = teamGames.FirstOrDefault(game => NhlGameStateMapper.Map(game).IsLive());
        if (liveGame is not null)
        {
            return GameSelection.Resolved(liveGame.Id, NhlGameStateMapper.Map(liveGame), liveGame);
        }

        if (context.FinalObservation is { } observation)
        {
            var finalGame = teamGames.FirstOrDefault(game =>
                game.Id == observation.GameId && NhlGameStateMapper.Map(game).IsFinal());

            if (finalGame is not null
                && context.NowUtc - observation.FirstObservedFinalAtUtc <= context.FinalDisplayWindow)
            {
                return GameSelection.Resolved(finalGame.Id, NhlGameState.Final, finalGame);
            }
        }

        // Pick the earliest current-or-upcoming game, excluding finals that are not in their display
        // window. Postponed, canceled, suspended and unknown games are returned as such rather than
        // being skipped in favour of a later game.
        var candidate = teamGames
            .Where(game => game.StartTimeUtc is null || game.StartTimeUtc >= context.NowUtc - CurrentGameLookback)
            .Where(game => NhlGameStateMapper.Map(game) is
                NhlGameState.Scheduled or
                NhlGameState.PreGame or
                NhlGameState.Postponed or
                NhlGameState.Canceled or
                NhlGameState.Suspended or
                NhlGameState.Unknown)
            .OrderBy(game => game.StartTimeUtc ?? DateTimeOffset.MaxValue)
            .FirstOrDefault();

        if (candidate is not null)
        {
            return GameSelection.Resolved(candidate.Id, NhlGameStateMapper.Map(candidate), candidate);
        }

        return GameSelection.None("No current or upcoming game was found for the selected team.");
    }

    public static GameSelection ResolvePinned(long pinnedGameId, NhlGameLandingResponse? landing)
    {
        if (!NhlIdentifiers.IsValidGameId(pinnedGameId))
        {
            return GameSelection.InvalidRequest("The pinned game id must be a ten-digit NHL game id.");
        }

        if (landing is null)
        {
            return GameSelection.Unavailable("The pinned game could not be retrieved.");
        }

        if (landing.Id is null || landing.Id.Value != pinnedGameId)
        {
            return GameSelection.InvalidRequest(
                "The retrieved game does not match the pinned game id.");
        }

        return GameSelection.Resolved(
            pinnedGameId,
            NhlGameStateMapper.Map(landing),
            landing: landing);
    }

    private static bool IsTeamGame(NhlScheduleGame game, string teamAbbreviation) =>
        string.Equals(game.HomeTeam?.Abbreviation, teamAbbreviation, StringComparison.OrdinalIgnoreCase)
        || string.Equals(game.AwayTeam?.Abbreviation, teamAbbreviation, StringComparison.OrdinalIgnoreCase);
}
