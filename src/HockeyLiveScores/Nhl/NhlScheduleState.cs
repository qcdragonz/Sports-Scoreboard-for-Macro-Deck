namespace HockeyLiveScores.Nhl;

/// <summary>
/// The schedule-level states handled by v1. Only exact, known codes are mapped; everything else stays
/// unknown so an unrecognised value is never silently treated as a normal, postponed or canceled game.
/// </summary>
public enum NhlScheduleState
{
    Unknown = 0,
    Ok,
    Postponed,
    Canceled,
    Suspended,
}
