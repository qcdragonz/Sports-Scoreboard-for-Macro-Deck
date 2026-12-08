using MacroDeck.Localization;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// The featured-game state-provider action. It exposes ten static states and answers from the cached
/// snapshot only. Its executor requests the same coordinated manual refresh as the refresh action.
/// </summary>
public sealed class FeaturedGameAction : IActionDefinition, IStateProviderActionDefinition
{
    public const string ActionId = "featured-game";

    private static readonly IReadOnlyList<ActionStateDefinition> StateDefinitions = BuildStates();

    private readonly HockeySnapshotStore _store;
    private readonly ActivityTracker _activity;
    private readonly HockeyPollingCoordinator _coordinator;
    private readonly TimeProvider _timeProvider;

    public FeaturedGameAction(
        HockeySnapshotStore store,
        ActivityTracker activity,
        HockeyPollingCoordinator coordinator,
        TimeProvider timeProvider)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _activity = activity ?? throw new ArgumentNullException(nameof(activity));
        _coordinator = coordinator ?? throw new ArgumentNullException(nameof(coordinator));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public string Id => ActionId;

    public LocalizedText Name => Strings.Actions.FeaturedGame.Name();

    public LocalizedText Description => Strings.Actions.FeaturedGame.Description();

    public IReadOnlyList<ActionParameter> Parameters => [];

    public TimeSpan StatePollInterval => TimeSpan.FromSeconds(2);

    public IActionExecutor CreateExecutor() => new Executor(_coordinator);

    public Task<ActionStateSnapshot?> GetActionStateAsync(
        IReadOnlyDictionary<string, object?> parameters,
        CancellationToken cancellationToken)
    {
        _ = parameters;
        cancellationToken.ThrowIfCancellationRequested();

        if (_activity.RecordStateRead(_timeProvider.GetUtcNow()))
        {
            _coordinator.NotifyActivity();
        }

        var stateId = GameStatePresenter.GetStateId(_store.Current);
        return Task.FromResult<ActionStateSnapshot?>(new ActionStateSnapshot(StateDefinitions, stateId));
    }

    private static List<ActionStateDefinition> BuildStates() =>
        GameStatePresenter.AllStates
            .Select(stateId => new ActionStateDefinition(stateId, RefreshActionSupport.StateLabel(stateId))
            {
                DefaultAppearance = new ActionStateAppearance
                {
                    BackgroundColor = RefreshActionSupport.StateColor(stateId),
                    LabelColor = "#ffffff",
                },
            })
            .ToList();

    private sealed class Executor : IActionExecutor
    {
        private readonly HockeyPollingCoordinator _coordinator;

        public Executor(HockeyPollingCoordinator coordinator)
        {
            _coordinator = coordinator;
        }

        public Task<ActionResult> ExecuteAsync(ActionExecutionContext context) =>
            RefreshActionSupport.ExecuteAsync(_coordinator, context.CancellationToken);
    }
}
