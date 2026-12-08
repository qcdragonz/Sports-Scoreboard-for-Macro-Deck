using MacroDeck.Ui.Runtime;
using Microsoft.Extensions.Logging;

namespace HockeyLiveScores.Sports;

/// <summary>
/// Owns one lazily started detail poller per open game. The first lease starts the poller; disposing
/// the last lease cancels it. A failed refresh keeps the last confirmed timeline and marks it stale.
/// </summary>
public sealed partial class GameCenterPoller : IDisposable
{
    private readonly Func<string, CancellationToken, Task<GameCenterSnapshot>> _fetch;
    private readonly Func<GameCenterSnapshot, TimeSpan?> _interval;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger _logger;
    private readonly object _gate = new();
    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    private bool _disposed;

    public GameCenterPoller(
        Func<string, CancellationToken, Task<GameCenterSnapshot>> fetch,
        Func<GameCenterSnapshot, TimeSpan?> interval,
        TimeProvider timeProvider,
        ILogger logger)
    {
        _fetch = fetch ?? throw new ArgumentNullException(nameof(fetch));
        _interval = interval ?? throw new ArgumentNullException(nameof(interval));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public UiState<GameCenterSnapshot> StateForGame(string gameKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameKey);

        lock (_gate)
        {
            return GetOrCreateLocked(gameKey).State;
        }
    }

    public IDisposable AcquireGame(string gameKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameKey);

        Entry entry;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            entry = GetOrCreateLocked(gameKey);
            entry.Leases++;
            if (entry.Leases == 1)
            {
                entry.Start(this);
            }
        }

        return new Lease(this, gameKey, entry);
    }

    public void Dispose()
    {
        List<Entry> entries;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            entries = _entries.Values.ToList();
            _entries.Clear();
        }

        foreach (var entry in entries)
        {
            entry.Stop();
        }
    }

    /// <summary>
    /// Merge one provider response. Events are deduplicated by provider id, ordered chronologically,
    /// and only events that were absent from the previous live snapshot are marked as new.
    /// </summary>
    internal static GameCenterSnapshot Merge(
        GameCenterSnapshot previous,
        GameCenterSnapshot incoming,
        DateTimeOffset observedAtUtc)
    {
        var previousIds = previous.Events
            .Select(item => item.EventId)
            .ToHashSet(StringComparer.Ordinal);
        var previousConfirmed = previous.Status is GameCenterStatus.Ok or GameCenterStatus.Stale;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var events = new List<GameCenterEvent>(incoming.Events.Count);

        foreach (var item in incoming.Events
                     .OrderBy(item => item.Order)
                     .ThenBy(item => item.EventId, StringComparer.Ordinal))
        {
            if (!seen.Add(item.EventId))
            {
                continue;
            }

            events.Add(item with
            {
                IsNew = previousConfirmed
                    && incoming.IsLive
                    && !previousIds.Contains(item.EventId),
            });
        }

        if (events.Count == 0 && previous.Events.Count > 0)
        {
            events = previous.Events.ToList();
        }

        var newest = events.LastOrDefault(item => item.IsScoring) ?? events.LastOrDefault();

        return incoming with
        {
            Status = GameCenterStatus.Ok,
            ErrorMessage = null,
            ObservedAtUtc = observedAtUtc,
            Events = events,
            NewestEventId = newest?.EventId,
        };
    }

    private Entry GetOrCreateLocked(string gameKey)
    {
        if (_entries.TryGetValue(gameKey, out var existing))
        {
            return existing;
        }

        var initial = new GameCenterSnapshot
        {
            GameKey = gameKey,
            SportId = string.Empty,
            Status = GameCenterStatus.Loading,
        };

        var entry = new Entry(gameKey, new UiState<GameCenterSnapshot>(initial));
        _entries[gameKey] = entry;
        return entry;
    }

    private void Release(string gameKey, Entry entry)
    {
        lock (_gate)
        {
            if (entry.Leases > 0)
            {
                entry.Leases--;
            }

            if (entry.Leases == 0 && _entries.TryGetValue(gameKey, out var current)
                && ReferenceEquals(current, entry))
            {
                _entries.Remove(gameKey);
                entry.Stop();
            }
        }
    }

    private const int FetchTimeoutSeconds = 30;

    private async Task RunAsync(Entry entry, CancellationToken cancellationToken)
    {
        var backoff = TimeSpan.FromSeconds(5);

        while (!cancellationToken.IsCancellationRequested)
        {
            GameCenterSnapshot? incoming = null;
            try
            {
                // A provider that stops responding must never leave the Game Center in its initial
                // Loading state forever. The linked source lets a timed-out fetch be abandoned while
                // the state moves to an honest Unavailable/Stale value and the next attempt starts.
                using var fetchCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                var timeout = Task.Delay(
                    TimeSpan.FromSeconds(FetchTimeoutSeconds),
                    _timeProvider,
                    cancellationToken);
                var fetch = _fetch(entry.Key, fetchCancellation.Token);
                if (await Task.WhenAny(fetch, timeout).ConfigureAwait(false) != fetch)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        break;
                    }

                    fetchCancellation.Cancel();
                    ObserveAbandoned(fetch);
                    throw new TimeoutException(
                        $"Game Center detail fetch did not complete within {FetchTimeoutSeconds} seconds.");
                }

                incoming = await fetch.ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                LogFetchFailed(_logger, entry.Key, exception.Message);
                var previous = entry.State.Value;
                entry.State.Value = previous with
                {
                    Status = previous.Status == GameCenterStatus.Loading
                        ? GameCenterStatus.Unavailable
                        : GameCenterStatus.Stale,
                    ErrorMessage = exception.Message,
                };
            }

            if (incoming is not null)
            {
                var merged = Merge(entry.State.Value, incoming, _timeProvider.GetUtcNow());
                entry.State.Value = merged;
                backoff = TimeSpan.FromSeconds(5);

                var interval = _interval(merged);
                if (interval is null)
                {
                    return;
                }

                try
                {
                    await Task.Delay(interval.Value, _timeProvider, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                continue;
            }

            try
            {
                await Task.Delay(backoff, _timeProvider, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            backoff = TimeSpan.FromSeconds(Math.Min(60, backoff.TotalSeconds * 2));
        }
    }

    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Debug,
        Message = "Game Center detail fetch failed for {GameKey}: {Message}")]
    private static partial void LogFetchFailed(ILogger logger, string gameKey, string message);

    private static void ObserveAbandoned(Task task)
    {
        _ = task.ContinueWith(
            static completed => _ = completed.Exception,
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously | TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);
    }

    private sealed class Entry : IDisposable
    {
        private CancellationTokenSource? _cancellation;
        private Task? _loop;

        public Entry(string key, UiState<GameCenterSnapshot> state)
        {
            Key = key;
            State = state;
        }

        public string Key { get; }

        public UiState<GameCenterSnapshot> State { get; }

        public int Leases { get; set; }

        public void Start(GameCenterPoller owner)
        {
            if (_loop is not null)
            {
                return;
            }

            _cancellation = new CancellationTokenSource();
            _loop = Task.Run(() => owner.RunAsync(this, _cancellation.Token));
        }

        public void Dispose() => Stop();

        public void Stop()
        {
            try
            {
                _cancellation?.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }

            _cancellation?.Dispose();
            _cancellation = null;
            _loop = null;
        }
    }

    private sealed class Lease : IDisposable
    {
        private readonly GameCenterPoller _owner;
        private readonly string _gameKey;
        private readonly Entry _entry;
        private int _disposed;

        public Lease(GameCenterPoller owner, string gameKey, Entry entry)
        {
            _owner = owner;
            _gameKey = gameKey;
            _entry = entry;
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                _owner.Release(_gameKey, _entry);
            }
        }
    }
}
