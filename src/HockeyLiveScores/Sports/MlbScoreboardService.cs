using System.Globalization;
using HockeyLiveScores.Mlb;
using HockeyLiveScores.Mlb.Models;
using HockeyLiveScores.Runtime;
using MacroDeck.Ui.Runtime;
using Microsoft.Extensions.Logging;

namespace HockeyLiveScores.Sports;

/// <summary>
/// Dedicated MLB Stats API provider. The schedule is requested with linescore hydration so inning,
/// half, outs, count and linescores stay structured. Baseball formatting lives here, not in the
/// generic widget.
/// </summary>
public sealed partial class MlbScoreboardService : ISportsScoreboardService, IGameCenterProvider, ITeamScheduleProvider, IDisposable
{
    private readonly IMlbApiClient _apiClient;
    private readonly TimeProvider _timeProvider;
    private readonly TimeZoneInfo _timeZone;
    private readonly CultureInfo _culture;
    private readonly ILogger<MlbScoreboardService> _logger;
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

    public MlbScoreboardService(
        IMlbApiClient apiClient,
        TimeProvider timeProvider,
        TimeZoneInfo timeZone,
        CultureInfo culture,
        ILogger<MlbScoreboardService> logger)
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

    public string SportId => SportsIds.Mlb;

    public string DisplayName => "MLB";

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
        _ = season;
        if (!MlbTeamCatalog.TryNormalize(teamAbbreviation, out var normalized))
        {
            throw new ArgumentException(
                "The team abbreviation is not a current MLB team abbreviation.",
                nameof(teamAbbreviation));
        }

        var now = _timeProvider.GetUtcNow();
        var localDate = DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTime(now, _timeZone).DateTime);
        var response = await _apiClient
            .GetTeamScheduleAsync(
                normalized,
                localDate.AddDays(-21),
                localDate.AddDays(21),
                cancellationToken)
            .ConfigureAwait(false);
        var games = (response.Dates ?? [])
            .SelectMany(date => date.Games ?? [])
            .ToList();
        var venueByKey = games
            .Where(game => game.GamePk is not null)
            .GroupBy(game => game.GamePk!.Value.ToString(CultureInfo.InvariantCulture))
            .ToDictionary(group => group.Key, group => group.First().Venue?.Name, StringComparer.Ordinal);
        var teamName = MlbTeamCatalog.All.FirstOrDefault(candidate =>
            string.Equals(candidate.Abbreviation, normalized, StringComparison.Ordinal))?.Name;
        var rows = BuildGames(games, now)
            .Select(game => ToTeamScheduleGame(game, normalized, venueByKey))
            .ToList();
        return TeamScheduleClassifier.Classify(
            SportId,
            normalized,
            teamName,
            rows,
            now,
            "MLB Stats API team schedule");
    }

    private static TeamScheduleGame ToTeamScheduleGame(
        SportGame game,
        string team,
        Dictionary<string, string?> venueByKey)
    {
        var isHome = string.Equals(game.HomeAbbreviation, team, StringComparison.Ordinal);
        var opponent = isHome ? game.AwayAbbreviation : game.HomeAbbreviation;
        var teamScore = isHome ? game.HomeScore : game.AwayScore;
        var opponentScore = isHome ? game.AwayScore : game.HomeScore;
        var opponentName = MlbTeamCatalog.All
            .FirstOrDefault(candidate =>
                string.Equals(candidate.Abbreviation, opponent, StringComparison.Ordinal))
            ?.Name;
        venueByKey.TryGetValue(game.GameKey, out var venue);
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
            Venue = venue,
            StartTimeLocal = game.StartTime,
        };
    }

    public IReadOnlyList<SportTeam> Teams => MlbTeamCatalog.All;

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
                .GetScheduleAsync(date, cancellationToken)
                .ConfigureAwait(false);
            var observedAt = _timeProvider.GetUtcNow();
            if (CurrentDate() != date)
            {
                return new RefreshResult(State.Peek(), Succeeded: true, RetryAfter: null);
            }

            var games = response.Dates?
                .SelectMany(day => day.Games ?? [])
                .ToList() ?? [];
            var rows = BuildGames(games, observedAt);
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
                Games = rows,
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

        if (snapshot.Games.Any(game => game.IsLive))
        {
            return HockeyPollingPolicy.LiveInterval;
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

    private List<SportGame> BuildGames(List<MlbGame> games, DateTimeOffset observedAt)
    {
        var rows = new List<SportGame>(games.Count);
        foreach (var game in games)
        {
            if (game.GamePk is not { } gamePk)
            {
                continue;
            }

            var status = game.Status;
            var abstractState = status?.AbstractGameState?.Trim().ToLowerInvariant() ?? string.Empty;
            var detailed = status?.DetailedState?.Trim() ?? string.Empty;
            var combined = $"{abstractState} {detailed} {status?.CodedGameState} {status?.StatusCode}"
                .ToUpperInvariant();
            var isPostponed = combined.Contains("POSTPONED", StringComparison.Ordinal);
            var isCanceled = combined.Contains("CANCELED", StringComparison.Ordinal)
                || combined.Contains("CANCELLED", StringComparison.Ordinal);
            var isSuspended = combined.Contains("SUSPENDED", StringComparison.Ordinal);
            var isDelayed = combined.Contains("DELAYED", StringComparison.Ordinal);
            var isOther = isPostponed || isCanceled || isSuspended || isDelayed;
            var isScheduled = abstractState == "preview" && !isOther;
            var isLive = abstractState == "live" && !isOther;
            var isFinal = abstractState == "final" && !isOther;
            var linescore = game.Linescore;
            var inning = linescore?.CurrentInning;
            var inningOrdinal = linescore?.CurrentInningOrdinal
                ?? InningOrdinal(inning);
            var half = HalfInning(linescore);
            var baseball = BuildBaseball(linescore, inning, half);
            var situationLine = BuildSituationLine(linescore, half, inningOrdinal);
            var startTime = game.GameDate is { } start
                ? TimeZoneInfo.ConvertTime(start, _timeZone).ToString("h:mm tt", _culture)
                : null;
            var finalDetail = isFinal && inning is > 9 ? inning.Value.ToString(CultureInfo.InvariantCulture) : null;
            var statusText = isLive
                ? "Live"
                : isFinal
                    ? "Final"
                    : isScheduled
                        ? "Scheduled"
                        : isPostponed
                            ? "Postponed"
                            : isCanceled
                                ? "Canceled"
                                : isSuspended
                                    ? "Suspended"
                                    : isDelayed
                                        ? "Delayed"
                                        : "Unknown";
            var statusLine = BuildStatusLine(
                statusText,
                situationLine,
                startTime,
                finalDetail,
                isLive,
                isScheduled,
                isFinal);

            rows.Add(new SportGame
            {
                GameKey = gamePk.ToString(CultureInfo.InvariantCulture),
                SportId = SportId,
                AwayAbbreviation = Normalize(game.Teams?.Away?.Team?.Abbreviation),
                HomeAbbreviation = Normalize(game.Teams?.Home?.Team?.Abbreviation),
                AwayScore = isScheduled || isOther ? null : game.Teams?.Away?.Score,
                HomeScore = isScheduled || isOther ? null : game.Teams?.Home?.Score,
                StatusText = statusText,
                StatusLine = statusLine,
                Period = isLive ? situationLine : null,
                Clock = null,
                StartTime = startTime,
                StartTimeUtc = game.GameDate,
                FinalDetail = finalDetail,
                FinalDetailSuffix = finalDetail is null ? null : $"/{finalDetail}",
                SituationLine = situationLine,
                Baseball = baseball,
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

    private static BaseballSituation? BuildBaseball(
        MlbLinescore? linescore,
        int? inning,
        string? half)
    {
        if (linescore is null && inning is null && half is null)
        {
            return null;
        }

        var offense = linescore?.Offense;
        return new BaseballSituation
        {
            Inning = inning,
            Half = half,
            Outs = linescore?.Outs,
            Balls = linescore?.Balls,
            Strikes = linescore?.Strikes,
            FirstBase = offense is null ? null : offense.First is not null,
            SecondBase = offense is null ? null : offense.Second is not null,
            ThirdBase = offense is null ? null : offense.Third is not null,
        };
    }

    private static string BuildSituationLine(
        MlbLinescore? linescore,
        string? half,
        string? inningOrdinal)
    {
        if (linescore is null || string.IsNullOrWhiteSpace(inningOrdinal))
        {
            return string.Empty;
        }

        var parts = new List<string>(4);
        if (!string.IsNullOrWhiteSpace(half))
        {
            parts.Add($"{half} {inningOrdinal}");
        }

        if (linescore.Outs is { } outs)
        {
            parts.Add(outs == 1 ? "1 out" : $"{outs} outs");
        }

        if (linescore.Balls is { } balls && linescore.Strikes is { } strikes)
        {
            parts.Add($"{balls}-{strikes}");
        }

        var bases = new List<string>(3);
        if (linescore.Offense?.First is not null)
        {
            bases.Add("1st");
        }

        if (linescore.Offense?.Second is not null)
        {
            bases.Add("2nd");
        }

        if (linescore.Offense?.Third is not null)
        {
            bases.Add("3rd");
        }

        if (bases.Count > 0)
        {
            parts.Add($"Runners {string.Join(" & ", bases)}");
        }

        return string.Join(" · ", parts);
    }

    private static string BuildStatusLine(
        string statusText,
        string situation,
        string? startTime,
        string? finalDetail,
        bool isLive,
        bool isScheduled,
        bool isFinal)
    {
        if (isLive && !string.IsNullOrWhiteSpace(situation))
        {
            return $"{statusText} {situation}";
        }

        if (isScheduled)
        {
            return string.IsNullOrWhiteSpace(startTime)
                ? statusText
                : $"{statusText} · {startTime}";
        }

        if (isFinal)
        {
            return finalDetail is null ? statusText : $"{statusText}/{finalDetail}";
        }

        return statusText;
    }

    private static string? HalfInning(MlbLinescore? linescore)
    {
        if (linescore is null)
        {
            return null;
        }

        if (linescore.IsTopInning is { } top)
        {
            return top ? "Top" : "Bottom";
        }

        return linescore.InningState?.Trim() is { Length: > 0 } state
            ? state
            : linescore.InningHalf?.Trim();
    }

    private static string? InningOrdinal(int? inning) =>
        inning switch
        {
            null or <= 0 => null,
            1 => "1st",
            2 => "2nd",
            3 => "3rd",
            _ => $"{inning}th",
        };

    private static string Normalize(string? abbreviation)
    {
        if (string.IsNullOrWhiteSpace(abbreviation))
        {
            return "TBD";
        }

        var normalized = abbreviation.Trim().ToUpperInvariant();
        // The MLB Stats API uses "AZ" while the plugin catalog and stored widget settings use "ARI".
        return string.Equals(normalized, "AZ", StringComparison.Ordinal) ? "ARI" : normalized;
    }

    private DateOnly CurrentDate()
    {
        var local = TimeZoneInfo.ConvertTime(_timeProvider.GetUtcNow(), _timeZone);
        return DateOnly.FromDateTime(local.DateTime);
    }

    private async Task<GameCenterSnapshot> FetchGameCenterAsync(
        string gameKey,
        CancellationToken cancellationToken)
    {
        if (!long.TryParse(gameKey, NumberStyles.Integer, CultureInfo.InvariantCulture, out var gamePk))
        {
            throw new FormatException("The MLB game key is not a numeric gamePk.");
        }

        var game = State.Value.Games.FirstOrDefault(
            item => string.Equals(item.GameKey, gameKey, StringComparison.Ordinal));
        var response = await _apiClient
            .GetFeedLiveAsync(gamePk, cancellationToken)
            .ConfigureAwait(false);
        return GameCenterMappers.MapMlb(response, game, _timeProvider.GetUtcNow());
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

    private sealed class Lease(MlbScoreboardService owner) : IDisposable
    {
        private MlbScoreboardService? _owner = owner;

        public void Dispose()
        {
            Interlocked.Exchange(ref _owner, null)?.Release();
        }
    }

    private sealed record RefreshResult(
        SportsScoreboardSnapshot Snapshot,
        bool Succeeded,
        TimeSpan? RetryAfter);

    [LoggerMessage(EventId = 30, Level = LogLevel.Warning,
        Message = "The MLB scoreboard polling loop stopped unexpectedly.")]
    private partial void LogLoopStopped(Exception exception);

    [LoggerMessage(EventId = 31, Level = LogLevel.Warning,
        Message = "Unexpected failure while polling the MLB scoreboard.")]
    private partial void LogUnexpectedPollFailure(Exception exception);

    [LoggerMessage(EventId = 32, Level = LogLevel.Warning,
        Message = "MLB scoreboard refresh failed; {FailureCount} consecutive failure(s), next attempt in {RetryAfter}.")]
    private partial void LogRefreshFailed(Exception exception, int failureCount, TimeSpan retryAfter);
}
