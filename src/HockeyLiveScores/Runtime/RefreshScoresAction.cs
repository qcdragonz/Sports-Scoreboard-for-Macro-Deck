using MacroDeck.Localization;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// A separate manual refresh action for users who want a refresh without using the featured-game
/// button. It shares the coordinator's single-flight gate and request spacing with the state provider.
/// </summary>
public sealed class RefreshScoresAction : IActionDefinition
{
    public const string ActionId = "refresh-scores";

    private readonly HockeyPollingCoordinator _coordinator;

    public RefreshScoresAction(HockeyPollingCoordinator coordinator)
    {
        _coordinator = coordinator ?? throw new ArgumentNullException(nameof(coordinator));
    }

    public string Id => ActionId;

    public LocalizedText Name => Strings.Actions.RefreshScores.Name();

    public LocalizedText Description => Strings.Actions.RefreshScores.Description();

    public IReadOnlyList<ActionParameter> Parameters => [];

    public IActionExecutor CreateExecutor() => new Executor(_coordinator);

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
