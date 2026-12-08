using HockeyLiveScores.Runtime;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.ConfigFlow;
using MacroDeck.Sdk.Ui;
using MacroDeck.Sdk.Variables;
using MacroDeck.Sdk.Widgets;
using HockeyLiveScores.Sports;
using Serilog;

namespace HockeyLiveScores;

/// <summary>
/// The plugin integration. It owns the polling coordinator, exposes the cached snapshot as eager
/// variables, declares the featured-game state-provider action and the manual refresh action, and hosts
/// the single optional configuration flow that selects a favourite team or pins one game.
/// </summary>
public sealed class PluginIntegration :
    IPluginIntegration,
    IVariableProvider,
    IConfigFlowProvider,
    IWidgetTypeProvider,
    IUiProvider,
    IDisposable
{
    private readonly ILogger _logger;
    private readonly HockeyPollingCoordinator _coordinator;
    private readonly HockeySnapshotStore _snapshotStore;
    private readonly IHockeySettingsSource _settingsSource;
    private readonly TimeProvider _timeProvider;
    private readonly HockeyScoreboardWidget _scoreboardWidget;
    private readonly SportsRegistry _sportsRegistry;
    private readonly HockeyLocale _locale = new();
    private readonly SemaphoreSlim _lifecycleGate = new(1, 1);

    public PluginIntegration(
        ILogger logger,
        HockeyPollingCoordinator coordinator,
        HockeySnapshotStore snapshotStore,
        ActivityTracker activity,
        IHockeySettingsSource settingsSource,
        TimeProvider timeProvider,
        HockeyScoreboardWidget scoreboardWidget,
        SportsRegistry sportsRegistry)
    {
        _logger = (logger ?? throw new ArgumentNullException(nameof(logger)))
            .ForContext<PluginIntegration>();
        _coordinator = coordinator ?? throw new ArgumentNullException(nameof(coordinator));
        _snapshotStore = snapshotStore ?? throw new ArgumentNullException(nameof(snapshotStore));
        _settingsSource = settingsSource ?? throw new ArgumentNullException(nameof(settingsSource));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _scoreboardWidget = scoreboardWidget ?? throw new ArgumentNullException(nameof(scoreboardWidget));
        _sportsRegistry = sportsRegistry ?? throw new ArgumentNullException(nameof(sportsRegistry));

        Actions =
        [
            new FeaturedGameAction(snapshotStore, activity, coordinator, timeProvider),
            new RefreshScoresAction(coordinator),
            new SportsCenterAction(_scoreboardWidget),
        ];
    }

    public IReadOnlyList<IActionDefinition> Actions { get; }

    public IReadOnlyList<VariableDefinition> Variables => HockeyVariableCatalog.Definitions;

    /// <summary>
    /// The flow is optional: the integration runs with no entry and shows <c>unconfigured</c> until the
    /// user saves one. One entry is enough because the plugin features a single game at a time.
    /// </summary>
    public bool RequiresConfiguration => false;

    public bool AllowsMultipleConfigurations => false;

    public IConfigFlow CreateConfigFlow() => new HockeyConfigFlow();

    public string ProviderName => _scoreboardWidget.ProviderName;

    public IReadOnlyList<UiSurfaceDeclaration> Surfaces => _scoreboardWidget.Surfaces;

    public Task InitializeAsync(
        IWidgetTypeProviderContext context,
        CancellationToken cancellationToken = default) =>
        _scoreboardWidget.InitializeAsync(context, cancellationToken);

    public IReadOnlyList<WidgetTypeDescriptor> GetWidgetTypes() =>
        _scoreboardWidget.GetWidgetTypes();

    public Task<IUiSession?> CreateSessionAsync(
        UiSessionRequest request,
        CancellationToken cancellationToken) =>
        _scoreboardWidget.CreateSessionAsync(request, cancellationToken);

    /// <summary>
    /// Runs once the session is established, and again after a reconnect or configuration change. Macro
    /// Deck reinitializes the integration after a flow is saved, so reading the entry here is what makes
    /// a changed team, game or mode take effect. It is safe to call repeatedly: the coordinator is
    /// stopped before it is started again.
    /// </summary>
    public async Task InitializeAsync(IIntegrationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        await _lifecycleGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await _locale.BindAsync(context.Locale).ConfigureAwait(false);

            var loaded = await _settingsSource
                .LoadAsync(context.Config, CancellationToken.None)
                .ConfigureAwait(false);
            var normalized = NormalizeSettings(loaded.Settings);

            if (loaded.Problem is not (HockeyConfigurationProblem.None
                or HockeyConfigurationProblem.NoEntry))
            {
                _logger.Warning(
                    "Sports Scoreboard ignored its stored configuration: {Problem} ({Message}). " +
                    "NHL polling stays disabled until a valid entry is saved.",
                    loaded.Problem,
                    HockeyConfigurationMessages.Resolve(loaded.Problem, _locale.Culture));
            }

            _scoreboardWidget.AttachHostWidgets(context.Widgets);
            try
            {
                _scoreboardWidget.AttachUiResources(context.UiResources);
                await _scoreboardWidget.PrepareArtworkAsync().ConfigureAwait(false);
                if (_scoreboardWidget.ArtworkErrors.Count > 0)
                {
                    _logger.Warning(
                        "Sports Scoreboard could not register every sport icon: {Errors}",
                        string.Join("; ", _scoreboardWidget.ArtworkErrors));
                }
            }
            catch (NotSupportedException)
            {
                // An older host without UI resources keeps the text-only sport identity.
            }

            await _sportsRegistry.StartAllAsync().ConfigureAwait(false);

            await _coordinator.StartAsync(
                    normalized,
                    () => context.Variables.RequestRefreshAsync())
                .ConfigureAwait(false);

            _logger.Information(
                normalized is null
                    ? "Sports Scoreboard initialized; no valid configuration, NHL polling disabled."
                    : "Sports Scoreboard initialized with the {Mode} selection mode.",
                normalized?.Mode);
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    public async Task ShutdownAsync()
    {
        await _lifecycleGate.WaitAsync().ConfigureAwait(false);
        try
        {
            _locale.Unbind();
            await _sportsRegistry.StopAllAsync().ConfigureAwait(false);
            await _coordinator.StopAsync().ConfigureAwait(false);
            _logger.Information("Sports Scoreboard integration shut down.");
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    public ValueTask<VariableReading> ReadAsync(
        string localId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var reading = HockeyVariableReader.Read(
            localId,
            _snapshotStore.Current,
            _timeProvider.GetUtcNow(),
            TimeZoneInfo.Local,
            _locale.Culture);

        return ValueTask.FromResult(reading);
    }

    private static HockeyNormalizedSettings? NormalizeSettings(HockeySettings? settings)
    {
        if (settings is null)
        {
            return null;
        }

        return settings.TryNormalize(out var normalized) ? normalized : null;
    }

    public void Dispose()
    {
        _lifecycleGate.Dispose();
        _locale.Unbind();
    }
}
