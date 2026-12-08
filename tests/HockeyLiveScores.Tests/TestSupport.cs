using System.Collections.Concurrent;
using HockeyLiveScores.Nhl;
using HockeyLiveScores.Nhl.Models;
using HockeyLiveScores.Runtime;
using Xunit;

namespace HockeyLiveScores.Tests;

/// <summary>
/// A <see cref="TimeProvider"/> whose clock moves only when a test calls <see cref="Advance"/>. Timers
/// registered through <see cref="CreateTimer"/> fire during <see cref="Advance"/>, so the polling loop's
/// delays are deterministic instead of wall-clock based.
/// </summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    private readonly object _gate = new();
    private readonly List<ManualTimer> _timers = [];
    private DateTimeOffset _now;

    public ManualTimeProvider(DateTimeOffset start)
    {
        _now = start;
    }

    public override DateTimeOffset GetUtcNow()
    {
        lock (_gate)
        {
            return _now;
        }
    }

    public override long GetTimestamp() => GetUtcNow().UtcTicks;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override ITimer CreateTimer(
        TimerCallback callback,
        object? state,
        TimeSpan dueTime,
        TimeSpan period)
    {
        ArgumentNullException.ThrowIfNull(callback);

        var timer = new ManualTimer(this, callback, state);
        lock (_gate)
        {
            _timers.Add(timer);
            timer.ScheduleLocked(_now, dueTime, period);
        }

        return timer;
    }

    public void Advance(TimeSpan delta)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(delta, TimeSpan.Zero, nameof(delta));

        List<(ManualTimer Timer, DateTimeOffset Now)> due = [];
        lock (_gate)
        {
            _now += delta;
            foreach (var timer in _timers)
            {
                if (timer.DueUtc is { } dueUtc && dueUtc <= _now)
                {
                    due.Add((timer, _now));
                }
            }
        }

        foreach (var (timer, now) in due)
        {
            timer.Fire(now);
        }
    }

    private void Remove(ManualTimer timer)
    {
        lock (_gate)
        {
            _timers.Remove(timer);
        }
    }

    private sealed class ManualTimer : ITimer
    {
        private readonly ManualTimeProvider _owner;
        private readonly TimerCallback _callback;
        private readonly object? _state;
        private DateTimeOffset? _dueUtc;
        private TimeSpan _period = Timeout.InfiniteTimeSpan;
        private bool _disposed;

        public ManualTimer(ManualTimeProvider owner, TimerCallback callback, object? state)
        {
            _owner = owner;
            _callback = callback;
            _state = state;
        }

        public DateTimeOffset? DueUtc
        {
            get
            {
                lock (_owner._gate)
                {
                    return _dueUtc;
                }
            }
        }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            lock (_owner._gate)
            {
                if (_disposed)
                {
                    return false;
                }

                ScheduleLocked(_owner._now, dueTime, period);
                return true;
            }
        }

        internal void ScheduleLocked(DateTimeOffset now, TimeSpan dueTime, TimeSpan period)
        {
            _period = period;
            if (dueTime == Timeout.InfiniteTimeSpan)
            {
                _dueUtc = null;
                return;
            }

            _dueUtc = now + (dueTime < TimeSpan.Zero ? TimeSpan.Zero : dueTime);
        }

        internal void Fire(DateTimeOffset now)
        {
            lock (_owner._gate)
            {
                if (_disposed)
                {
                    return;
                }

                _dueUtc = _period == Timeout.InfiniteTimeSpan ? null : now + _period;
            }

            _callback(_state);
        }

        public void Dispose()
        {
            lock (_owner._gate)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _dueUtc = null;
            }

            _owner.Remove(this);
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}

/// <summary>
/// Polls a condition using the real clock so tests never depend on one specific scheduling turn.
/// </summary>
internal static class TestWait
{
    public static async Task UntilAsync(Func<bool> condition, string description, int timeoutMilliseconds = 5000)
    {
        var deadline = Environment.TickCount64 + timeoutMilliseconds;
        while (!condition())
        {
            if (Environment.TickCount64 > deadline)
            {
                throw new TimeoutException($"Timed out waiting for: {description}");
            }

            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }
}

/// <summary>
/// A scripted NHL client. Handlers are supplied per test; call counts and timestamps make duplicate
/// requests and unexpected polling observable.
/// </summary>
internal sealed class ScriptedNhlApiClient : INhlApiClient
{
    private int _callCount;

    public Func<long, CancellationToken, Task<NhlGameLandingResponse>> LandingHandler { get; set; } =
        (_, _) => throw new InvalidOperationException("No landing handler was configured.");

    public Func<string, CancellationToken, Task<NhlClubScheduleResponse>> ScheduleHandler { get; set; } =
        (_, _) => throw new InvalidOperationException("No schedule handler was configured.");

    public Func<DateOnly, CancellationToken, Task<NhlDailyScoreResponse>> DailyScoresHandler { get; set; } =
        (_, _) => throw new InvalidOperationException("No daily scores handler was configured.");

    public int CallCount => Volatile.Read(ref _callCount);

    public ConcurrentQueue<string> Calls { get; } = new();

    public Task<NhlGameLandingResponse> GetGameLandingAsync(
        long gameId,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _callCount);
        Calls.Enqueue($"landing:{gameId}");
        return LandingHandler(gameId, cancellationToken);
    }

    public Task<NhlClubScheduleResponse> GetClubScheduleAsync(
        string teamAbbreviation,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _callCount);
        Calls.Enqueue($"schedule:{teamAbbreviation}");
        return ScheduleHandler(teamAbbreviation, cancellationToken);
    }

    public Task<NhlDailyScoreResponse> GetDailyScoresAsync(
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _callCount);
        Calls.Enqueue($"score:{date:yyyy-MM-dd}");
        return DailyScoresHandler(date, cancellationToken);
    }

    public Task<NhlPlayByPlayResponse> GetPlayByPlayAsync(
        long gameId,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Game Center play-by-play is not scripted in this test.");
}

/// <summary>
/// A settings source whose loaded result a test sets directly. Useful when a test is about the
/// integration lifecycle rather than about reading the host configuration entry.
/// </summary>
internal sealed class StubHockeySettingsSource : IHockeySettingsSource
{
    public HockeySettingsLoadResult Result { get; set; } = HockeySettingsLoadResult.Unconfigured;

    public Task<HockeySettingsLoadResult> LoadAsync(
        MacroDeck.Sdk.ConfigFlow.IIntegrationConfig config,
        CancellationToken cancellationToken = default)
    {
        _ = config;
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Result);
    }
}

/// <summary>
/// A host HTTP context whose User-Agent can change between requests.
/// </summary>
internal sealed class StubHostHttp : MacroDeck.Sdk.Http.IHostHttp
{
    public string UserAgent { get; set; } = "HockeyLiveScores.Tests/1.0";
}

/// <summary>
/// A host locale that records subscriptions and can raise a language change.
/// </summary>
internal sealed class StubLocaleApi : MacroDeck.Sdk.Locale.ILocaleApi
{
    public System.Globalization.CultureInfo Language { get; set; } =
        System.Globalization.CultureInfo.GetCultureInfo("en-US");

    public int Requests { get; private set; }

    public event EventHandler<MacroDeck.Sdk.Locale.LanguageChangedEventArgs>? LanguageChanged;

    public Task<MacroDeck.Sdk.Locale.TimeOfDayFormat> GetTimeOfDayFormatAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new MacroDeck.Sdk.Locale.TimeOfDayFormat(Language, "H23"));

    public Task<System.Globalization.CultureInfo> GetLanguageAsync(
        CancellationToken cancellationToken = default)
    {
        Requests++;
        return Task.FromResult(Language);
    }

    public void RaiseLanguageChanged(System.Globalization.CultureInfo language) =>
        LanguageChanged?.Invoke(this, new MacroDeck.Sdk.Locale.LanguageChangedEventArgs(language));
}
