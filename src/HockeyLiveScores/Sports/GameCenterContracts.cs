using MacroDeck.Ui.Runtime;

namespace HockeyLiveScores.Sports;

/// <summary>
/// The kind of row in the Game Center timeline. Scoring rows are the primary timeline; penalties,
/// cards and substitutions are shown as secondary rows when the provider supplies them.
/// </summary>
public enum GameCenterEventKind
{
    Score = 0,
    Penalty,
    Card,
    Substitution,
    Major,
}

/// <summary>
/// The freshness of one game-detail snapshot. A stale snapshot keeps the last confirmed timeline and
/// surfaces the provider error instead of clearing the screen.
/// </summary>
public enum GameCenterStatus
{
    Loading = 0,
    Ok,
    Stale,
    Unavailable,
}

/// <summary>
/// One labelled detail line on a timeline row, such as "RBI" or "Drawn by". Values are provider data
/// or an explicit "not provided" marker; the mapper never fills them with invented facts.
/// </summary>
public sealed record GameCenterDetail(string Label, string Value);

/// <summary>
/// One scoring or supporting event. <see cref="EventId"/> is provider-stable and is the deduplication
/// key. <see cref="Order"/> is chronological ascending within the game.
/// </summary>
public sealed record GameCenterEvent
{
    public required string EventId { get; init; }

    public required int Order { get; init; }

    public GameCenterEventKind Kind { get; init; } = GameCenterEventKind.Score;

    public bool IsScoring { get; init; } = true;

    public string? Team { get; init; }

    public string? Player { get; init; }

    public string? PrimaryAssist { get; init; }

    public string? SecondaryAssist { get; init; }

    public string? Period { get; init; }

    public string? Clock { get; init; }

    public string? ScoreAfter { get; init; }

    public string? EventType { get; init; }

    public string? Description { get; init; }

    public IReadOnlyList<GameCenterDetail> Details { get; init; } = [];

    /// <summary>True when this event was not present in the previous snapshot of a live game.</summary>
    public bool IsNew { get; init; }
}

/// <summary>
/// One aggregate line in the Game Center statistics section. The provider decides whether the line
/// is a player line, a team line or a decision line.
/// </summary>
public sealed record GameCenterStat
{
    public string Key { get; init; } = string.Empty;

    public string? Team { get; init; }

    public string? Player { get; init; }

    public required string Line { get; init; }
}

/// <summary>
/// The complete Game Center state for one game. Events are chronological; <see cref="NewestEventId"/>
/// identifies the most recent scoring event for the live "NEW" marker.
/// </summary>
public sealed record GameCenterSnapshot
{
    public required string GameKey { get; init; }

    public required string SportId { get; init; }

    public string? AwayName { get; init; }

    public string? HomeName { get; init; }

    public string? AwayAbbreviation { get; init; }

    public string? HomeAbbreviation { get; init; }

    public int? AwayScore { get; init; }

    public int? HomeScore { get; init; }

    public string? StatusLine { get; init; }

    public string? StatusText { get; init; }

    public bool IsLive { get; init; }

    public bool IsFinal { get; init; }

    public bool IsScheduled { get; init; }

    public string? Period { get; init; }

    public string? Clock { get; init; }

    public GameCenterStatus Status { get; init; } = GameCenterStatus.Loading;

    public string? ErrorMessage { get; init; }

    public DateTimeOffset? ObservedAtUtc { get; init; }

    public IReadOnlyList<GameCenterEvent> Events { get; init; } = [];

    public IReadOnlyList<GameCenterStat> Stats { get; init; } = [];

    public IReadOnlyList<string> Notes { get; init; } = [];

    public string? Attribution { get; init; }

    public string? NewestEventId { get; init; }

    public bool HasEvents => Events.Count > 0;
}

/// <summary>
/// Implemented by every sport provider that can open a per-game detail view. The returned state is
/// owned by the provider and updated by its detail poller; the lease controls the poller lifetime.
/// </summary>
public interface IGameCenterProvider
{
    UiState<GameCenterSnapshot> StateForGame(string gameKey);

    IDisposable AcquireGame(string gameKey);
}
