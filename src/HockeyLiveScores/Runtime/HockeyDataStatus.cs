namespace HockeyLiveScores.Runtime;

/// <summary>
/// Freshness of the cached featured-game snapshot. This is deliberately separate from the game's own
/// state: <see cref="Stale"/> means the last verified snapshot is still displayed while the current
/// attempt to refresh it failed.
/// </summary>
public enum HockeyDataStatus
{
    Unconfigured = 0,
    Ok,
    Stale,
    Unavailable,
}
