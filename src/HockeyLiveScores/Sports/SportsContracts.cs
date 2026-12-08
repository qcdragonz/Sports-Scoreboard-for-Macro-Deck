using MacroDeck.Ui.Runtime;

namespace HockeyLiveScores.Sports;

public static class SportsIds
{
    public const string Nhl = "nhl";
    public const string Nba = "nba";
    public const string Mlb = "mlb";
    public const string Soccer = "soccer";
}

public sealed record SportTeam(string Abbreviation, string Name)
{
    /// <summary>
    /// Provider short label used for compact Soccer tiles. Null for sports whose
    /// <see cref="Abbreviation"/> is already the short display value.
    /// </summary>
    public string? ShortName { get; init; }
}

/// <summary>
/// Strongly typed baseball situation. Null means the source did not supply the value; no defaults are
/// invented for inning, count, outs or runners.
/// </summary>
public sealed record BaseballSituation
{
    public int? Inning { get; init; }

    public string? Half { get; init; }

    public int? Outs { get; init; }

    public int? Balls { get; init; }

    public int? Strikes { get; init; }

    public bool? FirstBase { get; init; }

    public bool? SecondBase { get; init; }

    public bool? ThirdBase { get; init; }
}

/// <summary>
/// One competition supported by the Soccer provider. The competition id is the stable plugin-facing
/// id; the provider shortcut is the season-specific OpenLigaDB shortcut used in requests.
/// </summary>
public sealed record SportCompetition
{
    public required string CompetitionId { get; init; }

    public required string CompetitionName { get; init; }

    public required string CountryOrRegion { get; init; }

    public required string Provider { get; init; }

    public required string ProviderShortcut { get; init; }

    public required int Season { get; init; }

    public IReadOnlyList<string> SupportedCapabilities { get; init; } = [];
}

/// <summary>
/// Competition and team catalog state. A stale catalog keeps the last good list; an unavailable
/// catalog has no list and carries the provider error for the configuration surface.
/// </summary>
public sealed record SoccerCatalogSnapshot
{
    public int Season { get; init; }

    public SportsDataStatus Status { get; init; } = SportsDataStatus.Loading;

    public IReadOnlyList<SportCompetition> Competitions { get; init; } = [];

    public string? ErrorMessage { get; init; }
}

/// <summary>
/// A verified goal event. The minute is null when the source does not supply it; it is never used as
/// the current match clock.
/// </summary>
public sealed record SoccerGoal
{
    public long? GoalId { get; init; }

    public int? Minute { get; init; }

    public string? Scorer { get; init; }

    public int? ScoringTeamId { get; init; }

    public int? HomeScore { get; init; }

    public int? AwayScore { get; init; }

    public bool IsPenalty { get; init; }

    public bool IsOwnGoal { get; init; }

    public bool IsExtraTime { get; init; }

    public string? Comment { get; init; }
}

/// <summary>
/// Soccer-specific match detail. Every field is null or false when the source does not supply it; the
/// provider never invents a running clock, a current half or a score for a missing result.
/// </summary>
public sealed record SoccerMatchDetails
{
    public string? CompetitionName { get; init; }

    public int? Season { get; init; }

    public string? MatchdayOrGroup { get; init; }

    public int? HalfTimeHome { get; init; }

    public int? HalfTimeAway { get; init; }

    public int? FullTimeHome { get; init; }

    public int? FullTimeAway { get; init; }

    public int? ExtraTimeHome { get; init; }

    public int? ExtraTimeAway { get; init; }

    public int? PenaltyHome { get; init; }

    public int? PenaltyAway { get; init; }

    public bool HasHalfTime { get; init; }

    public bool HasFullTime { get; init; }

    public bool HasExtraTime { get; init; }

    public bool HasPenalties { get; init; }

    public IReadOnlyList<SoccerGoal> Goals { get; init; } = [];
}

public enum SportsDataStatus
{
    Loading = 0,
    Ok,
    Stale,
    Unavailable,
}

/// <summary>
/// The sport-neutral scoreboard row used by the shared widget and Sports Center. Sport-specific
/// providers fill the labels and status fields; consumers never assume hockey periods or clocks.
/// </summary>
public sealed record SportGame
{
    public required string GameKey { get; init; }

    public required string SportId { get; init; }

    public required string AwayAbbreviation { get; init; }

    public required string HomeAbbreviation { get; init; }

    public int? AwayScore { get; init; }

    public int? HomeScore { get; init; }

    public string? StatusText { get; init; }

    public string? StatusLine { get; init; }

    public string? Period { get; init; }

    public string? Clock { get; init; }

    public string? StartTime { get; init; }

    public DateTimeOffset? StartTimeUtc { get; init; }

    public string? FinalDetail { get; init; }

    public string? FinalDetailSuffix { get; init; }

    public string? SituationLine { get; init; }

    public BaseballSituation? Baseball { get; init; }

    /// <summary>Full provider team name, when the provider supplies it (Soccer).</summary>
    public string? AwayName { get; init; }

    public string? HomeName { get; init; }

    /// <summary>Compact provider team name, when the provider supplies it (Soccer).</summary>
    public string? AwayShortName { get; init; }

    public string? HomeShortName { get; init; }

    /// <summary>
    /// Match has started and the provider has evidence of activity, but the source has no explicit
    /// live flag or clock. It is deliberately distinct from <see cref="IsLive"/>.
    /// </summary>
    public bool IsInProgress { get; init; }

    public SoccerMatchDetails? Soccer { get; init; }

    public bool IsLive { get; init; }

    public bool IsScheduled { get; init; }

    public bool IsFinal { get; init; }

    public int SortRank { get; init; }
}

public sealed record SportsScoreboardSnapshot
{
    public string SportId { get; init; } = SportsIds.Nhl;

    public DateOnly Date { get; init; }

    public SportsDataStatus Status { get; init; } = SportsDataStatus.Loading;

    public IReadOnlyList<SportGame> Games { get; init; } = [];

    public DateTimeOffset? ObservedAtUtc { get; init; }

    public string? ErrorMessage { get; init; }

    public string? CompetitionId { get; init; }

    public string? CompetitionName { get; init; }

    public int? Season { get; init; }

    public int LiveCount => Games.Count(game => game.IsLive);

    public int InProgressCount => Games.Count(game => game.IsInProgress);

    public bool HasGames => Games.Count > 0;

    public IReadOnlyList<SportGame> GamesFor(string? teamScope, IReadOnlyList<string> teams)
    {
        if (string.IsNullOrWhiteSpace(teamScope)
            || string.Equals(teamScope, "all", StringComparison.OrdinalIgnoreCase))
        {
            return Games;
        }

        if (teams.Count == 0)
        {
            return [];
        }

        var selected = new HashSet<string>(teams, StringComparer.Ordinal);
        return Games
            .Where(game => selected.Contains(game.AwayAbbreviation)
                || selected.Contains(game.HomeAbbreviation))
            .ToList();
    }
}

/// <summary>
/// A provider-owned scoreboard service. One instance and one cache exist per sport; every widget and
/// modal consumes the same state and never performs HTTP from a render path.
/// </summary>
public interface ISportsScoreboardService
{
    string SportId { get; }

    string DisplayName { get; }

    IReadOnlyList<SportTeam> Teams { get; }

    UiState<SportsScoreboardSnapshot> SportsState { get; }

    Task StartAsync(CancellationToken cancellationToken = default);

    Task StopAsync();

    IDisposable Acquire();
}

/// <summary>
/// A competition-scoped provider. One shared instance owns every competition snapshot and its
/// leases; widgets and the Sports Center never perform HTTP themselves.
/// </summary>
public interface ISoccerScoreboardService : ISportsScoreboardService
{
    UiState<SoccerCatalogSnapshot> CatalogState { get; }

    IReadOnlyList<SportCompetition> Competitions { get; }

    SportCompetition ResolveCompetition(string? competitionId, int? season);

    IReadOnlyList<SportTeam> TeamsFor(string competitionId, int? season);

    string? TeamsError(string competitionId, int? season);

    UiState<SportsScoreboardSnapshot> StateFor(string competitionId, int? season);

    IDisposable Acquire(string competitionId, int? season);

    void RequestTeams(string competitionId, int? season);

    Task EnsureCatalogAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Small registry of implemented sport providers. Unknown sports fall back to the first provider so
/// old or malformed widget data never reaches an unavailable provider.
/// </summary>
public sealed class SportsRegistry
{
    private readonly Dictionary<string, ISportsScoreboardService> _providers;

    public SportsRegistry(IEnumerable<ISportsScoreboardService> providers)
    {
        All = providers
            .Where(provider => !string.IsNullOrWhiteSpace(provider.SportId))
            .ToList();

        if (All.Count == 0)
        {
            throw new ArgumentException("At least one sports provider is required.", nameof(providers));
        }

        _providers = All.ToDictionary(
            provider => provider.SportId,
            StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<ISportsScoreboardService> All { get; }

    public ISportsScoreboardService Get(string? sportId)
    {
        if (!string.IsNullOrWhiteSpace(sportId)
            && _providers.TryGetValue(sportId, out var provider))
        {
            return provider;
        }

        return _providers.TryGetValue(SportsIds.Nhl, out var nhl) ? nhl : All[0];
    }

    public async Task StartAllAsync(CancellationToken cancellationToken = default)
    {
        foreach (var provider in All)
        {
            await provider.StartAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task StopAllAsync()
    {
        foreach (var provider in All)
        {
            await provider.StopAsync().ConfigureAwait(false);
        }
    }
}

public static class SportsCatalog
{
    /// <summary>
    /// Sport-wide team catalogs. Soccer has no sport-wide catalog: teams are scoped to a competition
    /// and season and are resolved through <see cref="ISoccerScoreboardService.TeamsFor"/> instead.
    /// </summary>
    public static IReadOnlyList<SportTeam> TeamsFor(string? sportId) =>
        string.Equals(sportId, SportsIds.Nba, StringComparison.OrdinalIgnoreCase)
            ? NbaTeamCatalog.All
            : string.Equals(sportId, SportsIds.Mlb, StringComparison.OrdinalIgnoreCase)
                ? MlbTeamCatalog.All
                : string.Equals(sportId, SportsIds.Soccer, StringComparison.OrdinalIgnoreCase)
                    ? []
                    : HockeyLiveScores.Runtime.HockeyTeamCatalog.All
                        .Select(team => new SportTeam(team.Abbreviation, team.Name))
                        .ToList();
}

/// <summary>
/// Optional provider capability: the selected team's schedule across dates, used by the team-focused
/// Sports Center view. Providers that cannot supply it are reported honestly by the controller.
/// </summary>
public interface ITeamScheduleProvider
{
    Task<TeamScheduleSnapshot> GetTeamScheduleAsync(
        string teamAbbreviation,
        string? competitionId = null,
        int? season = null,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// The selected team's schedule split into the three sections the team view renders. A provider may
/// return every game it knows about; <see cref="TeamScheduleClassifier"/> performs the split using the
/// caller's clock and time zone.
/// </summary>
public sealed record TeamScheduleSnapshot
{
    public required string SportId { get; init; }

    public required string TeamAbbreviation { get; init; }

    public string? TeamName { get; init; }

    public IReadOnlyList<TeamScheduleGame> RecentResults { get; init; } = [];

    public TeamScheduleGame? Live { get; init; }

    public IReadOnlyList<TeamScheduleGame> Upcoming { get; init; } = [];

    public SportsDataStatus Status { get; init; } = SportsDataStatus.Ok;

    public string? ErrorMessage { get; init; }

    public string? CoverageNote { get; init; }

    public DateTimeOffset? ObservedAtUtc { get; init; }

    public bool IsStale { get; init; }
}

/// <summary>
/// One game from the selected team's perspective. <see cref="Game"/> carries the sport-neutral row
/// used by Game Center; the remaining fields describe the opponent and the team's result.
/// </summary>
public sealed record TeamScheduleGame
{
    public required SportGame Game { get; init; }

    public required string TeamAbbreviation { get; init; }

    public bool IsHome { get; init; }

    public string? OpponentAbbreviation { get; init; }

    public string? OpponentName { get; init; }

    public int? TeamScore { get; init; }

    public int? OpponentScore { get; init; }

    /// <summary>W, L or T from the selected team's perspective; null when the result is not final.</summary>
    public string? Result { get; init; }

    public string? Venue { get; init; }

    public string? StartTimeLocal { get; init; }
}

public static class TeamScheduleClassifier
{
    /// <summary>
    /// Splits a provider's full schedule into recent finals, the current live game and the next
    /// scheduled games. Date handling is based on real timestamps, never on "today".
    /// </summary>
    public static TeamScheduleSnapshot Classify(
        string sportId,
        string teamAbbreviation,
        string? teamName,
        IEnumerable<TeamScheduleGame> games,
        DateTimeOffset now,
        string? coverageNote = null)
    {
        ArgumentNullException.ThrowIfNull(games);

        var all = games
            .Where(game => game.Game.StartTimeUtc is not null || game.Game.IsLive || game.Game.IsInProgress)
            .Select(game => game.Result is null && game.Game.IsFinal
                ? game with { Result = ResultFor(game.TeamScore, game.OpponentScore) }
                : game)
            .ToList();

        var live = all
            .Where(game => game.Game.IsLive || game.Game.IsInProgress)
            .OrderByDescending(game => game.Game.StartTimeUtc ?? DateTimeOffset.MinValue)
            .FirstOrDefault();

        var recent = all
            .Where(game => game.Game.IsFinal && !ReferenceEquals(game, live))
            .OrderByDescending(game => game.Game.StartTimeUtc ?? DateTimeOffset.MinValue)
            .ThenBy(game => game.Game.GameKey, StringComparer.Ordinal)
            .Take(3)
            .ToList();

        var upcoming = all
            .Where(game =>
            {
                if (game.Game.IsFinal || game.Game.IsLive || game.Game.IsInProgress)
                {
                    return false;
                }

                var exceptional = IsExceptionalStatus(game.Game.StatusText);
                if (!game.Game.IsScheduled && !exceptional)
                {
                    return false;
                }

                return exceptional
                    || game.Game.StartTimeUtc is { } start && start >= now;
            })
            .OrderBy(game => game.Game.StartTimeUtc)
            .ThenBy(game => game.Game.GameKey, StringComparer.Ordinal)
            .Take(3)
            .ToList();

        return new TeamScheduleSnapshot
        {
            SportId = sportId,
            TeamAbbreviation = teamAbbreviation,
            TeamName = teamName,
            RecentResults = recent,
            Live = live,
            Upcoming = upcoming,
            Status = SportsDataStatus.Ok,
            CoverageNote = coverageNote,
            ObservedAtUtc = now,
        };
    }

    private static bool IsExceptionalStatus(string? statusText) =>
        statusText is not null
        && (statusText.Contains("Postponed", StringComparison.OrdinalIgnoreCase)
            || statusText.Contains("Canceled", StringComparison.OrdinalIgnoreCase)
            || statusText.Contains("Cancelled", StringComparison.OrdinalIgnoreCase)
            || statusText.Contains("Suspended", StringComparison.OrdinalIgnoreCase)
            || statusText.Contains("Delayed", StringComparison.OrdinalIgnoreCase));

    public static string? ResultFor(int? teamScore, int? opponentScore)
    {
        if (teamScore is not { } team || opponentScore is not { } opponent)
        {
            return null;
        }

        return team > opponent ? "W" : team < opponent ? "L" : "T";
    }
}
