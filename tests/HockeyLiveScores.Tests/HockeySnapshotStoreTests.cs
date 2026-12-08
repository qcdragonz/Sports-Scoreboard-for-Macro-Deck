using HockeyLiveScores.Nhl;
using HockeyLiveScores.Runtime;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class HockeySnapshotStoreTests
{
    [Fact]
    public void NewStore_StartsUnconfigured()
    {
        var store = new HockeySnapshotStore();

        Assert.Same(HockeySnapshot.Unconfigured, store.Current);
        Assert.Equal(GameStatePresenter.UnconfiguredState, store.Current.StateId);
    }

    [Fact]
    public void Publish_ReturnsPreviousAndExposesNewSnapshot()
    {
        var store = new HockeySnapshotStore();
        var first = Snapshot(HockeyDataStatus.Ok, 1);
        var second = Snapshot(HockeyDataStatus.Stale, 2);

        var previous = store.Publish(first);
        Assert.Same(HockeySnapshot.Unconfigured, previous);
        Assert.Same(first, store.Current);

        previous = store.Publish(second);
        Assert.Same(first, previous);
        Assert.Same(second, store.Current);
    }

    [Fact]
    public void Publish_RejectsNull()
    {
        var store = new HockeySnapshotStore();

        Assert.Throws<ArgumentNullException>(() => store.Publish(null!));
    }

    [Fact]
    public async Task ConcurrentReadersAndWriters_AlwaysSeeACompleteSnapshot()
    {
        var store = new HockeySnapshotStore();
        const int writerCount = 4;
        const int writesPerWriter = 2000;
        var failures = 0;
        store.Publish(Snapshot(HockeyDataStatus.Ok, 0));

        using var start = new ManualResetEventSlim(false);

        var writers = Enumerable.Range(0, writerCount)
            .Select(writer => Task.Run(() =>
            {
                start.Wait();
                for (var i = 0; i < writesPerWriter; i++)
                {
                    store.Publish(Snapshot(HockeyDataStatus.Ok, (writer * writesPerWriter) + i));
                }
            }))
            .ToList();

        var readers = Enumerable.Range(0, 4)
            .Select(_ => Task.Run(() =>
            {
                start.Wait();
                for (var i = 0; i < writesPerWriter; i++)
                {
                    var snapshot = store.Current;
                    if (snapshot is null || snapshot.ObservedAtUtc is null)
                    {
                        Interlocked.Increment(ref failures);
                    }
                }
            }))
            .ToList();

        start.Set();
        await Task.WhenAll(writers.Concat(readers)).WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(0, failures);
        Assert.NotNull(store.Current.ObservedAtUtc);
    }

    private static HockeySnapshot Snapshot(HockeyDataStatus status, int tick) => new()
    {
        Status = status,
        ObservedAtUtc = new DateTimeOffset(2026, 12, 5, 20, 0, 0, TimeSpan.Zero).AddSeconds(tick),
        LastSuccessUtc = new DateTimeOffset(2026, 12, 5, 20, 0, 0, TimeSpan.Zero).AddSeconds(tick),
        Selection = GameSelection.Resolved(
            2026020471,
            NhlGameState.Live,
            landing: SyntheticNhlModels.Landing(2026020471, "LIVE")),
    };
}
