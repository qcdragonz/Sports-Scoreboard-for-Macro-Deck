using HockeyLiveScores.Nhl;
using HockeyLiveScores.Nhl.Models;
using Microsoft.Extensions.Logging;

namespace HockeyLiveScores.Runtime;

public enum HockeyPollingReason
{
    Scheduled = 0,
    Manual,
}

/// <summary>
/// Owns the single polling loop. All refreshes, scheduled or manual, go through one single-flight gate,
/// so a manual press can never run concurrently with a scheduled request or create a duplicate request.
/// The coordinator never reads variables and never touches a Macro Deck host API except through the
/// optional snapshot-published callback.
/// </summary>
public sealed partial class HockeyPollingCoordinator
{
    private static readonly TimeSpan FinalCandidateLookback = TimeSpan.FromHours(12);
    private static readonly TimeSpan MetadataWriteInterval = TimeSpan.FromMinutes(5);

    private readonly INhlApiClient _apiClient;
    private readonly HockeySnapshotStore _store;
    private readonly ActivityTracker _activity;
    private readonly HockeyMetadataStore _metadataStore;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<HockeyPollingCoordinator> _logger;

    private readonly object _flightGate = new();
    private readonly object _stateGate = new();
    private readonly object _metadataGate = new();

    private HockeyNormalizedSettings? _settings;
    private HockeyMetadata _metadata = HockeyMetadata.Empty;
    private CancellationTokenSource? _lifetime;
    private Task? _loopTask;
    private Task<HockeyRefreshResult>? _flight;
    private long _flightId;
    private DateTimeOffset _nextAllowedUtc = DateTimeOffset.MinValue;
    private DateTimeOffset _lastPersistUtc = DateTimeOffset.MinValue;
    private DateTimeOffset? _persistedSuccessUtc;
    private int _consecutiveFailures;
    private bool _metadataDirty;
    private TaskCompletionSource _wake = CreateWake();
    private Func<Task>? _onSnapshotPublished;

    public HockeyPollingCoordinator(
        INhlApiClient apiClient,
        HockeySnapshotStore store,
        ActivityTracker activity,
        HockeyMetadataStore metadataStore,
        TimeProvider timeProvider,
        ILogger<HockeyPollingCoordinator> logger)
    {
        _apiClient = apiClient ?? throw new ArgumentNullException(nameof(apiClient));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _activity = activity ?? throw new ArgumentNullException(nameof(activity));
        _metadataStore = metadataStore ?? throw new ArgumentNullException(nameof(metadataStore));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public HockeySnapshot Current => _store.Current;

    public async Task StartAsync(
        HockeyNormalizedSettings? settings,
        Func<Task>? onSnapshotPublished = null,
        CancellationToken cancellationToken = default)
    {
        await StopAsync().ConfigureAwait(false);

        Volatile.Write(ref _settings, settings);
        _onSnapshotPublished = onSnapshotPublished;
        _activity.Reset();

        LoadMetadataForSettings(settings);

        lock (_stateGate)
        {
            _consecutiveFailures = 0;
            _nextAllowedUtc = DateTimeOffset.MinValue;
        }

        _lastPersistUtc = DateTimeOffset.MinValue;

        if (settings is null)
        {
            Publish(HockeySnapshot.Unconfigured);
        }
        else
        {
            Publish(new HockeySnapshot
            {
                Status = HockeyDataStatus.Unavailable,
            });
        }

        if (_metadataDirty)
        {
            _metadataDirty = false;
            await _metadataStore.SaveAsync(_metadata, cancellationToken).ConfigureAwait(false);
            _persistedSuccessUtc = _metadata.LastSuccessfulRefreshUtc;
        }

        var lifetime = new CancellationTokenSource();
        _lifetime = lifetime;
        _loopTask = Task.Run(() => RunAsync(lifetime.Token), CancellationToken.None);
        NotifyActivity();
    }

    public async Task StopAsync()
    {
        var lifetime = Interlocked.Exchange(ref _lifetime, null);
        var loop = Interlocked.Exchange(ref _loopTask, null);

        if (lifetime is not null)
        {
            try
            {
                lifetime.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // Already disposed by a previous stop.
            }
        }

        if (loop is not null)
        {
            try
            {
                await loop.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Expected when the lifetime token stops the loop.
            }
            catch (Exception exception)
            {
                LogLoopStopped(exception);
            }
        }

        // Await the request the loop was waiting on before returning, so a subsequent StartAsync can
        // never join a flight that belongs to the previous lifetime. A manual refresh racing with
        // shutdown may have started a newer flight; only clear the one this stop observed.
        Task<HockeyRefreshResult>? flight;
        lock (_flightGate)
        {
            flight = _flight;
        }

        if (flight is not null)
        {
            try
            {
                await flight.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // The cancelled lifetime token aborts the in-flight request.
            }
            catch (Exception exception)
            {
                LogLoopStopped(exception);
            }
        }

        lock (_flightGate)
        {
            if (ReferenceEquals(_flight, flight))
            {
                _flight = null;
            }
        }

        lifetime?.Dispose();
    }

    /// <summary>
    /// Wakes the loop for explicit activity or a settings change. Never performs a request itself.
    /// </summary>
    public void NotifyActivity()
    {
        var previous = Interlocked.Exchange(ref _wake, CreateWake());
        previous.TrySetResult();
    }

    public Task<HockeyRefreshResult> RefreshManuallyAsync(CancellationToken cancellationToken)
    {
        _activity.RecordExternalActivity(_timeProvider.GetUtcNow());
        NotifyActivity();
        return RefreshAsync(HockeyPollingReason.Manual, cancellationToken);
    }

    public Task<HockeyRefreshResult> RefreshAsync(
        HockeyPollingReason reason,
        CancellationToken cancellationToken)
    {
        Task<HockeyRefreshResult> flight;

        lock (_flightGate)
        {
            if (_flight is null)
            {
                var flightId = ++_flightId;
                var lifetimeToken = _lifetime?.Token ?? CancellationToken.None;
                _flight = RunFlightAsync(reason, flightId, lifetimeToken);
            }

            flight = _flight;
        }

        return flight.WaitAsync(cancellationToken);
    }

    private async Task<HockeyRefreshResult> RunFlightAsync(
        HockeyPollingReason reason,
        long flightId,
        CancellationToken lifetimeToken)
    {
        // Yield so the caller observes the assigned _flight field before the finally block can run.
        await Task.Yield();

        try
        {
            return await PollOnceAsync(reason, lifetimeToken).ConfigureAwait(false);
        }
        finally
        {
            lock (_flightGate)
            {
                if (_flightId == flightId)
                {
                    _flight = null;
                }
            }
        }
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var wake = Volatile.Read(ref _wake);
            var settings = Volatile.Read(ref _settings);

            if (settings is null)
            {
                Publish(HockeySnapshot.Unconfigured);
                await WaitForWakeAsync(wake, cancellationToken).ConfigureAwait(false);
                continue;
            }

            var now = _timeProvider.GetUtcNow();
            if (!_activity.ShouldPoll(now))
            {
                LogPollingPaused(ActivityTracker.IdleTimeout);
                await WaitForWakeAsync(wake, cancellationToken).ConfigureAwait(false);
                continue;
            }

            HockeyRefreshResult result;
            try
            {
                result = await RefreshAsync(HockeyPollingReason.Scheduled, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                LogUnexpectedPollFailure(exception);
                result = await PublishUnexpectedFailureAsync(exception, cancellationToken)
                    .ConfigureAwait(false);
            }

            var delay = GetNextDelay(result, _timeProvider.GetUtcNow());
            await WaitForDelayOrWakeAsync(delay, cancellationToken).ConfigureAwait(false);
        }
    }

    private static Task WaitForWakeAsync(TaskCompletionSource wake, CancellationToken cancellationToken) =>
        wake.Task.WaitAsync(cancellationToken);

    private async Task WaitForDelayOrWakeAsync(TimeSpan delay, CancellationToken cancellationToken)
    {
        if (delay <= TimeSpan.Zero)
        {
            return;
        }

        var wake = Volatile.Read(ref _wake);
        using var delayCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var delayTask = Task.Delay(delay, _timeProvider, delayCancellation.Token);
        var completed = await Task.WhenAny(delayTask, wake.Task).ConfigureAwait(false);

        if (ReferenceEquals(completed, wake.Task))
        {
            delayCancellation.Cancel();
            return;
        }

        await delayTask.ConfigureAwait(false);
    }

    private TimeSpan GetNextDelay(HockeyRefreshResult result, DateTimeOffset now)
    {
        if (result.Outcome == HockeyRefreshOutcome.NotConfigured)
        {
            return HockeyPollingPolicy.TerminalInterval;
        }

        if (result.Outcome is HockeyRefreshOutcome.Failed or HockeyRefreshOutcome.Skipped
            || result.Snapshot.Status == HockeyDataStatus.Stale)
        {
            lock (_stateGate)
            {
                var remaining = _nextAllowedUtc - now;
                return remaining > TimeSpan.Zero ? remaining : HockeyPollingPolicy.MinimumRequestSpacing;
            }
        }

        return HockeyPollingPolicy.GetInterval(result.Snapshot, now);
    }

    private async Task<HockeyRefreshResult> PollOnceAsync(
        HockeyPollingReason reason,
        CancellationToken cancellationToken)
    {
        _ = reason;
        var startedAt = _timeProvider.GetUtcNow();

        lock (_stateGate)
        {
            if (startedAt < _nextAllowedUtc)
            {
                return HockeyRefreshResult.Skipped(_store.Current, _nextAllowedUtc - startedAt);
            }

            _nextAllowedUtc = startedAt + HockeyPollingPolicy.MinimumRequestSpacing;
        }

        var settings = Volatile.Read(ref _settings);
        if (settings is null)
        {
            Publish(HockeySnapshot.Unconfigured);
            return HockeyRefreshResult.NotConfigured();
        }

        try
        {
            var selection = await PollSelectionAsync(settings, cancellationToken).ConfigureAwait(false);

            if (selection.Status is GameSelectionStatus.InvalidRequest or GameSelectionStatus.Unavailable)
            {
                return await PublishFailureAsync(
                        startedAt,
                        new InvalidOperationException(selection.Message ?? "The NHL response could not be used."),
                        cancellationToken)
                    .ConfigureAwait(false);
            }

            var observedAt = _timeProvider.GetUtcNow();
            UpdateMetadata(settings, selection, observedAt);

            lock (_stateGate)
            {
                _consecutiveFailures = 0;
                _nextAllowedUtc = observedAt + HockeyPollingPolicy.MinimumRequestSpacing;
            }

            var snapshot = BuildSuccessSnapshot(selection, observedAt);
            Publish(snapshot);
            await PersistMetadataIfNeededAsync(settings, cancellationToken).ConfigureAwait(false);
            NotifySnapshotPublished();
            return HockeyRefreshResult.Success(snapshot);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return await PublishFailureAsync(startedAt, exception, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<GameSelection> PollSelectionAsync(
        HockeyNormalizedSettings settings,
        CancellationToken cancellationToken)
    {
        if (settings.Mode == HockeySelectionMode.PinnedGame)
        {
            var pinnedId = settings.PinnedGameId!.Value;
            var landing = await _apiClient.GetGameLandingAsync(pinnedId, cancellationToken)
                .ConfigureAwait(false);
            return GameResolver.ResolvePinned(pinnedId, landing);
        }

        var schedule = await _apiClient.GetClubScheduleAsync(settings.FavoriteTeam!, cancellationToken)
            .ConfigureAwait(false);

        var now = _timeProvider.GetUtcNow();
        var observation = PrepareFinalObservation(schedule, settings.FavoriteTeam!, now);
        if (observation is not null)
        {
            await PersistMetadataIfNeededAsync(settings, cancellationToken).ConfigureAwait(false);
        }

        var resolution = GameResolver.ResolveFavoriteTeam(
            schedule,
            settings.FavoriteTeam!,
            new GameResolutionContext
            {
                NowUtc = now,
                FinalObservation = observation,
            });

        if (resolution.Status != GameSelectionStatus.Resolved || resolution.GameId is not { } gameId)
        {
            return resolution;
        }

        var gameLanding = await _apiClient.GetGameLandingAsync(gameId, cancellationToken)
            .ConfigureAwait(false);

        if (gameLanding.Id is null || gameLanding.Id.Value != gameId)
        {
            return GameSelection.InvalidRequest(
                "The NHL landing response did not match the selected game.");
        }

        var landingState = NhlGameStateMapper.Map(gameLanding);
        var state = landingState == NhlGameState.Unknown
            && gameLanding.GameState is null
            && gameLanding.GameScheduleState is null
                ? resolution.State
                : landingState;

        return resolution with
        {
            Landing = gameLanding,
            State = state,
        };
    }

    private FinalObservation? PrepareFinalObservation(
        NhlClubScheduleResponse schedule,
        string teamAbbreviation,
        DateTimeOffset now)
    {
        if (_metadata.FeaturedGameId is { } existingId
            && _metadata.FirstSeenFinalUtc is { } existingObservedAt)
        {
            var existingGame = FindTeamGame(schedule, existingId, teamAbbreviation);
            if (existingGame is not null && NhlGameStateMapper.Map(existingGame).IsFinal())
            {
                return new FinalObservation(existingId, existingObservedAt);
            }
        }

        var candidate = (schedule.Games ?? [])
            .Where(game => game.Id is not null)
            .Where(game => IsTeamGame(game, teamAbbreviation))
            .Where(game => NhlGameStateMapper.Map(game).IsFinal())
            .Where(game => game.StartTimeUtc is null || game.StartTimeUtc >= now - FinalCandidateLookback)
            .OrderByDescending(game => game.StartTimeUtc ?? DateTimeOffset.MinValue)
            .FirstOrDefault();

        if (candidate?.Id is not { } candidateId)
        {
            return null;
        }

        if (_metadata.FeaturedGameId == candidateId
            && _metadata.FirstSeenFinalUtc is { } candidateObservedAt)
        {
            return new FinalObservation(candidateId, candidateObservedAt);
        }

        _metadata = _metadata with
        {
            FeaturedGameId = candidateId,
            FirstSeenFinalUtc = now,
        };
        _metadataDirty = true;
        return new FinalObservation(candidateId, now);
    }

    private void UpdateMetadata(
        HockeyNormalizedSettings settings,
        GameSelection selection,
        DateTimeOffset observedAt)
    {
        if (!string.Equals(_metadata.ConfigurationFingerprint, settings.Fingerprint, StringComparison.Ordinal))
        {
            _metadata = new HockeyMetadata
            {
                ConfigurationFingerprint = settings.Fingerprint,
            };
            _metadataDirty = true;
        }

        if (selection.Status == GameSelectionStatus.Resolved && selection.GameId is { } gameId)
        {
            if (selection.State.IsFinal())
            {
                if (_metadata.FeaturedGameId != gameId || _metadata.FirstSeenFinalUtc is null)
                {
                    _metadata = _metadata with
                    {
                        FeaturedGameId = gameId,
                        FirstSeenFinalUtc = observedAt,
                    };
                    _metadataDirty = true;
                }
            }
            else if (_metadata.FeaturedGameId != gameId)
            {
                _metadata = _metadata with
                {
                    FeaturedGameId = gameId,
                    FirstSeenFinalUtc = null,
                };
                _metadataDirty = true;
            }
        }

        // The in-memory timestamp tracks every success; the persisted copy is written no more often
        // than MetadataWriteInterval unless structural metadata (fingerprint, game id, final
        // observation) changed. This keeps live polling from rewriting the file every 20 seconds.
        if (_metadata.LastSuccessfulRefreshUtc != observedAt)
        {
            _metadata = _metadata with
            {
                LastSuccessfulRefreshUtc = observedAt,
            };
        }

        _metadata = _metadata with
        {
            ConfigurationFingerprint = settings.Fingerprint,
        };
    }

    private HockeySnapshot BuildSuccessSnapshot(GameSelection selection, DateTimeOffset observedAt)
    {
        var resolved = selection.Status == GameSelectionStatus.Resolved
            ? selection
            : null;

        var finalFirstObserved = resolved is not null
            && resolved.State.IsFinal()
            && resolved.GameId == _metadata.FeaturedGameId
                ? _metadata.FirstSeenFinalUtc
                : null;

        return new HockeySnapshot
        {
            Status = HockeyDataStatus.Ok,
            Selection = resolved,
            ObservedAtUtc = observedAt,
            LastSuccessUtc = observedAt,
            LastAttemptUtc = observedAt,
            FinalFirstObservedUtc = finalFirstObserved,
            RetryAfterUtc = null,
            ConsecutiveFailures = 0,
        };
    }

    private async Task<HockeyRefreshResult> PublishUnexpectedFailureAsync(
        Exception exception,
        CancellationToken cancellationToken)
    {
        var startedAt = _timeProvider.GetUtcNow();
        lock (_stateGate)
        {
            _nextAllowedUtc = startedAt + HockeyPollingPolicy.MinimumRequestSpacing;
        }

        return await PublishFailureAsync(startedAt, exception, cancellationToken).ConfigureAwait(false);
    }

    private Task<HockeyRefreshResult> PublishFailureAsync(
        DateTimeOffset startedAt,
        Exception exception,
        CancellationToken cancellationToken)
    {
        int failures;
        TimeSpan backoff;

        lock (_stateGate)
        {
            failures = ++_consecutiveFailures;
            backoff = HockeyPollingPolicy.GetBackoff(failures);

            if (exception is NhlApiException { RetryAfter: { } retryAfter } && retryAfter > backoff)
            {
                backoff = retryAfter;
            }

            _nextAllowedUtc = startedAt + backoff;
        }

        var previous = _store.Current;
        var hasPrevious = previous.LastSuccessUtc is not null
            && previous.Status is HockeyDataStatus.Ok or HockeyDataStatus.Stale;

        var snapshot = new HockeySnapshot
        {
            Status = hasPrevious ? HockeyDataStatus.Stale : HockeyDataStatus.Unavailable,
            Selection = hasPrevious ? previous.Selection : null,
            ObservedAtUtc = hasPrevious ? previous.ObservedAtUtc : null,
            LastSuccessUtc = hasPrevious ? previous.LastSuccessUtc : null,
            LastAttemptUtc = startedAt,
            FinalFirstObservedUtc = hasPrevious ? previous.FinalFirstObservedUtc : null,
            RetryAfterUtc = startedAt + backoff,
            ConsecutiveFailures = failures,
            ErrorMessage = exception.Message,
        };

        Publish(snapshot);
        NotifySnapshotPublished();
        LogRefreshFailed(exception, failures, backoff);
        _ = cancellationToken;
        return Task.FromResult(HockeyRefreshResult.Failed(snapshot, exception.Message, backoff));
    }

    private void LoadMetadataForSettings(HockeyNormalizedSettings? settings)
    {
        _metadata = _metadataStore.Load();
        _metadataDirty = false;
        _persistedSuccessUtc = _metadata.LastSuccessfulRefreshUtc;

        if (settings is null)
        {
            return;
        }

        if (!string.Equals(_metadata.ConfigurationFingerprint, settings.Fingerprint, StringComparison.Ordinal))
        {
            _metadata = new HockeyMetadata
            {
                ConfigurationFingerprint = settings.Fingerprint,
            };
            _metadataDirty = true;
            _persistedSuccessUtc = null;
        }
    }

    private async Task PersistMetadataIfNeededAsync(
        HockeyNormalizedSettings settings,
        CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var due = _metadataDirty
            || _lastPersistUtc == DateTimeOffset.MinValue
            || _persistedSuccessUtc is null
            || now - _lastPersistUtc >= MetadataWriteInterval;

        if (!due)
        {
            return;
        }

        lock (_metadataGate)
        {
            _metadata = _metadata with
            {
                ConfigurationFingerprint = settings.Fingerprint,
            };
        }

        await _metadataStore.SaveAsync(_metadata, cancellationToken).ConfigureAwait(false);
        _lastPersistUtc = now;
        _metadataDirty = false;
        _persistedSuccessUtc = _metadata.LastSuccessfulRefreshUtc;
    }

    private void NotifySnapshotPublished()
    {
        var callback = _onSnapshotPublished;
        if (callback is not null)
        {
            _ = NotifySnapshotPublishedAsync(callback);
        }
    }

    private static async Task NotifySnapshotPublishedAsync(Func<Task> callback)
    {
        try
        {
            await callback().ConfigureAwait(false);
        }
        catch (Exception)
        {
            // A host notification failure must not fail the poll or stop the loop.
        }
    }

    private void Publish(HockeySnapshot snapshot)
    {
        _store.Publish(snapshot);
    }

    private static TaskCompletionSource CreateWake() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private static bool IsTeamGame(NhlScheduleGame game, string teamAbbreviation) =>
        string.Equals(game.HomeTeam?.Abbreviation, teamAbbreviation, StringComparison.OrdinalIgnoreCase)
        || string.Equals(game.AwayTeam?.Abbreviation, teamAbbreviation, StringComparison.OrdinalIgnoreCase);

    private static NhlScheduleGame? FindTeamGame(
        NhlClubScheduleResponse schedule,
        long gameId,
        string teamAbbreviation) =>
        (schedule.Games ?? [])
            .FirstOrDefault(game => game.Id == gameId && IsTeamGame(game, teamAbbreviation));

    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Warning,
        Message = "The hockey polling loop stopped unexpectedly.")]
    private partial void LogLoopStopped(Exception exception);

    [LoggerMessage(
        EventId = 2,
        Level = LogLevel.Debug,
        Message = "Network polling paused after {IdleTimeout} without state-provider activity.")]
    private partial void LogPollingPaused(TimeSpan idleTimeout);

    [LoggerMessage(
        EventId = 3,
        Level = LogLevel.Warning,
        Message = "Unexpected failure while polling the NHL API.")]
    private partial void LogUnexpectedPollFailure(Exception exception);

    [LoggerMessage(
        EventId = 4,
        Level = LogLevel.Warning,
        Message = "NHL refresh failed; {FailureCount} consecutive failure(s), next attempt in {RetryAfter}.")]
    private partial void LogRefreshFailed(Exception exception, int failureCount, TimeSpan retryAfter);
}
