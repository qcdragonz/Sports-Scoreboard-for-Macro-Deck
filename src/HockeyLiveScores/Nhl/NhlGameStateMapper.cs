using HockeyLiveScores.Nhl.Models;

namespace HockeyLiveScores.Nhl;

/// <summary>
/// Maps the NHL's string game and schedule states onto the small v1 state model.
/// </summary>
public static class NhlGameStateMapper
{
    /// <summary>
    /// Maps an exact <c>gameState</c> code. Unknown values stay unknown.
    /// </summary>
    public static NhlGameState MapGameState(string? gameState) =>
        gameState?.Trim().ToUpperInvariant() switch
        {
            "FUT" => NhlGameState.Scheduled,
            "PRE" => NhlGameState.PreGame,
            "LIVE" => NhlGameState.Live,
            "CRIT" => NhlGameState.Critical,
            "FINAL" => NhlGameState.Final,
            "OFF" => NhlGameState.Final,
            "PPD" => NhlGameState.Postponed,
            "CANC" => NhlGameState.Canceled,
            "SUSP" => NhlGameState.Suspended,
            _ => NhlGameState.Unknown,
        };

    /// <summary>
    /// Maps an exact <c>gameScheduleState</c> code. Unknown values stay unknown.
    /// </summary>
    public static NhlScheduleState MapScheduleState(string? scheduleState) =>
        scheduleState?.Trim().ToUpperInvariant() switch
        {
            "OK" => NhlScheduleState.Ok,
            "PPD" => NhlScheduleState.Postponed,
            "CANC" => NhlScheduleState.Canceled,
            "SUSP" => NhlScheduleState.Suspended,
            _ => NhlScheduleState.Unknown,
        };

    /// <summary>
    /// Maps a schedule game. The game state wins; the schedule state is only used when the game state
    /// is unknown, so an unknown value is never guessed into a normal game.
    /// </summary>
    public static NhlGameState Map(NhlScheduleGame game)
    {
        ArgumentNullException.ThrowIfNull(game);

        var gameState = MapGameState(game.GameState);
        if (gameState != NhlGameState.Unknown)
        {
            return gameState;
        }

        return MapScheduleState(game.GameScheduleState) switch
        {
            NhlScheduleState.Postponed => NhlGameState.Postponed,
            NhlScheduleState.Canceled => NhlGameState.Canceled,
            NhlScheduleState.Suspended => NhlGameState.Suspended,
            _ => NhlGameState.Unknown,
        };
    }

    /// <summary>
    /// Maps a landing response using the same precedence as <see cref="Map(NhlScheduleGame)"/>.
    /// </summary>
    public static NhlGameState Map(NhlGameLandingResponse landing)
    {
        ArgumentNullException.ThrowIfNull(landing);

        var gameState = MapGameState(landing.GameState);
        if (gameState != NhlGameState.Unknown)
        {
            return gameState;
        }

        return MapScheduleState(landing.GameScheduleState) switch
        {
            NhlScheduleState.Postponed => NhlGameState.Postponed,
            NhlScheduleState.Canceled => NhlGameState.Canceled,
            NhlScheduleState.Suspended => NhlGameState.Suspended,
            _ => NhlGameState.Unknown,
        };
    }
}
