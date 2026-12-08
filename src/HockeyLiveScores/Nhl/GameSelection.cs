using HockeyLiveScores.Nhl.Models;

namespace HockeyLiveScores.Nhl;

/// <summary>
/// The outcome of a resolution attempt. A resolved selection can still carry
/// <see cref="NhlGameState.Unknown"/>: that is a verified response with an unrecognised state, not a
/// failure.
/// </summary>
public enum GameSelectionStatus
{
    None = 0,
    Resolved,
    InvalidRequest,
    Unavailable,
}

/// <summary>
/// A game selected for display, together with the response that produced the selection.
/// </summary>
public sealed record GameSelection
{
    public required GameSelectionStatus Status { get; init; }

    public long? GameId { get; init; }

    public NhlGameState State { get; init; } = NhlGameState.Unknown;

    public NhlScheduleGame? ScheduleGame { get; init; }

    public NhlGameLandingResponse? Landing { get; init; }

    public string? Message { get; init; }

    public static GameSelection None(string? message = null) =>
        new()
        {
            Status = GameSelectionStatus.None,
            Message = message,
        };

    public static GameSelection Resolved(
        long? gameId,
        NhlGameState state,
        NhlScheduleGame? scheduleGame = null,
        NhlGameLandingResponse? landing = null) =>
        new()
        {
            Status = GameSelectionStatus.Resolved,
            GameId = gameId,
            State = state,
            ScheduleGame = scheduleGame,
            Landing = landing,
        };

    public static GameSelection InvalidRequest(string message) =>
        new()
        {
            Status = GameSelectionStatus.InvalidRequest,
            Message = message,
        };

    public static GameSelection Unavailable(string message) =>
        new()
        {
            Status = GameSelectionStatus.Unavailable,
            Message = message,
        };
}
