using System.Globalization;
using HockeyLiveScores.Nhl;
using HockeyLiveScores.Sports;
using HockeyLiveScores.Nhl.Models;
using MacroDeck.Ui.Runtime;
using Microsoft.Extensions.Logging;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// The verification state of the shared daily scoreboard.
/// </summary>
public enum HockeyScoreboardStatus
{
    Loading = 0,
    Ok,
    Stale,
    Unavailable,
}

/// <summary>
/// One row of the daily scoreboard. Display strings are built from the existing
/// <see cref="ScoreFormatter"/> so the widget and the single-game variables use the same rules.
/// </summary>
public sealed record HockeyScoreboardGame
{
    public required long GameId { get; init; }

    public required string AwayAbbreviation { get; init; }

    public required string HomeAbbreviation { get; init; }

    public int? AwayScore { get; init; }

    public int? HomeScore { get; init; }

    public required string StatusLine { get; init; }

    /// <summary>Base status without period, clock, start time or final detail.</summary>
    public string? StatusText { get; init; }

    /// <summary>OT or SO for a final game, when the response supplies it.</summary>
    public string? FinalDetail { get; init; }

    public string? Period { get; init; }

    public string? Clock { get; init; }

    public string? StartTime { get; init; }

    public DateTimeOffset? StartTimeUtc { get; init; }

    public NhlGameState State { get; init; }

    public bool IsLive { get; init; }

    public bool IsFinal { get; init; }

    public bool IsScheduled { get; init; }

    public int SortRank { get; init; }

    public string RowKey => GameId.ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// The immutable daily scoreboard published to every widget session.
/// </summary>
public sealed record HockeyScoreboardSnapshot
{
    public DateOnly Date { get; init; }

    public HockeyScoreboardStatus Status { get; init; } = HockeyScoreboardStatus.Loading;

    public IReadOnlyList<HockeyScoreboardGame> Games { get; init; } = [];

    public DateTimeOffset? ObservedAtUtc { get; init; }

    public string? ErrorMessage { get; init; }

    public int LiveCount => Games.Count(game => game.IsLive);

    public bool HasGames => Games.Count > 0;

    /// <summary>
    /// Applies the optional per-widget team filter to the cached daily rows. An empty or unknown team
    /// means all games; the config schema and the flow only store a valid abbreviation or an empty
    /// string.
    /// </summary>
    public IReadOnlyList<HockeyScoreboardGame> GamesFor(string? team)
    {
        if (string.IsNullOrWhiteSpace(team)
            || string.Equals(team.Trim(), "all", StringComparison.OrdinalIgnoreCase))
        {
            return Games;
        }

        var normalized = team.Trim().ToUpperInvariant();
        return Games
            .Where(game => string.Equals(game.AwayAbbreviation, normalized, StringComparison.Ordinal)
                || string.Equals(game.HomeAbbreviation, normalized, StringComparison.Ordinal))
            .ToList();
    }
}

/// <summary>
/// Shared daily scoreboard used by every Sports Scoreboard widget instance. Implementations own the
/// only scoreboard HTTP loop; widgets only read <see cref="State"/> and filter its cached rows.
/// </summary>
public interface IHockeyScoreboardService
{
    UiState<HockeyScoreboardSnapshot> State { get; }

    Task StartAsync(CancellationToken cancellationToken = default);

    Task StopAsync();

    /// <summary>
    /// Registers one active widget session. The first lease starts the shared loop; disposing the last
    /// lease stops it.
    /// </summary>
    IDisposable Acquire();
}

/// <summary>
/// One shared, single-flight scoreboard poller. It never fetches from a variable read, a widget
/// session, a configuration surface or a renderer. The loop uses the explicit local date in the path
/// and keeps a stale snapshot after a transient failure.
/// </summary>
public sealed partial class HockeyScoreboardService : IHockeyScoreboardService, ISportsScoreboardService, IGameCenterProvider, ITeamScheduleProvider, IDisposable
{
    private readonly INhlApiClient _apiClient;
    private readonly TimeProvider _timeProvider;
    private readonly TimeZoneInfo _timeZone;
    private readonly CultureInfo _culture;
    private readonly ILogger<HockeyScoreboardService> _logger;
    private readonly GameCenterPoller _gameCenter;

    private readonly object _gate = new();
    private readonly object _flightGate = new();
    private readonly object _stateGate = new();

    private int _consumers;
    private bool _started;
    private CancellationTokenSource? _lifetime;
    private Task? _loop;
    private Task<ScoreboardRefreshResult>? _flight;
    private long _flightId;
    private DateTimeOffset _nextAllowedUtc = DateTimeOffset.MinValue;
    private int _consecutiveFailures;

    public HockeyScoreboardService(
        INhlApiClient apiClient,
        TimeProvider timeProvider,
        TimeZoneInfo timeZone,
        CultureInfo culture,
        ILogger<HockeyScoreboardService> logger)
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

        var today = CurrentDate();
        State = new UiState<HockeyScoreboardSnapshot>(
            new HockeyScoreboardSnapshot
            {
                Date = today,
                Status = HockeyScoreboardStatus.Loading,
            });
        SportsState = new UiState<SportsScoreboardSnapshot>(Map(State.Peek()));
    }

    public UiState<HockeyScoreboardSnapshot> State { get; }

    public UiState<SportsScoreboardSnapshot> SportsState { get; }

    public string SportId => SportsIds.Nhl;

    public string DisplayName => "NHL";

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
        var normalized = Normalize(teamAbbreviation);
        var schedule = await _apiClient
            .GetClubScheduleAsync(normalized, cancellationToken)
            .ConfigureAwait(false);
        var now = _timeProvider.GetUtcNow();
        var team = Teams.FirstOrDefault(candidate =>
            string.Equals(candidate.Abbreviation, normalized, StringComparison.Ordinal));
        var rows = BuildGames(schedule.Games ?? [], now)
            .Select(game => ToTeamScheduleGame(game, normalized))
            .ToList();
        return TeamScheduleClassifier.Classify(
            SportId,
            normalized,
            team?.Name,
            rows,
            now,
            "NHL club schedule");
    }

    private static TeamScheduleGame ToTeamScheduleGame(
        HockeyScoreboardGame game,
        string team)
    {
        var isHome = string.Equals(game.HomeAbbreviation, team, StringComparison.Ordinal);
        var opponent = isHome ? game.AwayAbbreviation : game.HomeAbbreviation;
        var teamScore = isHome ? game.HomeScore : game.AwayScore;
        var opponentScore = isHome ? game.AwayScore : game.HomeScore;
        var opponentName = HockeyTeamCatalog.All
            .FirstOrDefault(candidate =>
                string.Equals(candidate.Abbreviation, opponent, StringComparison.Ordinal))
            ?.Name;
        return new TeamScheduleGame
        {
            Game = ToSportGame(game),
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

    public IReadOnlyList<SportTeam> Teams { get; } =
        HockeyTeamCatalog.All
            .Select(team => new SportTeam(team.Abbreviation, team.Name))
            .ToList();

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
                // Another stop already disposed it.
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

        Task<ScoreboardRefreshResult>? flight;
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
                // The canceled lifetime token aborts the in-flight request.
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
                // Already stopped.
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
                // The loop already logs its own unexpected failure.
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
            var current = State.Peek();
            if (current.Date != date)
            {
                PublishState(new HockeyScoreboardSnapshot
                {
                    Date = date,
                    Status = HockeyScoreboardStatus.Loading,
                });
            }

            ScoreboardRefreshResult result;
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
                result = PublishFailure(exception, cancellationToken);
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

    private Task<ScoreboardRefreshResult> RefreshAsync(DateOnly date, CancellationToken cancellationToken)
    {
        Task<ScoreboardRefreshResult> flight;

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

    private async Task<ScoreboardRefreshResult> RunFlightAsync(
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

    private async Task<ScoreboardRefreshResult> PollAsync(
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var startedAt = _timeProvider.GetUtcNow();

        lock (_stateGate)
        {
            if (startedAt < _nextAllowedUtc)
            {
                return new ScoreboardRefreshResult(State.Peek(), Succeeded: true, RetryAfter: null);
            }

            _nextAllowedUtc = startedAt + HockeyPollingPolicy.MinimumRequestSpacing;
        }

        try
        {
            var response = await _apiClient
                .GetDailyScoresAsync(date, cancellationToken)
                .ConfigureAwait(false);

            var observedAt = _timeProvider.GetUtcNow();
            if (CurrentDate() != date)
            {
                return new ScoreboardRefreshResult(State.Peek(), Succeeded: true, RetryAfter: null);
            }

            var games = BuildGames(response.Games ?? [], observedAt);

            lock (_stateGate)
            {
                _consecutiveFailures = 0;
                _nextAllowedUtc = observedAt + HockeyPollingPolicy.MinimumRequestSpacing;
            }

            var snapshot = new HockeyScoreboardSnapshot
            {
                Date = date,
                Status = HockeyScoreboardStatus.Ok,
                Games = games,
                ObservedAtUtc = observedAt,
            };
            PublishState(snapshot);
            return new ScoreboardRefreshResult(snapshot, Succeeded: true, RetryAfter: null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return PublishFailure(exception, cancellationToken);
        }
    }

    private ScoreboardRefreshResult PublishFailure(
        Exception exception,
        CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        var failedAt = _timeProvider.GetUtcNow();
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

            _nextAllowedUtc = failedAt + backoff;
        }

        var previous = State.Peek();
        var keepPrevious = previous.HasGames
            && previous.Status is HockeyScoreboardStatus.Ok or HockeyScoreboardStatus.Stale;

        var snapshot = new HockeyScoreboardSnapshot
        {
            Date = CurrentDate(),
            Status = keepPrevious ? HockeyScoreboardStatus.Stale : HockeyScoreboardStatus.Unavailable,
            Games = keepPrevious ? previous.Games : [],
            ObservedAtUtc = keepPrevious ? previous.ObservedAtUtc : null,
            ErrorMessage = exception.Message,
        };

        PublishState(snapshot);
        LogRefreshFailed(exception, failures, backoff);
        return new ScoreboardRefreshResult(snapshot, Succeeded: false, RetryAfter: backoff);
    }

    private TimeSpan GetNextDelay(ScoreboardRefreshResult result, DateTimeOffset now)
    {
        if (!result.Succeeded)
        {
            return result.RetryAfter ?? HockeyPollingPolicy.GetBackoff(_consecutiveFailures);
        }

        var snapshot = result.Snapshot;
        if (snapshot.Status == HockeyScoreboardStatus.Loading)
        {
            return HockeyPollingPolicy.MinimumRequestSpacing;
        }

        if (snapshot.Status != HockeyScoreboardStatus.Ok)
        {
            return HockeyPollingPolicy.TerminalInterval;
        }

        if (snapshot.LiveCount > 0)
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

        var routineRefresh = TimeSpan.FromMinutes(30);
        var untilMidnight = NextLocalMidnightDelay(now);
        return untilMidnight < routineRefresh ? untilMidnight : routineRefresh;
    }

    private TimeSpan NextLocalMidnightDelay(DateTimeOffset nowUtc)
    {
        var localNow = TimeZoneInfo.ConvertTime(nowUtc, _timeZone);
        var nextMidnightLocal = DateTime.SpecifyKind(
            localNow.Date.AddDays(1),
            DateTimeKind.Unspecified);
        var nextMidnightUtc = TimeZoneInfo.ConvertTimeToUtc(nextMidnightLocal, _timeZone);
        var delay = nextMidnightUtc - nowUtc.UtcDateTime;
        return delay > TimeSpan.Zero ? delay + TimeSpan.FromSeconds(1) : TimeSpan.FromSeconds(1);
    }

    private List<HockeyScoreboardGame> BuildGames(
        List<NhlScheduleGame> games,
        DateTimeOffset observedAt)
    {
        var rows = new List<HockeyScoreboardGame>(games.Count);

        foreach (var game in games)
        {
            if (game.Id is not { } gameId)
            {
                continue;
            }

            var state = NhlGameStateMapper.Map(game);
            var selection = GameSelection.Resolved(gameId, state, game);
            var formatted = ScoreFormatter.Format(
                selection,
                observedAt,
                _timeZone,
                observedAt,
                _culture);
            var startLocal = game.StartTimeUtc is { } start
                ? TimeZoneInfo.ConvertTime(start, _timeZone).ToString("h:mm tt", _culture)
                : null;
            var isIntermission = formatted.IsIntermission || game.Clock?.InIntermission == true;
            var statusLine = BuildStatusLine(
                state,
                formatted,
                startLocal,
                isIntermission,
                game.PeriodDescriptor);
            var statusText = state.IsLive()
                ? isIntermission
                    ? HockeyStatusLabels.Intermission(game.PeriodDescriptor)
                    : "Live"
                : state == NhlGameState.Final
                    ? "Final"
                    : formatted.Status ?? "Unknown";
            var finalDetail = state == NhlGameState.Final
                ? formatted.Status switch
                {
                    "Final (OT)" => "OT",
                    "Final (SO)" => "SO",
                    _ => null,
                }
                : null;

            rows.Add(new HockeyScoreboardGame
            {
                GameId = gameId,
                AwayAbbreviation = Normalize(game.AwayTeam?.Abbreviation),
                HomeAbbreviation = Normalize(game.HomeTeam?.Abbreviation),
                AwayScore = game.AwayTeam?.Score,
                HomeScore = game.HomeTeam?.Score,
                StatusLine = statusLine,
                StatusText = statusText,
                FinalDetail = finalDetail,
                Period = formatted.Period,
                Clock = formatted.Clock,
                StartTime = startLocal,
                StartTimeUtc = game.StartTimeUtc,
                State = state,
                IsLive = state.IsLive(),
                IsFinal = state == NhlGameState.Final,
                IsScheduled = state is NhlGameState.Scheduled or NhlGameState.PreGame,
                SortRank = state.IsLive() ? 0 : state is NhlGameState.Scheduled or NhlGameState.PreGame ? 1 : state == NhlGameState.Final ? 2 : 3,
            });
        }

        return rows
            .OrderBy(row => row.SortRank)
            .ThenBy(row => row.StartTimeUtc ?? DateTimeOffset.MaxValue)
            .ThenBy(row => row.GameId)
            .ToList();
    }

    private static string BuildStatusLine(
        NhlGameState state,
        FormattedGame formatted,
        string? startLocal,
        bool isIntermission,
        NhlPeriodDescriptor? periodDescriptor)
    {
        if (state.IsLive())
        {
            if (isIntermission)
            {
                return HockeyStatusLabels.Intermission(periodDescriptor);
            }

            var detail = string.Join(
                ' ',
                new[] { formatted.Period, formatted.Clock }
                    .Where(part => !string.IsNullOrWhiteSpace(part)));

            return detail.Length == 0 ? "Live" : $"Live {detail}";
        }

        if (state == NhlGameState.Final)
        {
            return formatted.Status ?? "Final";
        }

        if (state is NhlGameState.Scheduled or NhlGameState.PreGame)
        {
            var status = formatted.Status ?? "Scheduled";
            return string.IsNullOrWhiteSpace(startLocal) ? status : $"{status} · {startLocal}";
        }

        return formatted.Status ?? "Unknown";
    }

    private static string Normalize(string? abbreviation) =>
        string.IsNullOrWhiteSpace(abbreviation)
            ? "TBD"
            : abbreviation.Trim().ToUpperInvariant();

    private void PublishState(HockeyScoreboardSnapshot snapshot)
    {
        State.Value = snapshot;
        SportsState.Value = Map(snapshot);
    }

    private static SportsScoreboardSnapshot Map(HockeyScoreboardSnapshot snapshot) =>
        new()
        {
            SportId = SportsIds.Nhl,
            Date = snapshot.Date,
            Status = snapshot.Status switch
            {
                HockeyScoreboardStatus.Loading => SportsDataStatus.Loading,
                HockeyScoreboardStatus.Ok => SportsDataStatus.Ok,
                HockeyScoreboardStatus.Stale => SportsDataStatus.Stale,
                _ => SportsDataStatus.Unavailable,
            },
            Games = snapshot.Games
                .Select(ToSportGame)
                .ToList(),
            ObservedAtUtc = snapshot.ObservedAtUtc,
            ErrorMessage = snapshot.ErrorMessage,
        };

    private static SportGame ToSportGame(HockeyScoreboardGame game) =>
        new()
        {
            GameKey = game.GameId.ToString(CultureInfo.InvariantCulture),
            SportId = SportsIds.Nhl,
            AwayAbbreviation = game.AwayAbbreviation,
            HomeAbbreviation = game.HomeAbbreviation,
            AwayScore = game.AwayScore,
            HomeScore = game.HomeScore,
            StatusText = game.StatusText,
            StatusLine = game.StatusLine,
            Period = game.Period,
            Clock = game.Clock,
            StartTime = game.StartTime,
            StartTimeUtc = game.StartTimeUtc,
            FinalDetail = game.FinalDetail,
            FinalDetailSuffix = game.FinalDetail is null ? null : $"({game.FinalDetail})",
            IsLive = game.IsLive,
            IsScheduled = game.IsScheduled,
            IsFinal = game.IsFinal,
            SortRank = game.SortRank,
        };

    private DateOnly CurrentDate()
    {
        var local = TimeZoneInfo.ConvertTime(_timeProvider.GetUtcNow(), _timeZone);
        return DateOnly.FromDateTime(local.DateTime);
    }

    private async Task<GameCenterSnapshot> FetchGameCenterAsync(
        string gameKey,
        CancellationToken cancellationToken)
    {
        if (!long.TryParse(gameKey, NumberStyles.Integer, CultureInfo.InvariantCulture, out var gameId))
        {
            throw new FormatException("The NHL game key is not a numeric game id.");
        }

        var game = SportsState.Value.Games.FirstOrDefault(
            item => string.Equals(item.GameKey, gameKey, StringComparison.Ordinal));
        var response = await _apiClient
            .GetPlayByPlayAsync(gameId, cancellationToken)
            .ConfigureAwait(false);
        return GameCenterMappers.MapNhl(response, game, _timeProvider.GetUtcNow());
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

        // The owner (the integration) calls StopAsync; this is only a last-resort cancel.
        lock (_gate)
        {
            _started = false;
            _lifetime?.Cancel();
            _lifetime?.Dispose();
            _lifetime = null;
        }
    }

    private sealed class Lease(HockeyScoreboardService owner) : IDisposable
    {
        private HockeyScoreboardService? _owner = owner;

        public void Dispose()
        {
            Interlocked.Exchange(ref _owner, null)?.Release();
        }
    }

    private sealed record ScoreboardRefreshResult(
        HockeyScoreboardSnapshot Snapshot,
        bool Succeeded,
        TimeSpan? RetryAfter);

    [LoggerMessage(
        EventId = 10,
        Level = LogLevel.Warning,
        Message = "The daily scoreboard polling loop stopped unexpectedly.")]
    private partial void LogLoopStopped(Exception exception);

    [LoggerMessage(
        EventId = 11,
        Level = LogLevel.Warning,
        Message = "Unexpected failure while polling the daily NHL scoreboard.")]
    private partial void LogUnexpectedPollFailure(Exception exception);

    [LoggerMessage(
        EventId = 12,
        Level = LogLevel.Warning,
        Message = "Daily NHL scoreboard refresh failed; {FailureCount} consecutive failure(s), next attempt in {RetryAfter}.")]
    private partial void LogRefreshFailed(Exception exception, int failureCount, TimeSpan retryAfter);
}
