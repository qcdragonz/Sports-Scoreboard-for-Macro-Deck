using HockeyLiveScores.Sports;
using MacroDeck.Ui.Runtime;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// Owns the selected-game state inside the Sports Center dialog. Selecting a game acquires that
/// provider's detail lease; going back or switching sport releases it, so Game Center never polls a
/// game that is no longer on screen.
/// </summary>
internal sealed class GameCenterController : IDisposable
{
    private readonly SportsRegistry _registry;
    private readonly UiState<HockeyScoreboardConfiguration> _configuration;
    private IDisposable? _lease;
    private UiState<GameCenterSnapshot>? _detail;
    private int _disposed;

    public GameCenterController(
        SportsRegistry registry,
        UiState<HockeyScoreboardConfiguration> configuration)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
    }

    public const int PageSize = 8;

    public UiState<string?> SelectedGameKey { get; } = new(null);

    public UiState<int> EventPage { get; } = new(0);

    public UiState<GameCenterSnapshot>? Detail => _detail;

    /// <summary>
    /// The scoreboard row's abbreviations for the selected game. They are used for the logo-free
    /// identity badges when the provider detail payload only carries generic "Away"/"Home" labels.
    /// </summary>
    public string? SelectedAwayAbbreviation { get; private set; }

    public string? SelectedHomeAbbreviation { get; private set; }

    /// <summary>
    /// The scoreboard row that opened Game Center. Its names, scores and state seed the header while
    /// the detail poller is loading or when a historical/upcoming game has no detail payload.
    /// </summary>
    public SportGame? SelectedGame { get; private set; }

    public string SportId => _configuration.Value.SportId;

    public void Older()
    {
        var total = _detail?.Value.Events.Count ?? 0;
        if ((EventPage.Value + 1) * PageSize < total)
        {
            EventPage.Value++;
        }
    }

    public void Newer()
    {
        if (EventPage.Value > 0)
        {
            EventPage.Value--;
        }
    }

    public void Latest() => EventPage.Value = 0;

    public void Select(
        string gameKey,
        string? awayAbbreviation = null,
        string? homeAbbreviation = null,
        SportGame? game = null)
    {
        if (Volatile.Read(ref _disposed) != 0 || string.IsNullOrWhiteSpace(gameKey))
        {
            return;
        }

        var provider = _registry.Get(_configuration.Value.SportId);
        if (provider is not IGameCenterProvider details)
        {
            return;
        }

        _lease?.Dispose();
        _detail = details.StateForGame(gameKey);
        _lease = details.AcquireGame(gameKey);
        EventPage.Value = 0;
        SelectedGameKey.Value = gameKey;
        SelectedAwayAbbreviation = awayAbbreviation;
        SelectedHomeAbbreviation = homeAbbreviation;
        SelectedGame = game;
    }

    public void Back()
    {
        _lease?.Dispose();
        _lease = null;
        _detail = null;
        EventPage.Value = 0;
        SelectedGameKey.Value = null;
        SelectedAwayAbbreviation = null;
        SelectedHomeAbbreviation = null;
        SelectedGame = null;
    }

    public void Clear() => Back();

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            Back();
        }
    }
}
