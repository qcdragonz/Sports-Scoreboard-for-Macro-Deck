using HockeyLiveScores.Sports;
using MacroDeck.Ui.Runtime;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// Owns the selected team's schedule for one Sports Center dialog. It fetches only while exactly one
/// team is selected, caches the last result, and exposes an explicit stale/unavailable state instead
/// of an empty today's-games list.
/// </summary>
internal sealed class TeamScheduleController : IDisposable
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan LiveRefreshInterval = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);

    private readonly SportsRegistry _registry;
    private readonly UiState<HockeyScoreboardConfiguration> _configuration;
    private readonly TimeProvider _timeProvider;
    private readonly CancellationTokenSource _cancellation = new();
    private readonly Task _loop;
    private int _disposed;

    public TeamScheduleController(
        SportsRegistry registry,
        UiState<HockeyScoreboardConfiguration> configuration,
        TimeProvider timeProvider)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        State = new UiState<TeamScheduleSnapshot>(new TeamScheduleSnapshot
        {
            SportId = configuration.Peek().SportId,
            TeamAbbreviation = string.Empty,
            Status = SportsDataStatus.Loading,
        });
        _loop = Task.Run(() => RunAsync(_cancellation.Token));
    }

    public UiState<TeamScheduleSnapshot> State { get; }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _cancellation.Cancel();
            _cancellation.Dispose();
        }
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        var lastSelection = string.Empty;
        var nextRefresh = DateTimeOffset.MinValue;
        TeamScheduleSnapshot? lastConfirmed = null;

        while (!cancellationToken.IsCancellationRequested)
        {
            var configuration = _configuration.Peek();
            if (!configuration.IsAllTeams && configuration.Teams.Count == 1)
            {
                var team = configuration.Teams[0];
                var selection = string.Create(
                    System.Globalization.CultureInfo.InvariantCulture,
                    $"{configuration.SportId}|{team}|{configuration.CompetitionId}|{configuration.Season}");
                var now = _timeProvider.GetUtcNow();
                if (!string.Equals(selection, lastSelection, StringComparison.Ordinal)
                    || now >= nextRefresh)
                {
                    lastSelection = selection;
                    try
                    {
                        var provider = _registry.Get(configuration.SportId);
                        if (provider is ITeamScheduleProvider scheduleProvider)
                        {
                            var snapshot = await scheduleProvider
                                .GetTeamScheduleAsync(
                                    team,
                                    configuration.CompetitionId,
                                    configuration.Season,
                                    cancellationToken)
                                .ConfigureAwait(false);
                            State.Value = snapshot;
                            lastConfirmed = snapshot;
                            nextRefresh = now + (snapshot.Live is not null
                                ? LiveRefreshInterval
                                : RefreshInterval);
                        }
                        else
                        {
                            State.Value = new TeamScheduleSnapshot
                            {
                                SportId = configuration.SportId,
                                TeamAbbreviation = team,
                                Status = SportsDataStatus.Unavailable,
                                CoverageNote = "This sport's provider does not supply a team schedule.",
                            };
                            lastConfirmed = null;
                            nextRefresh = now + RetryInterval;
                        }
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (Exception exception)
                    {
                        State.Value = lastConfirmed is not null
                            && string.Equals(
                                lastConfirmed.SportId,
                                configuration.SportId,
                                StringComparison.Ordinal)
                            && string.Equals(
                                lastConfirmed.TeamAbbreviation,
                                team,
                                StringComparison.Ordinal)
                                ? lastConfirmed with
                                {
                                    Status = SportsDataStatus.Stale,
                                    IsStale = true,
                                    ErrorMessage = exception.Message,
                                }
                                : new TeamScheduleSnapshot
                                {
                                    SportId = configuration.SportId,
                                    TeamAbbreviation = team,
                                    Status = SportsDataStatus.Unavailable,
                                    ErrorMessage = exception.Message,
                                };
                        nextRefresh = now + RetryInterval;
                    }
                }
            }
            else
            {
                lastSelection = string.Empty;
            }

            try
            {
                await Task.Delay(PollInterval, _timeProvider, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
