using System.Globalization;
using HockeyLiveScores.Nba;
using HockeyLiveScores.Nba.Models;
using HockeyLiveScores.Runtime;
using MacroDeck.Ui.Runtime;
using Microsoft.Extensions.Logging;

namespace HockeyLiveScores.Sports;

/// <summary>
/// Dedicated NBA scoreboard provider. ESPN's scoreboard endpoint is undocumented and unsupported;
/// this class is the only place that understands ESPN's response and status vocabulary.
/// </summary>
public sealed partial class NbaScoreboardService : ISportsScoreboardService, IGameCenterProvider, ITeamScheduleProvider, IDisposable
{
    private readonly INbaApiClient _apiClient;
    private readonly TimeProvider _timeProvider;
    private readonly TimeZoneInfo _timeZone;
    private readonly CultureInfo _culture;
    private readonly ILogger<NbaScoreboardService> _logger;
    private readonly GameCenterPoller _gameCenter;

    private readonly object _gate = new();
    private readonly object _flightGate = new();
    private readonly object _stateGate = new();

    private int _consumers;
    private bool _started;
    private CancellationTokenSource? _lifetime;
    private Task? _loop;
    private Task<RefreshResult>? _flight;
    private long _flightId;
    private DateTimeOffset _nextAllowedUtc = DateTimeOffset.MinValue;
    private int _consecutiveFailures;

    public NbaScoreboardService(
        INbaApiClient apiClient,
        TimeProvider timeProvider,
        TimeZoneInfo timeZone,
        CultureInfo culture,
        ILogger<NbaScoreboardService> logger)
    {
        _apiClient = apiClient ?? throw new ArgumentNullException(nameof(apiClient));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _timeZone = timeZone ?? throw new ArgumentNullException(nameof(timeZone));
        _culture = culture ?? throw new ArgumentNullException(nameof(culture));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _gameCenter = new GameCenterPoller(
            FetchGameCenterAsync,
            GameCenterInterval,
            _timeProvider,
            _logger);

        State = new UiState<SportsScoreboardSnapshot>(
            new SportsScoreboardSnapshot
            {
                SportId = SportId,
                Date = CurrentDate(),
                Status = SportsDataStatus.Loading,
            });
    }

    public string SportId => SportsIds.Nba;

    public string DisplayName => "NBA";

    public UiState<GameCenterSnapshot> StateForGame(string gameKey) =>
        _gameCenter.StateForGame(gameKey);

    public IDisposable AcquireGame(string gameKey) =>
        _gameCenter.AcquireGame(gameKey);

    public async Task<TeamScheduleSnapshot> GetTeamScheduleAsync(
        string teamAbbreviation,
        string? competitionId = null,
        int? season = null,
        CancellationToken cancellationToken = default)
    {
        _ = competitionId;
        if (!NbaTeamCatalog.TryNormalize(teamAbbreviation, out var normalized))
        {
            throw new ArgumentException(
                "The team abbreviation is not a current NBA team abbreviation.",
                nameof(teamAbbreviation));
        }

        var response = await _apiClient
            .GetTeamScheduleAsync(normalized, season ?? CurrentNbaSeason(), cancellationToken)
            .ConfigureAwait(false);
        var now = _timeProvider.GetUtcNow();
        var teamName = NbaTeamCatalog.All.FirstOrDefault(candidate =>
            string.Equals(candidate.Abbreviation, normalized, StringComparison.Ordinal))?.Name;
        var rows = BuildGames(response.Events ?? [], now)
            .Select(game => ToTeamScheduleGame(game, normalized))
            .ToList();
        return TeamScheduleClassifier.Classify(
            SportId,
            normalized,
            teamName,
            rows,
            now,
            "ESPN team schedule (undocumented, unsupported)");
    }

    private int CurrentNbaSeason()
    {
        var local = TimeZoneInfo.ConvertTime(_timeProvider.GetUtcNow(), _timeZone);
        return local.Month >= 7 ? local.Year + 1 : local.Year;
    }

    private static TeamScheduleGame ToTeamScheduleGame(SportGame game, string team)
    {
        var isHome = string.Equals(game.HomeAbbreviation, team, StringComparison.Ordinal);
        var opponent = isHome ? game.AwayAbbreviation : game.HomeAbbreviation;
        var teamScore = isHome ? game.HomeScore : game.AwayScore;
        var opponentScore = isHome ? game.AwayScore : game.HomeScore;
        var opponentName = NbaTeamCatalog.All
            .FirstOrDefault(candidate =>
                string.Equals(candidate.Abbreviation, opponent, StringComparison.Ordinal))
            ?.Name;
        return new TeamScheduleGame
        {
            Game = game,
            TeamAbbreviation = team,
            IsHome = isHome,
            OpponentAbbreviation = opponent,
            OpponentName = opponentName,
            TeamScore = teamScore,
            OpponentScore = opponentScore,
            Result = game.IsFinal
                ? TeamScheduleClassifier.ResultFor(teamScore, opponentScore)
                : null,
            StartTimeLocal = game.StartTime,
        };
    }

    public IReadOnlyList<SportTeam> Teams => NbaTeamCatalog.All;

    public UiState<SportsScoreboardSnapshot> State { get; }

    public UiState<SportsScoreboardSnapshot> SportsState => State;

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            _started = true;
            ResetBackoffLocked();
            if (_consumers > 0)
            {
                EnsureLoopLocked();
            }
        }

        return Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        Task? loop;
        CancellationTokenSource? lifetime;

        lock (_gate)
        {
            _started = false;
            loop = _loop;
            _loop = null;
            lifetime = _lifetime;
            _lifetime = null;
        }

        if (lifetime is not null)
        {
            try
            {
                lifetime.Cancel();
            }
            catch (ObjectDisposedException)
            {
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
            }
            catch (Exception exception)
            {
                LogLoopStopped(exception);
            }
        }

        Task<RefreshResult>? flight;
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
            }
            catch (Exception exception)
            {
                LogLoopStopped(exception);
            }
        }

        lifetime?.Dispose();
    }

    public IDisposable Acquire()
    {
        lock (_gate)
        {
            _consumers++;
            if (_started && _consumers == 1)
            {
                ResetBackoffLocked();
                EnsureLoopLocked();
            }
        }

        return new Lease(this);
    }

    private void Release()
    {
        CancellationTokenSource? lifetime = null;
        Task? loop = null;

        lock (_gate)
        {
            if (_consumers > 0)
            {
                _consumers--;
            }

            if (_consumers == 0)
            {
                loop = _loop;
                _loop = null;
                lifetime = _lifetime;
                _lifetime = null;
            }
        }

        if (lifetime is not null)
        {
            try
            {
                lifetime.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }

            _ = ObserveLoopAsync(loop, lifetime);
        }
    }

    private static async Task ObserveLoopAsync(Task? loop, CancellationTokenSource lifetime)
    {
        if (loop is not null)
        {
            try
            {
                await loop.ConfigureAwait(false);
            }
            catch (Exception)
            {
            }
        }

        lifetime.Dispose();
    }

    private void ResetBackoffLocked()
    {
        lock (_stateGate)
        {
            _nextAllowedUtc = DateTimeOffset.MinValue;
            _consecutiveFailures = 0;
        }
    }

    private void EnsureLoopLocked()
    {
        if (_loop is not null)
        {
            return;
        }

        var lifetime = new CancellationTokenSource();
        _lifetime = lifetime;
        _loop = Task.Run(() => RunAsync(lifetime.Token), CancellationToken.None);
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var date = CurrentDate();
            if (State.Peek().Date != date)
            {
                State.Value = new SportsScoreboardSnapshot
                {
                    SportId = SportId,
                    Date = date,
                    Status = SportsDataStatus.Loading,
                };
            }

            RefreshResult result;
            try
            {
                result = await RefreshAsync(date, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                LogUnexpectedPollFailure(exception);
                result = PublishFailure(exception);
            }

            var delay = GetNextDelay(result, _timeProvider.GetUtcNow());
            try
            {
                await Task.Delay(delay, _timeProvider, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private Task<RefreshResult> RefreshAsync(DateOnly date, CancellationToken cancellationToken)
    {
        Task<RefreshResult> flight;
        lock (_flightGate)
        {
            if (_flight is null)
            {
                var flightId = ++_flightId;
                _flight = RunFlightAsync(date, flightId, cancellationToken);
            }

            flight = _flight;
        }

        return flight.WaitAsync(cancellationToken);
    }

    private async Task<RefreshResult> RunFlightAsync(
        DateOnly date,
        long flightId,
        CancellationToken cancellationToken)
    {
        await Task.Yield();
        try
        {
            return await PollAsync(date, cancellationToken).ConfigureAwait(false);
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

    private async Task<RefreshResult> PollAsync(
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var startedAt = _timeProvider.GetUtcNow();
        lock (_stateGate)
        {
            if (startedAt < _nextAllowedUtc)
            {
                return new RefreshResult(State.Peek(), Succeeded: true, RetryAfter: null);
            }

            _nextAllowedUtc = startedAt + HockeyPollingPolicy.MinimumRequestSpacing;
        }

        try
        {
            var response = await _apiClient
                .GetScoreboardAsync(date, cancellationToken)
                .ConfigureAwait(false);
            var observedAt = _timeProvider.GetUtcNow();
            if (CurrentDate() != date)
            {
                return new RefreshResult(State.Peek(), Succeeded: true, RetryAfter: null);
            }

            var games = BuildGames(response.Events ?? [], observedAt);
            lock (_stateGate)
            {
                _consecutiveFailures = 0;
                _nextAllowedUtc = observedAt + HockeyPollingPolicy.MinimumRequestSpacing;
            }

            var snapshot = new SportsScoreboardSnapshot
            {
                SportId = SportId,
                Date = date,
                Status = SportsDataStatus.Ok,
                Games = games,
                ObservedAtUtc = observedAt,
            };
            State.Value = snapshot;
            return new RefreshResult(snapshot, Succeeded: true, RetryAfter: null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return PublishFailure(exception);
        }
    }

    private RefreshResult PublishFailure(Exception exception)
    {
        var failedAt = _timeProvider.GetUtcNow();
        int failures;
        TimeSpan backoff;

        lock (_stateGate)
        {
            failures = ++_consecutiveFailures;
            backoff = HockeyPollingPolicy.GetBackoff(failures);
            _nextAllowedUtc = failedAt + backoff;
        }

        var previous = State.Peek();
        var keepPrevious = previous.HasGames
            && previous.Status is SportsDataStatus.Ok or SportsDataStatus.Stale;

        var snapshot = new SportsScoreboardSnapshot
        {
            SportId = SportId,
            Date = CurrentDate(),
            Status = keepPrevious ? SportsDataStatus.Stale : SportsDataStatus.Unavailable,
            Games = keepPrevious ? previous.Games : [],
            ObservedAtUtc = keepPrevious ? previous.ObservedAtUtc : null,
            ErrorMessage = exception.Message,
        };

        State.Value = snapshot;
        LogRefreshFailed(exception, failures, backoff);
        return new RefreshResult(snapshot, Succeeded: false, RetryAfter: backoff);
    }

    private TimeSpan GetNextDelay(RefreshResult result, DateTimeOffset now)
    {
        if (!result.Succeeded)
        {
            return result.RetryAfter ?? HockeyPollingPolicy.GetBackoff(_consecutiveFailures);
        }

        var snapshot = result.Snapshot;
        if (snapshot.Status == SportsDataStatus.Loading)
        {
            return HockeyPollingPolicy.MinimumRequestSpacing;
        }

        if (snapshot.Status != SportsDataStatus.Ok)
        {
            return HockeyPollingPolicy.TerminalInterval;
        }

        if (snapshot.Games.Any(game => game.IsLive
            && !string.Equals(game.StatusText, "Halftime", StringComparison.Ordinal)))
        {
            return HockeyPollingPolicy.LiveInterval;
        }

        if (snapshot.Games.Any(game => string.Equals(game.StatusText, "Halftime", StringComparison.Ordinal)))
        {
            return HockeyPollingPolicy.IntermissionInterval;
        }

        var nextStart = snapshot.Games
            .Where(game => game.IsScheduled && game.StartTimeUtc is not null)
            .Select(game => game.StartTimeUtc!.Value)
            .Where(start => start >= now)
            .OrderBy(start => start)
            .FirstOrDefault();

        if (nextStart != default)
        {
            var untilStart = nextStart - now;
            if (untilStart <= TimeSpan.FromHours(1))
            {
                return HockeyPollingPolicy.StartingWithinOneHourInterval;
            }

            if (untilStart <= TimeSpan.FromHours(6))
            {
                return HockeyPollingPolicy.StartingWithinSixHoursInterval;
            }

            return HockeyPollingPolicy.StartingWithinOneDayInterval;
        }

        var routine = TimeSpan.FromMinutes(30);
        var midnight = NextLocalMidnightDelay(now);
        return midnight < routine ? midnight : routine;
    }

    private TimeSpan NextLocalMidnightDelay(DateTimeOffset nowUtc)
    {
        var local = TimeZoneInfo.ConvertTime(nowUtc, _timeZone);
        var nextMidnight = DateTime.SpecifyKind(local.Date.AddDays(1), DateTimeKind.Unspecified);
        var nextUtc = TimeZoneInfo.ConvertTimeToUtc(nextMidnight, _timeZone);
        var delay = nextUtc - nowUtc.UtcDateTime;
        return delay > TimeSpan.Zero ? delay + TimeSpan.FromSeconds(1) : TimeSpan.FromSeconds(1);
    }

    private List<SportGame> BuildGames(
        List<NbaEvent> events,
        DateTimeOffset observedAt)
    {
        var rows = new List<SportGame>(events.Count);
        foreach (var eventItem in events)
        {
            if (string.IsNullOrWhiteSpace(eventItem.Id))
            {
                continue;
            }

            var competition = eventItem.Competitions?.FirstOrDefault();
            var competitors = competition?.Competitors ?? [];
            var home = competitors.FirstOrDefault(c =>
                string.Equals(c.HomeAway, "home", StringComparison.OrdinalIgnoreCase));
            var away = competitors.FirstOrDefault(c =>
                string.Equals(c.HomeAway, "away", StringComparison.OrdinalIgnoreCase));
            if (home is null || away is null)
            {
                continue;
            }

            var status = eventItem.Status ?? competition?.Status;
            var type = status?.Type;
            var state = type?.State?.Trim().ToLowerInvariant();
            var name = type?.Name?.Trim().ToUpperInvariant() ?? string.Empty;
            var description = type?.Description?.Trim() ?? string.Empty;
            var detail = type?.Detail?.Trim() ?? string.Empty;
            var combined = $"{name} {description} {detail}".ToUpperInvariant();
            var isPostponed = combined.Contains("POSTPONED", StringComparison.Ordinal)
                || combined.Contains("PPD", StringComparison.Ordinal);
            var isCanceled = combined.Contains("CANCELED", StringComparison.Ordinal)
                || combined.Contains("CANCELLED", StringComparison.Ordinal);
            var isSuspended = combined.Contains("SUSPENDED", StringComparison.Ordinal);
            var isDelayed = combined.Contains("DELAYED", StringComparison.Ordinal)
                || combined.Contains("STATUS_DELAY", StringComparison.Ordinal);
            var isOther = isPostponed || isCanceled || isSuspended || isDelayed;
            var isScheduled = state == "pre" && !isOther;
            var isLive = state == "in" && !isOther;
            var isFinal = state == "post" && !isOther;
            var isHalftime = isLive && combined.Contains("HALFTIME", StringComparison.Ordinal);
            var period = PeriodLabel(status?.Period);
            var clock = isLive && !isHalftime ? status?.DisplayClock : null;
            var statusText = isHalftime
                ? "Halftime"
                : isLive
                    ? "Live"
                    : isFinal
                        ? "Final"
                        : isPostponed
                            ? "Postponed"
                            : isCanceled
                                ? "Canceled"
                                : isSuspended
                                    ? "Suspended"
                                    : isDelayed
                                        ? "Delayed"
                                        : isScheduled
                                            ? "Scheduled"
                                            : "Unknown";
            var finalDetail = isFinal && combined.Contains("OT", StringComparison.Ordinal) ? "OT" : null;
            var startUtc = eventItem.Date ?? competition?.Date;
            var startTime = startUtc is { } date
                ? TimeZoneInfo.ConvertTime(date, _timeZone).ToString("h:mm tt", _culture)
                : null;
            var statusLine = BuildStatusLine(
                statusText,
                period,
                clock,
                startTime,
                finalDetail,
                isLive,
                isScheduled,
                isFinal);

            rows.Add(new SportGame
            {
                GameKey = eventItem.Id.Trim(),
                SportId = SportId,
                AwayAbbreviation = Normalize(away.Team?.Abbreviation),
                HomeAbbreviation = Normalize(home.Team?.Abbreviation),
                AwayScore = isScheduled || isOther ? null : ParseScore(away.Score),
                HomeScore = isScheduled || isOther ? null : ParseScore(home.Score),
                StatusText = statusText,
                StatusLine = statusLine,
                Period = period,
                Clock = clock,
                StartTime = startTime,
                StartTimeUtc = startUtc,
                FinalDetail = finalDetail,
                FinalDetailSuffix = finalDetail is null ? null : "(OT)",
                IsLive = isLive,
                IsScheduled = isScheduled,
                IsFinal = isFinal,
                SortRank = isLive ? 0 : isScheduled ? 1 : isFinal ? 2 : 3,
            });
        }

        return rows
            .OrderBy(row => row.SortRank)
            .ThenBy(row => row.StartTimeUtc ?? DateTimeOffset.MaxValue)
            .ThenBy(row => row.GameKey, StringComparer.Ordinal)
            .ToList();
    }

    private static string BuildStatusLine(
        string statusText,
        string? period,
        string? clock,
        string? startTime,
        string? finalDetail,
        bool isLive,
        bool isScheduled,
        bool isFinal)
    {
        var parts = new List<string>(4) { statusText };
        if (isLive && !string.Equals(statusText, "Halftime", StringComparison.Ordinal))
        {
            if (!string.IsNullOrWhiteSpace(period))
            {
                parts.Add(period);
            }

            if (!string.IsNullOrWhiteSpace(clock))
            {
                parts.Add(clock);
            }
        }
        else if (isScheduled && !string.IsNullOrWhiteSpace(startTime))
        {
            parts.Add("·");
            parts.Add(startTime);
        }
        else if (isFinal && !string.IsNullOrWhiteSpace(finalDetail))
        {
            parts.Add($"({finalDetail})");
        }

        return string.Join(" ", parts);
    }

    private static string? PeriodLabel(int? period) =>
        period switch
        {
            null or <= 0 => null,
            1 => "Q1",
            2 => "Q2",
            3 => "Q3",
            4 => "Q4",
            5 => "OT",
            6 => "2OT",
            _ => $"{period}OT",
        };

    private static int? ParseScore(string? score) =>
        int.TryParse(score, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;

    private static string Normalize(string? abbreviation) =>
        string.IsNullOrWhiteSpace(abbreviation)
            ? "TBD"
            : abbreviation.Trim().ToUpperInvariant();

    private DateOnly CurrentDate()
    {
        var local = TimeZoneInfo.ConvertTime(_timeProvider.GetUtcNow(), _timeZone);
        return DateOnly.FromDateTime(local.DateTime);
    }

    private async Task<GameCenterSnapshot> FetchGameCenterAsync(
        string gameKey,
        CancellationToken cancellationToken)
    {
        var game = State.Value.Games.FirstOrDefault(
            item => string.Equals(item.GameKey, gameKey, StringComparison.Ordinal));
        var response = await _apiClient
            .GetSummaryAsync(gameKey, cancellationToken)
            .ConfigureAwait(false);
        return GameCenterMappers.MapNba(response, game, _timeProvider.GetUtcNow());
    }

    private static TimeSpan? GameCenterInterval(GameCenterSnapshot snapshot) =>
        snapshot.IsFinal
            ? null
            : snapshot.IsLive
                ? TimeSpan.FromSeconds(15)
                : TimeSpan.FromSeconds(60);

    public void Dispose()
    {
        _gameCenter.Dispose();

        lock (_gate)
        {
            _started = false;
            _lifetime?.Cancel();
            _lifetime?.Dispose();
            _lifetime = null;
        }
    }

    private sealed class Lease(NbaScoreboardService owner) : IDisposable
    {
        private NbaScoreboardService? _owner = owner;

        public void Dispose()
        {
            Interlocked.Exchange(ref _owner, null)?.Release();
        }
    }

    private sealed record RefreshResult(
        SportsScoreboardSnapshot Snapshot,
        bool Succeeded,
        TimeSpan? RetryAfter);

    [LoggerMessage(EventId = 20, Level = LogLevel.Warning,
        Message = "The NBA scoreboard polling loop stopped unexpectedly.")]
    private partial void LogLoopStopped(Exception exception);

    [LoggerMessage(EventId = 21, Level = LogLevel.Warning,
        Message = "Unexpected failure while polling the NBA scoreboard.")]
    private partial void LogUnexpectedPollFailure(Exception exception);

    [LoggerMessage(EventId = 22, Level = LogLevel.Warning,
        Message = "NBA scoreboard refresh failed; {FailureCount} consecutive failure(s), next attempt in {RetryAfter}.")]
    private partial void LogRefreshFailed(Exception exception, int failureCount, TimeSpan retryAfter);
}
