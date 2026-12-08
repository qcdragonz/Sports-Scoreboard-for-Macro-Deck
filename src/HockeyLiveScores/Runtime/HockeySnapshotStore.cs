namespace HockeyLiveScores.Runtime;

/// <summary>
/// Holds the latest immutable snapshot in a single reference. Readers use a volatile read and never
/// take a lock; the polling coordinator publishes whole snapshots with an atomic exchange.
/// </summary>
public sealed class HockeySnapshotStore
{
    private HockeySnapshot _current = HockeySnapshot.Unconfigured;

    public HockeySnapshot Current => Volatile.Read(ref _current);

    public HockeySnapshot Publish(HockeySnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return Interlocked.Exchange(ref _current, snapshot);
    }
}
