using System.Globalization;
using HockeyLiveScores.Runtime;
using HockeyLiveScores.Soccer;
using HockeyLiveScores.Soccer.Models;
using MacroDeck.Ui.Runtime;
using Microsoft.Extensions.Logging;

namespace HockeyLiveScores.Sports;

/// <summary>
/// Competition-aware Soccer provider. One instance owns every competition/season snapshot, team
/// catalog and lease; widgets and the Sports Center never perform HTTP. OpenLigaDB has no explicit
/// live flag or clock, so active matches are reported as "In progress", never "LIVE".
/// </summary>
public sealed partial class SoccerScoreboardService : ISoccerScoreboardService, IGameCenterProvider, ITeamScheduleProvider, IDisposable
{
    private static readonly TimeSpan CatalogTtl = TimeSpan.FromHours(6);

    private static readonly TimeSpan CatalogRetry = TimeSpan.FromMinutes(5);

    private static readonly TimeSpan TeamsTtl = TimeSpan.FromHours(6);

    private static readonly TimeSpan LiveInterval = TimeSpan.FromSeconds(45);

    private static readonly TimeSpan LiveJitter = TimeSpan.FromSeconds(10);

    private static readonly TimeSpan StartingSoonInterval = TimeSpan.FromMinutes(2);

    private static readonly TimeSpan ScheduledInterval = TimeSpan.FromMinutes(15);

    private static readonly TimeSpan IdleWake = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan DueWake = TimeSpan.FromSeconds(1);

    private static readonly TimeSpan MaxRetryAfter = TimeSpan.FromHours(1);

    private readonly ISoccerApiClient _apiClient;
    private readonly TimeProvider _timeProvider;
    private readonly TimeZoneInfo _timeZone;
    private readonly CultureInfo _culture;
    private readonly ILogger<SoccerScoreboardService> _logger;
    private readonly GameCenterPoller _gameCenter;

    private readonly object _gate = new();
    private readonly object _catalogGate = new();
    private readonly Dictionary<string, CompetitionEntry> _entries =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly UiState<SoccerCatalogSnapshot> _catalogState =
        new(new SoccerCatalogSnapshot());

    private Task? _catalogFlight;
    private DateTimeOffset? _catalogLoadedAt;
    private DateTimeOffset? _catalogFailedAt;
    private int _wakePending;

    private bool _started;
    private CancellationTokenSource? _lifetime;
    private CancellationTokenSource? _serviceLifetime;
    private Task? _loop;
    private TaskCompletionSource _wake = NewWake();

    public SoccerScoreboardService(
        ISoccerApiClient apiClient,
        TimeProvider timeProvider,
        TimeZoneInfo timeZone,
        CultureInfo culture,
        ILogger<SoccerScoreboardService> logger)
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
    }

    public string SportId => SportsIds.Soccer;

    public string DisplayName => "Soccer";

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
        var competition = ResolveCompetition(competitionId, season);
        var entry = GetOrCreateEntry(competition);
        UpdateEntryCompetition(entry, competition);
        await EnsureTeamsAsync(entry, cancellationToken).ConfigureAwait(false);
        await EnsureSeasonAsync(entry, cancellationToken).ConfigureAwait(false);

        var now = _timeProvider.GetUtcNow();
        List<SoccerMatchDto> matches;
        lock (entry.Gate)
        {
            matches = entry.MatchesByGroup.Values.SelectMany(group => group).ToList();
        }

        var unique = new Dictionary<long, SoccerMatchDto>();
        foreach (var match in matches)
        {
            if (match.MatchId is { } matchId)
            {
                unique[matchId] = match;
            }
        }

        var rows = new List<TeamScheduleGame>();
        foreach (var match in unique.Values)
        {
            if (match.MatchId is not { } matchId)
            {
                continue;
            }

            var team1 = TeamKey(match.Team1);
            var team2 = TeamKey(match.Team2);
            if (!string.Equals(team1, teamAbbreviation, StringComparison.Ordinal)
                && !string.Equals(team2, teamAbbreviation, StringComparison.Ordinal))
            {
                continue;
            }

            var startUtc = ParseUtc(match.MatchDateTimeUtc);
            if (startUtc is null)
            {
                continue;
            }

            var game = BuildGame(entry, match, matchId, startUtc.Value, now);
            var isHome = string.Equals(team1, teamAbbreviation, StringComparison.Ordinal);
            var opponent = isHome ? team2 : team1;
            var opponentName = isHome
                ? Clean(match.Team2?.TeamName)
                : Clean(match.Team1?.TeamName);
            var teamScore = isHome ? game.HomeScore : game.AwayScore;
            var opponentScore = isHome ? game.AwayScore : game.HomeScore;
            rows.Add(new TeamScheduleGame
            {
                Game = game,
                TeamAbbreviation = teamAbbreviation,
                IsHome = isHome,
                OpponentAbbreviation = opponent,
                OpponentName = opponentName,
                TeamScore = teamScore,
                OpponentScore = opponentScore,
                Result = game.IsFinal
                    ? TeamScheduleClassifier.ResultFor(teamScore, opponentScore)
                    : null,
                StartTimeLocal = game.StartTime,
            });
        }

        var team = entry.TeamsState.Value.FirstOrDefault(candidate =>
            string.Equals(candidate.Abbreviation, teamAbbreviation, StringComparison.Ordinal));
        return TeamScheduleClassifier.Classify(
            SportId,
            teamAbbreviation,
            team?.Name,
            rows,
            now,
            $"OpenLigaDB {competition.CompetitionName} {competition.Season}");
    }

    public UiState<SoccerCatalogSnapshot> CatalogState => _catalogState;

    public IReadOnlyList<SportCompetition> Competitions
    {
        get
        {
            var snapshot = _catalogState.Peek();
            return snapshot.Competitions.Count > 0
                ? snapshot.Competitions
                : SoccerCompetitionCatalog.BuildFallback(CurrentSeason());
        }
    }

    /// <summary>Fallback view used by the generic registry only; Soccer consumers use StateFor.</summary>
    public UiState<SportsScoreboardSnapshot> SportsState =>
        StateFor(SoccerCompetitionCatalog.DefaultCompetitionId, null);

    /// <summary>Fallback view used by the generic registry only; Soccer consumers use TeamsFor.</summary>
    public IReadOnlyList<SportTeam> Teams =>
        TeamsFor(SoccerCompetitionCatalog.DefaultCompetitionId, null);

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        CancellationToken serviceToken;
        lock (_gate)
        {
            _started = true;
            _serviceLifetime ??= new CancellationTokenSource();
            serviceToken = _serviceLifetime.Token;

            var now = _timeProvider.GetUtcNow();
            foreach (var entry in _entries.Values)
            {
                lock (entry.Gate)
                {
                    entry.ConsecutiveFailures = 0;
                    entry.NextPollUtc = now;
                }
            }

            if (_entries.Values.Any(entry => entry.Consumers > 0))
            {
                EnsureLoopLocked();
            }
        }

        _ = ObserveCatalogAsync(serviceToken);
        Signal();
        return Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        Task? loop;
        CancellationTokenSource? lifetime;
        CancellationTokenSource? serviceLifetime;
        lock (_gate)
        {
            _started = false;
            loop = _loop;
            _loop = null;
            lifetime = _lifetime;
            _lifetime = null;
            serviceLifetime = _serviceLifetime;
            _serviceLifetime = null;
        }

        Cancel(serviceLifetime);
        Cancel(lifetime);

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

        serviceLifetime?.Dispose();
        lifetime?.Dispose();
        Signal();
    }

    public IDisposable Acquire() =>
        Acquire(SoccerCompetitionCatalog.DefaultCompetitionId, null);

    public IDisposable Acquire(string competitionId, int? season)
    {
        var competition = ResolveCompetition(competitionId, season);
        var entry = GetOrCreateEntry(competition);

        lock (_gate)
        {
            var first = entry.Consumers == 0;
            entry.Consumers++;
            if (first)
            {
                lock (entry.Gate)
                {
                    entry.ConsecutiveFailures = 0;
                    entry.NextPollUtc = _timeProvider.GetUtcNow();
                }
            }

            if (_started)
            {
                EnsureLoopLocked();
            }
        }

        Signal();
        RequestTeams(competition.CompetitionId, competition.Season);
        return new Lease(this, entry);
    }

    public SportCompetition ResolveCompetition(string? competitionId, int? season)
    {
        var requestedSeason = SoccerCompetitionCatalog.NormalizeSeason(
            season,
            _timeProvider.GetUtcNow(),
            _timeZone);
        var competitions = _catalogState.Peek().Competitions;
        if (competitions.Count > 0)
        {
            return competitions.FirstOrDefault(candidate => string.Equals(
                       candidate.CompetitionId,
                       competitionId,
                       StringComparison.OrdinalIgnoreCase)
                       && candidate.Season == requestedSeason)
                ?? competitions.FirstOrDefault(candidate => string.Equals(
                    candidate.CompetitionId,
                    competitionId,
                    StringComparison.OrdinalIgnoreCase))
                ?? competitions.FirstOrDefault(candidate => candidate.Season == requestedSeason)
                ?? competitions[0];
        }

        var normalized = SoccerCompetitionCatalog.NormalizeCompetitionId(competitionId);
        var fallback = SoccerCompetitionCatalog.BuildFallback(requestedSeason);
        return fallback.FirstOrDefault(candidate => string.Equals(
                   candidate.CompetitionId,
                   normalized,
                   StringComparison.OrdinalIgnoreCase))
            ?? fallback.First(candidate => string.Equals(
                candidate.CompetitionId,
                SoccerCompetitionCatalog.DefaultCompetitionId,
                StringComparison.OrdinalIgnoreCase));
    }

    public IReadOnlyList<SportTeam> TeamsFor(string competitionId, int? season)
    {
        var competition = ResolveCompetition(competitionId, season);
        return GetOrCreateEntry(competition).TeamsState.Value;
    }

    public string? TeamsError(string competitionId, int? season)
    {
        var competition = ResolveCompetition(competitionId, season);
        var entry = GetOrCreateEntry(competition);
        return entry.TeamsState.Peek().Count == 0 ? entry.TeamsError : null;
    }

    public UiState<SportsScoreboardSnapshot> StateFor(string competitionId, int? season)
    {
        var competition = ResolveCompetition(competitionId, season);
        return GetOrCreateEntry(competition).State;
    }

    public void RequestTeams(string competitionId, int? season)
    {
        var competition = ResolveCompetition(competitionId, season);
        var entry = GetOrCreateEntry(competition);
        CancellationToken token;
        lock (_gate)
        {
            token = _serviceLifetime?.Token ?? CancellationToken.None;
        }

        _ = ObserveTeamsAsync(entry, token);
    }

    public Task EnsureCatalogAsync(CancellationToken cancellationToken = default)
    {
        Task flight;
        lock (_catalogGate)
        {
            if (IsCatalogFresh())
            {
                return Task.CompletedTask;
            }

            _catalogFlight ??= LoadCatalogAsync(cancellationToken);
            flight = _catalogFlight;
        }

        return flight.WaitAsync(cancellationToken);
    }

    private bool IsCatalogFresh()
    {
        var now = _timeProvider.GetUtcNow();
        if (_catalogLoadedAt is { } loaded && now - loaded < CatalogTtl)
        {
            return true;
        }

        return _catalogFailedAt is { } failed
            && now - failed < CatalogRetry;
    }

    private static TaskCompletionSource NewWake() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private void Signal()
    {
        Interlocked.Exchange(ref _wakePending, 1);
        var previous = Interlocked.Exchange(ref _wake, NewWake());
        previous.TrySetResult();
    }

    private static void Cancel(CancellationTokenSource? source)
    {
        if (source is null)
        {
            return;
        }

        try
        {
            source.Cancel();
        }
        catch (ObjectDisposedException)
        {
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
            // Drain every competition that is due. A competition acquired while another one is
            // being polled is picked up in the same wake instead of waiting for the next interval.
            while (true)
            {
                List<CompetitionEntry> due;
                var now = _timeProvider.GetUtcNow();
                lock (_gate)
                {
                    due = _entries.Values
                        .Where(entry => entry.Consumers > 0)
                        .Where(entry => entry.NextPollUtc <= now)
                        .ToList();
                }

                if (due.Count == 0)
                {
                    break;
                }

                foreach (var entry in due)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        return;
                    }

                    try
                    {
                        await PollEntryAsync(entry, cancellationToken).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        return;
                    }
                    catch (Exception exception)
                    {
                        LogUnexpectedPollFailure(exception, entry.CompetitionId);
                        PublishFailure(entry, exception);
                    }
                }
            }

            try
            {
                await WaitForWakeAsync(ComputeLoopDelay(), cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
        }
    }

    private TimeSpan ComputeLoopDelay()
    {
        lock (_gate)
        {
            var active = _entries.Values
                .Where(entry => entry.Consumers > 0)
                .ToList();
            if (active.Count == 0)
            {
                return IdleWake;
            }

            var now = _timeProvider.GetUtcNow();
            var next = active.Min(entry => entry.NextPollUtc);
            var delay = next - now;
            return delay <= TimeSpan.Zero ? DueWake : delay;
        }
    }

    private async Task WaitForWakeAsync(TimeSpan delay, CancellationToken cancellationToken)
    {
        var wake = Volatile.Read(ref _wake);
        if (Interlocked.Exchange(ref _wakePending, 0) == 1)
        {
            return;
        }

        var delayTask = Task.Delay(delay, _timeProvider, cancellationToken);
        await Task.WhenAny(delayTask, wake.Task).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
    }

    private async Task PollEntryAsync(CompetitionEntry entry, CancellationToken cancellationToken)
    {
        await EnsureCatalogAsync(cancellationToken).ConfigureAwait(false);

        var competition = ResolveCompetition(entry.CompetitionId, entry.Season);
        UpdateEntryCompetition(entry, competition);

        await EnsureTeamsAsync(entry, cancellationToken).ConfigureAwait(false);
        await EnsureSeasonAsync(entry, cancellationToken).ConfigureAwait(false);

        var today = CurrentDate();
        var groups = GroupsForDate(entry, today);
        foreach (var groupId in groups)
        {
            string? lastChange;
            try
            {
                lastChange = await _apiClient
                    .GetLastChangeAsync(
                        entry.ProviderShortcut,
                        entry.Season,
                        groupId,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            string? cachedChange;
            lock (entry.Gate)
            {
                entry.LastChangeByGroup.TryGetValue(groupId, out cachedChange);
            }

            if (string.Equals(lastChange, cachedChange, StringComparison.Ordinal))
            {
                continue;
            }

            var groupMatches = await _apiClient
                .GetMatchesAsync(entry.ProviderShortcut, entry.Season, groupId, cancellationToken)
                .ConfigureAwait(false);
            lock (entry.Gate)
            {
                entry.MatchesByGroup[groupId] = groupMatches.ToList();
                entry.LastChangeByGroup[groupId] = lastChange;
            }
        }

        var now = _timeProvider.GetUtcNow();
        var snapshot = new SportsScoreboardSnapshot
        {
            SportId = SportId,
            Date = today,
            Status = SportsDataStatus.Ok,
            Games = BuildGames(entry, today, now),
            ObservedAtUtc = now,
            CompetitionId = entry.CompetitionId,
            CompetitionName = entry.CompetitionName,
            Season = entry.Season,
        };

        entry.State.Value = snapshot;
        lock (entry.Gate)
        {
            entry.ConsecutiveFailures = 0;
            entry.NextPollUtc = ComputeNextPoll(entry, snapshot, now);
        }
    }

    private async Task ObserveCatalogAsync(CancellationToken cancellationToken)
    {
        try
        {
            await EnsureCatalogAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task ObserveTeamsAsync(CompetitionEntry entry, CancellationToken cancellationToken)
    {
        try
        {
            await EnsureTeamsAsync(entry, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task LoadCatalogAsync(CancellationToken cancellationToken)
    {
        await Task.Yield();
        var currentSeason = CurrentSeason();
        try
        {
            var (competitions, season) = await LoadCompetitionsAsync(
                    currentSeason,
                    cancellationToken)
                .ConfigureAwait(false);

            _catalogLoadedAt = _timeProvider.GetUtcNow();
            _catalogFailedAt = null;
            _catalogState.Value = competitions.Count > 0
                ? new SoccerCatalogSnapshot
                {
                    Season = season,
                    Status = SportsDataStatus.Ok,
                    Competitions = competitions,
                }
                : new SoccerCatalogSnapshot
                {
                    Season = season,
                    Status = SportsDataStatus.Unavailable,
                    Competitions = [],
                    ErrorMessage = "No supported competitions were found for the current season.",
                };

            UpdateEntriesFromCatalog(competitions);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _catalogFailedAt = _timeProvider.GetUtcNow();
            var previous = _catalogState.Peek();
            _catalogState.Value = new SoccerCatalogSnapshot
            {
                Season = previous.Season == 0 ? currentSeason : previous.Season,
                Status = previous.Competitions.Count > 0
                    ? SportsDataStatus.Stale
                    : SportsDataStatus.Unavailable,
                Competitions = previous.Competitions,
                ErrorMessage = exception.Message,
            };
            LogCatalogFailed(exception);
        }
        finally
        {
            lock (_catalogGate)
            {
                _catalogFlight = null;
            }
        }
    }

    private async Task<(IReadOnlyList<SportCompetition> Competitions, int Season)> LoadCompetitionsAsync(
        int currentSeason,
        CancellationToken cancellationToken)
    {
        var leagues = await _apiClient
            .GetAvailableLeaguesAsync(currentSeason, cancellationToken)
            .ConfigureAwait(false);
        var competitions = BuildCompetitions(leagues, currentSeason);
        if (competitions.Count > 0)
        {
            return (competitions, currentSeason);
        }

        var previousSeason = currentSeason - 1;
        var previousLeagues = await _apiClient
            .GetAvailableLeaguesAsync(previousSeason, cancellationToken)
            .ConfigureAwait(false);
        return (BuildCompetitions(previousLeagues, previousSeason), previousSeason);
    }

    private static List<SportCompetition> BuildCompetitions(
        IReadOnlyList<SoccerLeagueDto> leagues,
        int season)
    {
        var result = new List<SportCompetition>(SoccerCompetitionCatalog.Supported.Count);
        foreach (var definition in SoccerCompetitionCatalog.Supported)
        {
            var league = FindLeague(leagues, definition, season);
            if (league?.LeagueShortcut is not { Length: > 0 } shortcut)
            {
                continue;
            }

            result.Add(new SportCompetition
            {
                CompetitionId = definition.CompetitionId,
                CompetitionName = definition.CompetitionName,
                CountryOrRegion = definition.CountryOrRegion,
                Provider = SoccerCompetitionCatalog.Provider,
                ProviderShortcut = shortcut,
                Season = season,
                SupportedCapabilities = SoccerCompetitionCatalog.Capabilities,
            });
        }

        return result;
    }

    private static SoccerLeagueDto? FindLeague(
        IReadOnlyList<SoccerLeagueDto> leagues,
        SoccerCompetitionDefinition definition,
        int season)
    {
        var seasonText = season.ToString(CultureInfo.InvariantCulture);
        var candidates = leagues
            .Where(league => league.LeagueId is > 0)
            .Where(league => !string.IsNullOrWhiteSpace(league.LeagueShortcut))
            .Where(IsFootball)
            .Where(league => string.IsNullOrWhiteSpace(league.LeagueSeason)
                || string.Equals(league.LeagueSeason, seasonText, StringComparison.Ordinal))
            .ToList();

        foreach (var prefix in definition.ShortcutPrefixes)
        {
            var exact = candidates.FirstOrDefault(league => string.Equals(
                league.LeagueShortcut,
                prefix,
                StringComparison.OrdinalIgnoreCase));
            if (exact is not null)
            {
                return exact;
            }
        }

        foreach (var prefix in definition.ShortcutPrefixes)
        {
            var prefixed = candidates.FirstOrDefault(league =>
                league.LeagueShortcut!.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && !IsExcluded(league.LeagueName));
            if (prefixed is not null)
            {
                return prefixed;
            }
        }

        foreach (var fragment in definition.NameFragments)
        {
            var named = candidates.FirstOrDefault(league =>
                league.LeagueName?.Contains(fragment, StringComparison.OrdinalIgnoreCase) == true
                && !IsExcluded(league.LeagueName));
            if (named is not null)
            {
                return named;
            }
        }

        return null;
    }

    private static bool IsFootball(SoccerLeagueDto league) =>
        league.Sport is null
        || league.Sport.SportId == 1
        || (league.Sport.SportName?.Contains("Fußball", StringComparison.OrdinalIgnoreCase) ?? false)
        || (league.Sport.SportName?.Contains("Fussball", StringComparison.OrdinalIgnoreCase) ?? false)
        || (league.Sport.SportName?.Contains("Football", StringComparison.OrdinalIgnoreCase) ?? false);

    private static bool IsExcluded(string? name) =>
        name?.Contains("Test", StringComparison.OrdinalIgnoreCase) == true
        || name?.Contains("Frauen", StringComparison.OrdinalIgnoreCase) == true
        || name?.Contains("Women", StringComparison.OrdinalIgnoreCase) == true
        || name?.Contains("Claude", StringComparison.OrdinalIgnoreCase) == true;

    private void UpdateEntriesFromCatalog(IReadOnlyList<SportCompetition> competitions)
    {
        List<CompetitionEntry> entries;
        lock (_gate)
        {
            entries = _entries.Values.ToList();
        }

        foreach (var entry in entries)
        {
            var competition = competitions.FirstOrDefault(candidate =>
                    string.Equals(
                        candidate.CompetitionId,
                        entry.CompetitionId,
                        StringComparison.OrdinalIgnoreCase)
                    && candidate.Season == entry.Season)
                ?? competitions.FirstOrDefault(candidate => string.Equals(
                    candidate.CompetitionId,
                    entry.CompetitionId,
                    StringComparison.OrdinalIgnoreCase));
            if (competition is not null)
            {
                UpdateEntryCompetition(entry, competition);
            }
        }
    }

    private void UpdateEntryCompetition(CompetitionEntry entry, SportCompetition competition)
    {
        lock (entry.Gate)
        {
            entry.CompetitionName = competition.CompetitionName;
            if (string.Equals(
                entry.ProviderShortcut,
                competition.ProviderShortcut,
                StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            entry.ProviderShortcut = competition.ProviderShortcut;
            entry.SeasonLoaded = false;
            entry.SeasonLoadedDate = default;
            entry.TeamsLoaded = false;
            entry.TeamsLoadedAt = default;
            entry.TeamsState.Value = [];
            entry.MatchesByGroup.Clear();
            entry.LastChangeByGroup.Clear();
            entry.NextPollUtc = _timeProvider.GetUtcNow();
        }
    }

    private Task EnsureTeamsAsync(CompetitionEntry entry, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        lock (entry.Gate)
        {
            if (entry.TeamsLoaded && now - entry.TeamsLoadedAt < TeamsTtl)
            {
                return Task.CompletedTask;
            }

            entry.TeamsFlight ??= LoadTeamsAsync(entry, cancellationToken);
            return entry.TeamsFlight;
        }
    }

    private async Task LoadTeamsAsync(CompetitionEntry entry, CancellationToken cancellationToken)
    {
        await Task.Yield();
        try
        {
            var teams = await _apiClient
                .GetAvailableTeamsAsync(
                    entry.ProviderShortcut,
                    entry.Season,
                    cancellationToken)
                .ConfigureAwait(false);

            var mapped = teams
                .Where(team => team.TeamId is > 0 && !string.IsNullOrWhiteSpace(team.TeamName))
                .GroupBy(team => team.TeamId!.Value)
                .Select(group => group.First())
                .Select(team => new SportTeam(
                    team.TeamId!.Value.ToString(CultureInfo.InvariantCulture),
                    team.TeamName!.Trim())
                {
                    ShortName = Clean(team.ShortName) ?? team.TeamName!.Trim(),
                })
                .OrderBy(team => team.Name, StringComparer.CurrentCulture)
                .ToList();

            entry.TeamsState.Value = mapped;
            lock (entry.Gate)
            {
                entry.TeamsLoaded = true;
                entry.TeamsLoadedAt = _timeProvider.GetUtcNow();
                entry.TeamsError = null;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            lock (entry.Gate)
            {
                if (entry.TeamsState.Peek().Count == 0)
                {
                    entry.TeamsError = exception.Message;
                }
            }

            LogTeamsFailed(exception, entry.CompetitionId);
        }
        finally
        {
            lock (entry.Gate)
            {
                entry.TeamsFlight = null;
            }
        }
    }

    private Task EnsureSeasonAsync(CompetitionEntry entry, CancellationToken cancellationToken)
    {
        var today = CurrentDate();
        lock (entry.Gate)
        {
            if (entry.SeasonLoaded && entry.SeasonLoadedDate == today)
            {
                return Task.CompletedTask;
            }

            entry.SeasonFlight ??= LoadSeasonAsync(entry, today, cancellationToken);
            return entry.SeasonFlight;
        }
    }

    private async Task LoadSeasonAsync(
        CompetitionEntry entry,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        await Task.Yield();
        try
        {
            var matches = await _apiClient
                .GetMatchesAsync(entry.ProviderShortcut, entry.Season, cancellationToken)
                .ConfigureAwait(false);

            var groups = new Dictionary<int, List<SoccerMatchDto>>();
            foreach (var match in matches)
            {
                var groupId = match.Group?.GroupOrderId ?? 0;
                if (!groups.TryGetValue(groupId, out var list))
                {
                    list = [];
                    groups[groupId] = list;
                }

                list.Add(match);
            }

            var changes = new Dictionary<int, string?>();
            foreach (var (groupId, groupMatches) in groups)
            {
                changes[groupId] = groupMatches
                    .Select(match => match.LastUpdateDateTime)
                    .Where(value => !string.IsNullOrWhiteSpace(value))
                    .OrderByDescending(value => value, StringComparer.Ordinal)
                    .FirstOrDefault();
            }

            lock (entry.Gate)
            {
                entry.MatchesByGroup = groups;
                entry.LastChangeByGroup = changes;
                entry.SeasonLoaded = true;
                entry.SeasonLoadedDate = today;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        finally
        {
            lock (entry.Gate)
            {
                entry.SeasonFlight = null;
            }
        }
    }

    private List<int> GroupsForDate(CompetitionEntry entry, DateOnly date)
    {
        List<int> groups = [];
        lock (entry.Gate)
        {
            foreach (var (groupId, matches) in entry.MatchesByGroup)
            {
                if (groupId > 0 && matches.Any(match => MatchDate(match) == date))
                {
                    groups.Add(groupId);
                }
            }
        }

        return groups;
    }

    private List<SportGame> BuildGames(
        CompetitionEntry entry,
        DateOnly date,
        DateTimeOffset now)
    {
        List<SoccerMatchDto> matches;
        lock (entry.Gate)
        {
            matches = entry.MatchesByGroup.Values.SelectMany(group => group).ToList();
        }

        var unique = new Dictionary<long, SoccerMatchDto>();
        foreach (var match in matches)
        {
            if (match.MatchId is { } matchId)
            {
                unique[matchId] = match;
            }
        }

        var rows = new List<SportGame>(unique.Count);
        foreach (var match in unique.Values)
        {
            if (match.MatchId is not { } matchId)
            {
                continue;
            }

            var startUtc = ParseUtc(match.MatchDateTimeUtc);
            if (startUtc is null || LocalDate(startUtc.Value) != date)
            {
                continue;
            }

            rows.Add(BuildGame(entry, match, matchId, startUtc.Value, now));
        }

        return rows
            .OrderBy(row => row.SortRank)
            .ThenBy(row => row.StartTimeUtc ?? DateTimeOffset.MaxValue)
            .ThenBy(row => row.GameKey, StringComparer.Ordinal)
            .ToList();
    }

    private SportGame BuildGame(
        CompetitionEntry entry,
        SoccerMatchDto match,
        long matchId,
        DateTimeOffset startUtc,
        DateTimeOffset now)
    {
        var results = match.MatchResults ?? [];
        var half = SelectResult(results, "HalfTime", 1);
        var after90 = SelectResult(results, "After90Minutes", 2);
        var afterEt = SelectResult(results, "AfterExtraTime", 4);
        var pens = SelectResult(results, "AfterPenalties", 5);

        var finished = match.MatchIsFinished == true;
        var started = startUtc <= now;
        var hasEvidence = half is not null
            || after90 is not null
            || afterEt is not null
            || pens is not null
            || (match.Goals?.Any(goal => goal.MatchMinute is not null
                || !string.IsNullOrWhiteSpace(goal.GoalGetterName)) ?? false);

        var isScheduled = !finished && !started;
        var isInProgress = !finished && started && hasEvidence;
        var isFinal = finished;
        var statusText = isFinal
            ? "Final"
            : isInProgress
                ? "In progress"
                : isScheduled
                    ? "Scheduled"
                    : "Awaiting update";

        var main = afterEt ?? after90 ?? half;
        int? homeScore = null;
        int? awayScore = null;
        if (!isScheduled && main is not null && !(isInProgress && afterEt is null && after90 is null))
        {
            // A half-time score is not presented as the current score while the match is active.
            homeScore = main.PointsTeam1;
            awayScore = main.PointsTeam2;
        }

        var situation = BuildSituation(isInProgress, half, match.Goals);
        var finalDetail = BuildFinalDetail(isFinal, after90, afterEt, pens, half);
        var startTime = TimeZoneInfo
            .ConvertTime(startUtc, _timeZone)
            .ToString("h:mm tt", _culture);
        var statusLine = BuildStatusLine(
            statusText,
            situation,
            startTime,
            finalDetail,
            isInProgress,
            isScheduled,
            isFinal);

        return new SportGame
        {
            GameKey = matchId.ToString(CultureInfo.InvariantCulture),
            SportId = SportId,
            AwayAbbreviation = TeamKey(match.Team2),
            HomeAbbreviation = TeamKey(match.Team1),
            AwayName = Clean(match.Team2?.TeamName),
            HomeName = Clean(match.Team1?.TeamName),
            AwayShortName = Clean(match.Team2?.ShortName) ?? Clean(match.Team2?.TeamName),
            HomeShortName = Clean(match.Team1?.ShortName) ?? Clean(match.Team1?.TeamName),
            AwayScore = awayScore,
            HomeScore = homeScore,
            StatusText = statusText,
            StatusLine = statusLine,
            StartTime = startTime,
            StartTimeUtc = startUtc,
            FinalDetail = finalDetail,
            FinalDetailSuffix = finalDetail is null ? null : $"({finalDetail})",
            SituationLine = situation,
            Soccer = BuildDetails(entry, match, half, after90, afterEt, pens),
            IsLive = false,
            IsInProgress = isInProgress,
            IsScheduled = isScheduled,
            IsFinal = isFinal,
            SortRank = isInProgress ? 0 : isScheduled ? 1 : isFinal ? 2 : 3,
        };
    }

    private static SoccerMatchDetails BuildDetails(
        CompetitionEntry entry,
        SoccerMatchDto match,
        SoccerResultDto? half,
        SoccerResultDto? after90,
        SoccerResultDto? afterEt,
        SoccerResultDto? pens) =>
        new()
        {
            CompetitionName = entry.CompetitionName,
            Season = entry.Season,
            MatchdayOrGroup = Clean(match.Group?.GroupName),
            HalfTimeHome = half?.PointsTeam1,
            HalfTimeAway = half?.PointsTeam2,
            FullTimeHome = after90?.PointsTeam1,
            FullTimeAway = after90?.PointsTeam2,
            ExtraTimeHome = afterEt?.PointsTeam1,
            ExtraTimeAway = afterEt?.PointsTeam2,
            PenaltyHome = pens?.PointsTeam1,
            PenaltyAway = pens?.PointsTeam2,
            HasHalfTime = half is not null,
            HasFullTime = after90 is not null,
            HasExtraTime = afterEt is not null,
            HasPenalties = pens is not null,
            Goals = (match.Goals ?? [])
                .Select(goal => new SoccerGoal
                {
                    GoalId = goal.GoalId,
                    Minute = goal.MatchMinute,
                    Scorer = Clean(goal.GoalGetterName),
                    ScoringTeamId = goal.ScoringTeamId,
                    HomeScore = goal.ScoreTeam1,
                    AwayScore = goal.ScoreTeam2,
                    IsPenalty = goal.IsPenalty == true,
                    IsOwnGoal = goal.IsOwnGoal == true,
                    IsExtraTime = goal.IsOvertime == true,
                    Comment = Clean(goal.Comment),
                })
                .ToList(),
        };

    private static SoccerResultDto? SelectResult(
        IReadOnlyList<SoccerResultDto> results,
        string kind,
        int typeId)
    {
        SoccerResultDto? best = null;
        foreach (var result in results)
        {
            var matches = string.Equals(result.ResultTypeKind, kind, StringComparison.OrdinalIgnoreCase)
                || (string.IsNullOrWhiteSpace(result.ResultTypeKind) && result.ResultTypeId == typeId);
            if (!matches)
            {
                continue;
            }

            if (best is null || (result.ResultOrderId ?? 0) >= (best.ResultOrderId ?? 0))
            {
                best = result;
            }
        }

        return best;
    }

    private static string? BuildSituation(
        bool isInProgress,
        SoccerResultDto? half,
        List<SoccerGoalDto>? goals)
    {
        if (!isInProgress)
        {
            return null;
        }

        if (half?.PointsTeam1 is { } home && half.PointsTeam2 is { } away)
        {
            return $"HT {home}–{away}";
        }

        var goal = goals?
            .Where(item => !string.IsNullOrWhiteSpace(item.GoalGetterName)
                || item.MatchMinute is not null)
            .OrderByDescending(item => item.MatchMinute ?? -1)
            .FirstOrDefault();
        if (goal is null)
        {
            return null;
        }

        var scorer = Clean(goal.GoalGetterName);
        if (goal.MatchMinute is { } minute && scorer is not null)
        {
            return $"Goal {minute}' {scorer}";
        }

        if (goal.MatchMinute is { } minuteOnly)
        {
            return $"Goal {minuteOnly}'";
        }

        return scorer is null ? null : $"Goal {scorer}";
    }

    private static string? BuildFinalDetail(
        bool isFinal,
        SoccerResultDto? after90,
        SoccerResultDto? afterEt,
        SoccerResultDto? pens,
        SoccerResultDto? half)
    {
        if (!isFinal)
        {
            return null;
        }

        if (pens?.PointsTeam1 is { } home && pens.PointsTeam2 is { } away)
        {
            return $"pens {home}–{away}";
        }

        if (afterEt is not null)
        {
            return "AET";
        }

        if (after90 is not null)
        {
            return null;
        }

        return half is not null ? "HT" : null;
    }

    private static string BuildStatusLine(
        string statusText,
        string? situation,
        string? startTime,
        string? finalDetail,
        bool isInProgress,
        bool isScheduled,
        bool isFinal)
    {
        if (isInProgress && !string.IsNullOrWhiteSpace(situation))
        {
            return $"{statusText} · {situation}";
        }

        if (isScheduled && !string.IsNullOrWhiteSpace(startTime))
        {
            return $"{statusText} · {startTime}";
        }

        if (isFinal && !string.IsNullOrWhiteSpace(finalDetail))
        {
            return $"{statusText} ({finalDetail})";
        }

        return statusText;
    }

    private void PublishFailure(CompetitionEntry entry, Exception exception)
    {
        var now = _timeProvider.GetUtcNow();
        int failures;
        TimeSpan backoff;
        lock (entry.Gate)
        {
            failures = ++entry.ConsecutiveFailures;
            backoff = HockeyPollingPolicy.GetBackoff(failures);
            if (exception is SoccerApiException { RetryAfter: { } retryAfter })
            {
                if (retryAfter > MaxRetryAfter)
                {
                    retryAfter = MaxRetryAfter;
                }

                if (retryAfter > backoff)
                {
                    backoff = retryAfter;
                }
            }

            entry.NextPollUtc = now + backoff;
        }

        var previous = entry.State.Peek();
        var today = CurrentDate();
        var keepPrevious = previous.HasGames
            && previous.Date == today
            && previous.Status is SportsDataStatus.Ok or SportsDataStatus.Stale;
        entry.State.Value = new SportsScoreboardSnapshot
        {
            SportId = SportId,
            Date = today,
            Status = keepPrevious ? SportsDataStatus.Stale : SportsDataStatus.Unavailable,
            Games = keepPrevious ? previous.Games : [],
            ObservedAtUtc = keepPrevious ? previous.ObservedAtUtc : null,
            ErrorMessage = exception.Message,
            CompetitionId = entry.CompetitionId,
            CompetitionName = entry.CompetitionName,
            Season = entry.Season,
        };
        LogRefreshFailed(exception, entry.CompetitionId, failures, backoff);
    }

    private DateTimeOffset ComputeNextPoll(
        CompetitionEntry entry,
        SportsScoreboardSnapshot snapshot,
        DateTimeOffset now)
    {
        if (snapshot.Games.Any(game => game.IsLive || game.IsInProgress))
        {
            return now + LiveInterval + Jitter(entry);
        }

        if (snapshot.Games.Any(game => game.IsScheduled
            && game.StartTimeUtc is { } start
            && start - now <= TimeSpan.FromHours(1)))
        {
            return now + StartingSoonInterval;
        }

        if (snapshot.Games.Any(game => game.IsScheduled))
        {
            return now + ScheduledInterval;
        }

        if (snapshot.Games.Any(game => !game.IsFinal
            && !game.IsScheduled
            && !game.IsInProgress
            && !game.IsLive))
        {
            // An unresolved kickoff may be delayed or simply unreported. Check again soon rather
            // than waiting for local midnight.
            return now + ScheduledInterval;
        }

        return NextLocalMidnightUtc(now) + TimeSpan.FromMinutes(1);
    }

    private static TimeSpan Jitter(CompetitionEntry entry)
    {
        var key = string.Create(
            CultureInfo.InvariantCulture,
            $"{entry.CompetitionId}:{entry.Season}");
        var hash = (uint)key.GetHashCode(StringComparison.Ordinal);
        return TimeSpan.FromSeconds(hash % (uint)LiveJitter.TotalSeconds);
    }

    private DateTimeOffset NextLocalMidnightUtc(DateTimeOffset nowUtc)
    {
        var local = TimeZoneInfo.ConvertTime(nowUtc, _timeZone);
        var nextMidnight = DateTime.SpecifyKind(local.Date.AddDays(1), DateTimeKind.Unspecified);
        var nextUtc = TimeZoneInfo.ConvertTimeToUtc(nextMidnight, _timeZone);
        var delay = nextUtc - nowUtc.UtcDateTime;
        return delay > TimeSpan.Zero
            ? nowUtc + delay + TimeSpan.FromSeconds(1)
            : nowUtc + TimeSpan.FromMinutes(1);
    }

    private CompetitionEntry GetOrCreateEntry(SportCompetition competition)
    {
        var key = string.Create(
            CultureInfo.InvariantCulture,
            $"{competition.CompetitionId}:{competition.Season}");
        lock (_gate)
        {
            if (_entries.TryGetValue(key, out var existing))
            {
                UpdateEntryCompetition(existing, competition);
                return existing;
            }

            var entry = new CompetitionEntry(competition, CurrentDate());
            _entries[key] = entry;
            return entry;
        }
    }

    private void Release(CompetitionEntry entry)
    {
        Task? loop = null;
        CancellationTokenSource? lifetime = null;
        lock (_gate)
        {
            if (entry.Consumers > 0)
            {
                entry.Consumers--;
            }

            lock (entry.Gate)
            {
                if (entry.Consumers == 0)
                {
                    entry.NextPollUtc = DateTimeOffset.MaxValue;
                }
            }

            if (_entries.Values.All(candidate => candidate.Consumers == 0))
            {
                loop = _loop;
                _loop = null;
                lifetime = _lifetime;
                _lifetime = null;
            }
        }

        if (lifetime is not null)
        {
            Cancel(lifetime);
            _ = ObserveLoopAsync(loop, lifetime);
        }

        Signal();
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

    private DateOnly CurrentDate()
    {
        var local = TimeZoneInfo.ConvertTime(_timeProvider.GetUtcNow(), _timeZone);
        return DateOnly.FromDateTime(local.DateTime);
    }

    private int CurrentSeason() =>
        SoccerCompetitionCatalog.CurrentSeason(_timeProvider.GetUtcNow(), _timeZone);

    private DateOnly? MatchDate(SoccerMatchDto match)
    {
        var start = ParseUtc(match.MatchDateTimeUtc);
        return start is null ? null : LocalDate(start.Value);
    }

    private DateOnly LocalDate(DateTimeOffset utc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(utc, _timeZone).DateTime);

    private static DateTimeOffset? ParseUtc(string? value) =>
        DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var parsed)
            ? parsed
            : null;

    private static string TeamKey(SoccerTeamDto? team)
    {
        if (team?.TeamId is > 0)
        {
            return team.TeamId.Value.ToString(CultureInfo.InvariantCulture);
        }

        var name = Clean(team?.TeamName);
        return name is null ? "TBD" : $"name:{name}";
    }

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private async Task<GameCenterSnapshot> FetchGameCenterAsync(
        string gameKey,
        CancellationToken cancellationToken)
    {
        if (!long.TryParse(gameKey, NumberStyles.Integer, CultureInfo.InvariantCulture, out var matchId))
        {
            throw new FormatException("The Soccer game key is not a numeric match id.");
        }

        var match = await _apiClient
            .GetMatchAsync(matchId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("OpenLigaDB returned no match for this game.");
        return GameCenterMappers.MapSoccer(match, FindGame(matchId), _timeProvider.GetUtcNow());
    }

    private SportGame? FindGame(long matchId)
    {
        var key = matchId.ToString(CultureInfo.InvariantCulture);
        foreach (var entry in _entries.Values)
        {
            var game = entry.State.Value.Games.FirstOrDefault(
                candidate => string.Equals(candidate.GameKey, key, StringComparison.Ordinal));
            if (game is not null)
            {
                return game;
            }
        }

        return null;
    }

    private static TimeSpan? GameCenterInterval(GameCenterSnapshot snapshot) =>
        snapshot.IsFinal
            ? null
            : snapshot.IsLive
                ? TimeSpan.FromSeconds(20)
                : TimeSpan.FromSeconds(60);

    public void Dispose()
    {
        _gameCenter.Dispose();

        lock (_gate)
        {
            _started = false;
            _serviceLifetime?.Cancel();
            _serviceLifetime?.Dispose();
            _serviceLifetime = null;
            _lifetime?.Cancel();
            _lifetime?.Dispose();
            _lifetime = null;
            _loop = null;
        }

        Signal();
    }

    private sealed class Lease(SoccerScoreboardService owner, CompetitionEntry entry) : IDisposable
    {
        private SoccerScoreboardService? _owner = owner;

        public void Dispose()
        {
            Interlocked.Exchange(ref _owner, null)?.Release(entry);
        }
    }

    private sealed class CompetitionEntry
    {
        public CompetitionEntry(SportCompetition competition, DateOnly date)
        {
            CompetitionId = competition.CompetitionId;
            Season = competition.Season;
            CompetitionName = competition.CompetitionName;
            ProviderShortcut = competition.ProviderShortcut;
            State = new UiState<SportsScoreboardSnapshot>(new SportsScoreboardSnapshot
            {
                SportId = SportsIds.Soccer,
                Date = date,
                Status = SportsDataStatus.Loading,
                CompetitionId = competition.CompetitionId,
                CompetitionName = competition.CompetitionName,
                Season = competition.Season,
            });
            TeamsState = new UiState<IReadOnlyList<SportTeam>>([]);
            NextPollUtc = DateTimeOffset.MinValue;
        }

        public string CompetitionId { get; }

        public int Season { get; }

        public string CompetitionName { get; set; }

        public string ProviderShortcut { get; set; }

        public UiState<SportsScoreboardSnapshot> State { get; }

        public UiState<IReadOnlyList<SportTeam>> TeamsState { get; }

        public string? TeamsError { get; set; }

        public bool TeamsLoaded { get; set; }

        public DateTimeOffset TeamsLoadedAt { get; set; }

        public bool SeasonLoaded { get; set; }

        public DateOnly SeasonLoadedDate { get; set; }

        public Dictionary<int, List<SoccerMatchDto>> MatchesByGroup { get; set; } = [];

        public Dictionary<int, string?> LastChangeByGroup { get; set; } = [];

        public int Consumers { get; set; }

        public DateTimeOffset NextPollUtc { get; set; }

        public int ConsecutiveFailures { get; set; }

        public Task? TeamsFlight { get; set; }

        public Task? SeasonFlight { get; set; }

        public object Gate { get; } = new();
    }

    [LoggerMessage(EventId = 40, Level = LogLevel.Warning,
        Message = "The Soccer scoreboard polling loop stopped unexpectedly.")]
    private partial void LogLoopStopped(Exception exception);

    [LoggerMessage(EventId = 41, Level = LogLevel.Warning,
        Message = "Unexpected failure while polling the Soccer competition {CompetitionId}.")]
    private partial void LogUnexpectedPollFailure(Exception exception, string competitionId);

    [LoggerMessage(EventId = 42, Level = LogLevel.Warning,
        Message = "Soccer refresh failed for {CompetitionId}; {FailureCount} consecutive failure(s), next attempt in {RetryAfter}.")]
    private partial void LogRefreshFailed(
        Exception exception,
        string competitionId,
        int failureCount,
        TimeSpan retryAfter);

    [LoggerMessage(EventId = 43, Level = LogLevel.Warning,
        Message = "The OpenLigaDB competition catalog could not be refreshed; the last good list is retained.")]
    private partial void LogCatalogFailed(Exception exception);

    [LoggerMessage(EventId = 44, Level = LogLevel.Warning,
        Message = "The OpenLigaDB team catalog could not be refreshed for {CompetitionId}.")]
    private partial void LogTeamsFailed(Exception exception, string competitionId);
}
