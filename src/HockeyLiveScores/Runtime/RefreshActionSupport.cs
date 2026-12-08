using MacroDeck.Sdk.Actions;
using MacroDeck.Localization;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// Shared executor for the two actions that request a coordinated manual refresh. Both actions use the
/// same single-flight coordinator, so neither can bypass the other's in-flight request or the minimum
/// request spacing.
/// </summary>
internal static class RefreshActionSupport
{
    public static async Task<ActionResult> ExecuteAsync(
        HockeyPollingCoordinator coordinator,
        CancellationToken cancellationToken)
    {
        var result = await coordinator.RefreshManuallyAsync(cancellationToken).ConfigureAwait(false);

        return result.Outcome switch
        {
            HockeyRefreshOutcome.Success => ActionResult.Success(),
            HockeyRefreshOutcome.NotConfigured => ActionResult.Failed(
                ActionErrorCodes.NotConfigured,
                Strings.Errors.NotConfigured()),
            HockeyRefreshOutcome.Skipped => result.Snapshot.Status == HockeyDataStatus.Ok
                || result.Snapshot.HasGame
                    ? ActionResult.Success()
                    : ActionResult.Failed(
                        ActionErrorCodes.Timeout,
                        Strings.Errors.RefreshUnavailable()),
            _ => ActionResult.Failed(
                ActionErrorCodes.ProviderError,
                Strings.Errors.NotConnected()),
        };
    }

    public static LocalizedText StateLabel(string stateId) => stateId switch
    {
        GameStatePresenter.UnconfiguredState => Strings.States.Unconfigured(),
        GameStatePresenter.ScheduledState => Strings.States.Scheduled(),
        GameStatePresenter.LiveState => Strings.States.Live(),
        GameStatePresenter.IntermissionState => Strings.States.Intermission(),
        GameStatePresenter.FinalState => Strings.States.Final(),
        GameStatePresenter.PostponedState => Strings.States.Postponed(),
        GameStatePresenter.CanceledState => Strings.States.Canceled(),
        GameStatePresenter.NoGameState => Strings.States.NoGame(),
        GameStatePresenter.UnavailableState => Strings.States.Unavailable(),
        _ => Strings.States.Unknown(),
    };

    public static string? StateColor(string stateId) => stateId switch
    {
        GameStatePresenter.ScheduledState => "#2b6cb0",
        GameStatePresenter.LiveState => "#2f855a",
        GameStatePresenter.IntermissionState => "#2c7a7b",
        GameStatePresenter.FinalState => "#4a5568",
        GameStatePresenter.PostponedState => "#b7791f",
        GameStatePresenter.CanceledState => "#c53030",
        GameStatePresenter.NoGameState => "#4a5568",
        GameStatePresenter.UnavailableState => "#4a5568",
        GameStatePresenter.UnconfiguredState => "#4a5568",
        _ => "#6b46c1",
    };
}
