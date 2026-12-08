namespace HockeyLiveScores.Nhl;

/// <summary>
/// The NHL game states handled by v1.
/// </summary>
/// <remarks>
/// <c>LIVE</c> and <c>CRIT</c> were observed in the current-season schedule responses; <c>CRIT</c> is a
/// live game in the final minutes of regulation. <c>FUT</c>, <c>FINAL</c> and <c>OFF</c> were also
/// observed. <c>PRE</c>, <c>PPD</c>, <c>CANC</c> and <c>SUSP</c> are matched exactly from the published
/// NHL code list but were not present in the Phase 2 sample. Anything else is <see cref="Unknown"/>.
/// </remarks>
public enum NhlGameState
{
    Unknown = 0,
    Scheduled,
    PreGame,
    Live,
    Critical,
    Final,
    Postponed,
    Canceled,
    Suspended,
}

/// <summary>
/// State helpers shared by the resolver and the formatter.
/// </summary>
public static class NhlGameStateExtensions
{
    public static bool IsLive(this NhlGameState state) =>
        state is NhlGameState.Live or NhlGameState.Critical;

    public static bool IsFinal(this NhlGameState state) =>
        state is NhlGameState.Final;

    public static bool IsScheduled(this NhlGameState state) =>
        state is NhlGameState.Scheduled or NhlGameState.PreGame;
}
