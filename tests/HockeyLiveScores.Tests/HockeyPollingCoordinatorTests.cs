using HockeyLiveScores.Nhl;
using HockeyLiveScores.Nhl.Models;
using HockeyLiveScores.Runtime;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class HockeyPollingCoordinatorTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 5, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task UnconfiguredStart_DoesNotMakeAnyRequest()
    {
        await using var harness = new Harness();
        harness.Api.ScheduleHandler = (_, _) => throw new InvalidOperationException("must not request");
        harness.Api.LandingHandler = (_, _) => throw new InvalidOperationException("must not request");

        await harness.Coordinator.StartAsync(
            settings: null,
            cancellationToken: TestContext.Current.CancellationToken);

        await Task.Delay(100, TestContext.Current.CancellationToken);

        Assert.Equal(0, harness.Api.CallCount);
        Assert.Equal(HockeyDataStatus.Unconfigured, harness.Store.Current.Status);
        Assert.Equal(GameStatePresenter.UnconfiguredState, harness.Store.Current.StateId);
    }

    [Fact]
    public async Task ConfiguredStart_PollsImmediatelyAndThenAtTheLiveInterval()
    {
        await using var harness = new Harness();
        harness.RespondLive();

        await harness.Coordinator.StartAsync(
            Harness.Favorite(),
            cancellationToken: TestContext.Current.CancellationToken);

        await TestWait.UntilAsync(
            () => harness.Store.Current.Status == HockeyDataStatus.Ok,
            "initial live poll");

        var callsAfterInitialPoll = harness.Api.CallCount;
        Assert.Equal(2, callsAfterInitialPoll);
        Assert.Equal(GameStatePresenter.LiveState, harness.Store.Current.StateId);

        harness.Time.Advance(TimeSpan.FromSeconds(19));
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.Equal(callsAfterInitialPoll, harness.Api.CallCount);

        harness.Time.Advance(TimeSpan.FromSeconds(1));
        await TestWait.UntilAsync(
            () => harness.Api.CallCount >= callsAfterInitialPoll + 2,
            "second live poll at twenty seconds");
    }

    [Fact]
    public async Task ManualRefresh_JoinsAnInFlightScheduledRequestInsteadOfDuplicatingIt()
    {
        await using var harness = new Harness();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var scheduleCalls = 0;

        harness.Api.ScheduleHandler = async (_, cancellationToken) =>
        {
            Interlocked.Increment(ref scheduleCalls);
            await gate.Task.WaitAsync(cancellationToken);
            return Harness.LiveSchedule(Start.AddHours(-1));
        };
        harness.Api.LandingHandler = (gameId, _) => Task.FromResult(
            Harness.LiveLanding(gameId, Start.AddHours(-1)));

        await harness.Coordinator.StartAsync(
            Harness.Favorite(),
            cancellationToken: TestContext.Current.CancellationToken);

        await TestWait.UntilAsync(
            () => harness.Api.CallCount == 1,
            "scheduled request has started");

        var firstManual = harness.Coordinator.RefreshManuallyAsync(
            TestContext.Current.CancellationToken);
        var secondManual = harness.Coordinator.RefreshManuallyAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(1, harness.Api.CallCount);

        gate.SetResult();
        var manualResults = await Task.WhenAll(firstManual, secondManual)
            .WaitAsync(TestContext.Current.CancellationToken);

        await TestWait.UntilAsync(
            () => harness.Store.Current.Status == HockeyDataStatus.Ok,
            "joined flight completed");

        Assert.All(manualResults, result => Assert.Equal(HockeyRefreshOutcome.Success, result.Outcome));
        Assert.Equal(1, scheduleCalls);
        Assert.Equal(2, harness.Api.CallCount);
    }

    [Fact]
    public async Task ManualRefresh_WithinMinimumSpacing_IsServedFromTheCachedSnapshot()
    {
        await using var harness = new Harness();
        harness.RespondLive();

        await harness.Coordinator.StartAsync(
            Harness.Favorite(),
            cancellationToken: TestContext.Current.CancellationToken);
        await TestWait.UntilAsync(
            () => harness.Store.Current.Status == HockeyDataStatus.Ok,
            "initial live poll");
        await harness.Coordinator.StopAsync();

        var callsBeforeManual = harness.Api.CallCount;

        var skipped = await harness.Coordinator.RefreshManuallyAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(HockeyRefreshOutcome.Skipped, skipped.Outcome);
        Assert.False(skipped.Requested);
        Assert.True(skipped.Snapshot.HasGame);
        Assert.Equal(callsBeforeManual, harness.Api.CallCount);

        harness.Time.Advance(HockeyPollingPolicy.MinimumRequestSpacing);

        var refreshed = await harness.Coordinator.RefreshManuallyAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(HockeyRefreshOutcome.Success, refreshed.Outcome);
        Assert.True(refreshed.Requested);
        Assert.Equal(callsBeforeManual + 2, harness.Api.CallCount);
    }

    [Fact]
    public async Task IdlePause_StopsPollingAndActivityReturnWakesAndRefreshes()
    {
        await using var harness = new Harness();
        harness.RespondLive();

        await harness.Coordinator.StartAsync(
            Harness.Favorite(),
            cancellationToken: TestContext.Current.CancellationToken);
        await TestWait.UntilAsync(
            () => harness.Store.Current.Status == HockeyDataStatus.Ok,
            "initial live poll");

        harness.Activity.RecordStateRead(harness.Time.GetUtcNow());
        var callsWhileActive = harness.Api.CallCount;

        // More than the ten-minute idle timeout with no fast state-provider reads.
        harness.Time.Advance(ActivityTracker.IdleTimeout + TimeSpan.FromMinutes(1));
        await Task.Delay(200, TestContext.Current.CancellationToken);

        Assert.Equal(callsWhileActive, harness.Api.CallCount);
        Assert.True(harness.Activity.IsIdle(harness.Time.GetUtcNow()));

        // Returning activity: the first read after a heartbeat gap is not proof on its own, the next
        // read at the active cadence is, and must wake the loop.
        var firstRead = harness.Activity.RecordStateRead(harness.Time.GetUtcNow());
        harness.Time.Advance(TimeSpan.FromSeconds(2));
        var secondRead = harness.Activity.RecordStateRead(harness.Time.GetUtcNow());

        Assert.False(firstRead);
        Assert.True(secondRead);

        harness.Coordinator.NotifyActivity();

        await TestWait.UntilAsync(
            () => harness.Api.CallCount >= callsWhileActive + 2,
            "wake-up poll after activity returns");
        Assert.Equal(HockeyDataStatus.Ok, harness.Store.Current.Status);
    }

    [Fact]
    public async Task StopAsync_CancelsAnInFlightRequestAndTheLoopCanBeRestarted()
    {
        await using var harness = new Harness();
        harness.Api.ScheduleHandler = async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new InvalidOperationException("unreachable");
        };

        await harness.Coordinator.StartAsync(
            Harness.Favorite(),
            cancellationToken: TestContext.Current.CancellationToken);
        await TestWait.UntilAsync(
            () => harness.Api.CallCount == 1,
            "in-flight scheduled request");

        await harness.Coordinator.StopAsync()
            .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        harness.RespondLive();
        await harness.Coordinator.StartAsync(
            Harness.Favorite(),
            cancellationToken: TestContext.Current.CancellationToken);
        await TestWait.UntilAsync(
            () => harness.Store.Current.Status == HockeyDataStatus.Ok,
            "poll after restart");

        await harness.Coordinator.StopAsync()
            .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        await harness.Coordinator.StopAsync()
            .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task RepeatedFailures_FollowTheBackoffSequenceAndRecoverOnSuccess()
    {
        await using var harness = new Harness();
        harness.Api.ScheduleHandler = (_, _) => FailSchedule();
        harness.Api.LandingHandler = (_, _) => throw new InvalidOperationException("not reached");

        await harness.Coordinator.StartAsync(
            Harness.Favorite(),
            cancellationToken: TestContext.Current.CancellationToken);
        await TestWait.UntilAsync(
            () => harness.Store.Current.ConsecutiveFailures == 1,
            "first failure");
        await harness.Coordinator.StopAsync();

        var first = harness.Store.Current;
        Assert.Equal(HockeyDataStatus.Unavailable, first.Status);
        Assert.Null(first.Selection);
        Assert.Equal(TimeSpan.FromSeconds(30), first.RetryAfterUtc - first.LastAttemptUtc);

        // Still inside the first 30 second backoff.
        harness.Time.Advance(TimeSpan.FromSeconds(29));
        var skipped = await harness.Coordinator.RefreshManuallyAsync(
            TestContext.Current.CancellationToken);
        Assert.Equal(HockeyRefreshOutcome.Skipped, skipped.Outcome);

        var expectedBackoffs = new[]
        {
            TimeSpan.FromSeconds(60),
            TimeSpan.FromMinutes(2),
            TimeSpan.FromMinutes(5),
            TimeSpan.FromMinutes(15),
            TimeSpan.FromMinutes(15),
        };

        var failures = 2;
        foreach (var expectedBackoff in expectedBackoffs)
        {
            harness.Time.Advance(TimeSpan.FromSeconds(1));
            var result = await harness.Coordinator.RefreshManuallyAsync(
                TestContext.Current.CancellationToken);

            Assert.Equal(HockeyRefreshOutcome.Failed, result.Outcome);
            Assert.Equal(expectedBackoff, result.RetryAfter);
            Assert.Equal(failures, result.Snapshot.ConsecutiveFailures);
            failures++;

            harness.Time.Advance(expectedBackoff - TimeSpan.FromSeconds(1));
        }

        harness.RespondLive();
        harness.Time.Advance(TimeSpan.FromSeconds(1));

        var recovered = await harness.Coordinator.RefreshManuallyAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(HockeyRefreshOutcome.Success, recovered.Outcome);
        Assert.Equal(HockeyDataStatus.Ok, harness.Store.Current.Status);
        Assert.Equal(0, harness.Store.Current.ConsecutiveFailures);
    }

    [Fact]
    public async Task TransientFailure_RetainsTheLastGoodSnapshotAsStale()
    {
        await using var harness = new Harness();
        harness.RespondLive();

        await harness.Coordinator.StartAsync(
            Harness.Favorite(),
            cancellationToken: TestContext.Current.CancellationToken);
        await TestWait.UntilAsync(
            () => harness.Store.Current.Status == HockeyDataStatus.Ok,
            "initial live poll");
        await harness.Coordinator.StopAsync();

        var good = harness.Store.Current;
        var observedAt = good.ObservedAtUtc;
        var lastSuccess = good.LastSuccessUtc;

        harness.Api.ScheduleHandler = (_, _) => FailSchedule();
        harness.Time.Advance(HockeyPollingPolicy.MinimumRequestSpacing);

        var failed = await harness.Coordinator.RefreshManuallyAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(HockeyRefreshOutcome.Failed, failed.Outcome);
        var stale = harness.Store.Current;
        Assert.Equal(HockeyDataStatus.Stale, stale.Status);
        Assert.Same(good.Selection, stale.Selection);
        Assert.Equal(observedAt, stale.ObservedAtUtc);
        Assert.Equal(lastSuccess, stale.LastSuccessUtc);
        Assert.Equal(1, stale.ConsecutiveFailures);

        harness.RespondLive();
        harness.Time.Advance(HockeyPollingPolicy.GetBackoff(1));

        var recovered = await harness.Coordinator.RefreshManuallyAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(HockeyRefreshOutcome.Success, recovered.Outcome);
        Assert.Equal(HockeyDataStatus.Ok, harness.Store.Current.Status);
    }

    [Fact]
    public async Task RetryAfterHeader_OverridesTheShorterBackoff()
    {
        await using var harness = new Harness();
        var retryAfter = TimeSpan.FromMinutes(2);
        harness.Api.ScheduleHandler = (_, _) => Task.FromException<NhlClubScheduleResponse>(
            new NhlApiException(
                "rate limited",
                System.Net.HttpStatusCode.TooManyRequests,
                "club-schedule-season/TOR/now",
                retryAfter: retryAfter));

        await harness.Coordinator.StartAsync(
            Harness.Favorite(),
            cancellationToken: TestContext.Current.CancellationToken);
        await TestWait.UntilAsync(
            () => harness.Store.Current.ConsecutiveFailures == 1,
            "rate limited failure");
        await harness.Coordinator.StopAsync();

        var first = harness.Store.Current;
        Assert.Equal(retryAfter, first.RetryAfterUtc - first.LastAttemptUtc);

        // The configured 30 second backoff would allow a retry here; Retry-After must hold it back.
        harness.Time.Advance(TimeSpan.FromSeconds(30));
        var skipped = await harness.Coordinator.RefreshManuallyAsync(
            TestContext.Current.CancellationToken);
        Assert.Equal(HockeyRefreshOutcome.Skipped, skipped.Outcome);

        harness.Time.Advance(TimeSpan.FromSeconds(90));
        var second = await harness.Coordinator.RefreshManuallyAsync(
            TestContext.Current.CancellationToken);
        Assert.Equal(HockeyRefreshOutcome.Failed, second.Outcome);
        Assert.Equal(2, second.Snapshot.ConsecutiveFailures);
    }

    [Fact]
    public async Task PinnedGame_NeverSubstitutesAnotherGameAndUsesOnlyTheLandingEndpoint()
    {
        await using var harness = new Harness();
        harness.Api.LandingHandler = (_, _) => Task.FromResult(
            Harness.LiveLanding(2026020472, Start.AddHours(-1)));
        harness.Api.ScheduleHandler = (_, _) => throw new InvalidOperationException(
            "pinned mode must not request a schedule");

        await harness.Coordinator.StartAsync(
            Harness.Pinned(2026020471),
            cancellationToken: TestContext.Current.CancellationToken);
        await TestWait.UntilAsync(
            () => harness.Store.Current.ConsecutiveFailures == 1,
            "mismatched pinned landing");
        await harness.Coordinator.StopAsync();

        Assert.Contains(harness.Api.Calls, call => call == "landing:2026020471");
        Assert.DoesNotContain(harness.Api.Calls, call => call.StartsWith("schedule:", StringComparison.Ordinal));
        Assert.Equal(HockeyDataStatus.Unavailable, harness.Store.Current.Status);

        harness.Api.LandingHandler = (gameId, _) => Task.FromResult(
            Harness.LiveLanding(gameId, Start.AddHours(-1)));
        harness.Time.Advance(HockeyPollingPolicy.GetBackoff(1));

        var recovered = await harness.Coordinator.RefreshManuallyAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(HockeyRefreshOutcome.Success, recovered.Outcome);
        Assert.Equal(2026020471, harness.Store.Current.Selection?.GameId);
    }

    [Fact]
    public async Task FinalSnapshot_ExpiresAfterTheTwoHourWindow()
    {
        await using var harness = new Harness();
        RespondFinal(harness);

        await harness.Coordinator.StartAsync(
            Harness.Favorite(),
            cancellationToken: TestContext.Current.CancellationToken);
        await TestWait.UntilAsync(
            () => harness.Store.Current.StateId == GameStatePresenter.FinalState,
            "initial final poll");
        await harness.Coordinator.StopAsync();

        Assert.Equal(
            harness.Time.GetUtcNow(),
            harness.Store.Current.FinalFirstObservedUtc);

        harness.Time.Advance(TimeSpan.FromHours(2) + TimeSpan.FromMinutes(1));

        var expired = await harness.Coordinator.RefreshManuallyAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(HockeyRefreshOutcome.Success, expired.Outcome);
        Assert.Equal(HockeyDataStatus.Ok, harness.Store.Current.Status);
        Assert.Equal(GameStatePresenter.NoGameState, harness.Store.Current.StateId);
        Assert.Null(harness.Store.Current.Selection);
    }

    [Fact]
    public async Task FinalObservationAndConfigurationFingerprint_SurviveARestart()
    {
        var directory = CreateDataDirectory();
        try
        {
            await using (var first = new Harness(directory))
            {
                RespondFinal(first);
                await first.Coordinator.StartAsync(
                    Harness.Favorite(),
                    cancellationToken: TestContext.Current.CancellationToken);
                await TestWait.UntilAsync(
                    () => first.Store.Current.StateId == GameStatePresenter.FinalState,
                    "final before restart");
                await first.Coordinator.StopAsync();
            }

            using (var metadataStore = new HockeyMetadataStore(directory))
            {
                var metadata = metadataStore.Load();
                Assert.Equal("favorite:TOR", metadata.ConfigurationFingerprint);
                Assert.Equal(2026020471, metadata.FeaturedGameId);
                Assert.NotNull(metadata.FirstSeenFinalUtc);
                Assert.NotNull(metadata.LastSuccessfulRefreshUtc);
            }

            // Restarting one hour later must still show the same final game.
            var restartTime = Start.AddHours(1);
            await using (var second = new Harness(directory, restartTime))
            {
                RespondFinal(second, Start.AddHours(-3));
                await second.Coordinator.StartAsync(
                    Harness.Favorite(),
                    cancellationToken: TestContext.Current.CancellationToken);
                await TestWait.UntilAsync(
                    () => second.Store.Current.StateId == GameStatePresenter.FinalState,
                    "final after one-hour restart");
                await second.Coordinator.StopAsync();
            }

            // Restarting after the two-hour window must not resurrect the final game.
            var expiredTime = Start.AddHours(2).AddMinutes(1);
            await using (var third = new Harness(directory, expiredTime))
            {
                RespondFinal(third, Start.AddHours(-3));
                await third.Coordinator.StartAsync(
                    Harness.Favorite(),
                    cancellationToken: TestContext.Current.CancellationToken);
                await TestWait.UntilAsync(
                    () => third.Store.Current.Status == HockeyDataStatus.Ok,
                    "poll after the final window expired");
                await third.Coordinator.StopAsync();

                Assert.Equal(GameStatePresenter.NoGameState, third.Store.Current.StateId);
            }
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    private static Task<NhlClubScheduleResponse> FailSchedule() =>
        Task.FromException<NhlClubScheduleResponse>(
            new NhlApiException(
                "temporary failure",
                System.Net.HttpStatusCode.InternalServerError,
                "club-schedule-season/TOR/now"));

    private static void RespondFinal(Harness harness, DateTimeOffset? start = null)
    {
        var gameStart = start ?? Start.AddHours(-3);
        harness.Api.ScheduleHandler = (_, _) => Task.FromResult(
            SyntheticNhlModels.Schedule(
                SyntheticNhlModels.ScheduleGame(
                    2026020471,
                    "FINAL",
                    gameStart,
                    homeScore: 3,
                    awayScore: 2)));
        harness.Api.LandingHandler = (gameId, _) => Task.FromResult(
            SyntheticNhlModels.Landing(
                gameId,
                "FINAL",
                startTimeUtc: gameStart,
                period: SyntheticNhlModels.Period(3, "REG"),
                home: SyntheticNhlModels.Team("TOR", "Toronto", "Maple Leafs", score: 3),
                away: SyntheticNhlModels.Team("FLA", "Florida", "Panthers", score: 2)));
    }

    private static string CreateDataDirectory()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            "opencode",
            "hockey-coordinator-tests",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(directory);
        return directory;
    }

    private static void DeleteDirectory(string directory)
    {
        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
            // Best-effort cleanup.
        }
    }

    internal sealed class Harness : IAsyncDisposable
    {
        public Harness(string? dataDirectory = null, DateTimeOffset? start = null)
        {
            Time = new ManualTimeProvider(start ?? Start);
            Metadata = new HockeyMetadataStore(dataDirectory);
            Coordinator = new HockeyPollingCoordinator(
                Api,
                Store,
                Activity,
                Metadata,
                Time,
                NullLogger<HockeyPollingCoordinator>.Instance);
        }

        public ManualTimeProvider Time { get; }

        public ActivityTracker Activity { get; } = new();

        public HockeySnapshotStore Store { get; } = new();

        public ScriptedNhlApiClient Api { get; } = new();

        public HockeyMetadataStore Metadata { get; }

        public HockeyPollingCoordinator Coordinator { get; }

        public static HockeyNormalizedSettings Favorite(string team = "TOR") =>
            new(HockeySelectionMode.FavoriteTeam, team, null);

        public static HockeyNormalizedSettings Pinned(long gameId) =>
            new(HockeySelectionMode.PinnedGame, null, gameId);

        public void RespondLive()
        {
            Api.ScheduleHandler = (_, _) => Task.FromResult(LiveSchedule(Start.AddHours(-1)));
            Api.LandingHandler = (gameId, _) => Task.FromResult(
                LiveLanding(gameId, Start.AddHours(-1)));
        }

        public static NhlClubScheduleResponse LiveSchedule(DateTimeOffset start)
        {
            var game = SyntheticNhlModels.ScheduleGame(
                2026020471,
                "LIVE",
                start,
                homeScore: 2,
                awayScore: 1,
                homeShotsOnGoal: 20,
                awayShotsOnGoal: 15);

            return SyntheticNhlModels.Schedule(game);
        }

        public static NhlGameLandingResponse LiveLanding(long gameId, DateTimeOffset start) =>
            SyntheticNhlModels.Landing(
                gameId,
                "LIVE",
                startTimeUtc: start,
                period: SyntheticNhlModels.Period(2, "REG"),
                clock: SyntheticNhlModels.Clock(600, running: false),
                home: SyntheticNhlModels.Team("TOR", "Toronto", "Maple Leafs", score: 2, shotsOnGoal: 20),
                away: SyntheticNhlModels.Team("FLA", "Florida", "Panthers", score: 1, shotsOnGoal: 15));

        public async ValueTask DisposeAsync()
        {
            await Coordinator.StopAsync();
            Metadata.Dispose();
        }
    }
}
