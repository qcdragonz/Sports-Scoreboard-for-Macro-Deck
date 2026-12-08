using HockeyLiveScores.Nhl;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// Maps a cached snapshot onto the ten static state-provider labels. The mapping is pure and uses only
/// cached data, so a state-provider read never performs I/O.
/// </summary>
public static class GameStatePresenter
{
    public const string UnconfiguredState = "unconfigured";
    public const string ScheduledState = "scheduled";
    public const string LiveState = "live";
    public const string IntermissionState = "intermission";
    public const string FinalState = "final";
    public const string PostponedState = "postponed";
    public const string CanceledState = "canceled";
    public const string NoGameState = "no-game";
    public const string UnavailableState = "unavailable";
    public const string UnknownState = "unknown";

    public static IReadOnlyList<string> AllStates { get; } =
    [
        UnconfiguredState,
        ScheduledState,
        LiveState,
        IntermissionState,
        FinalState,
        PostponedState,
        CanceledState,
        NoGameState,
        UnavailableState,
        UnknownState,
    ];

    public static string GetStateId(HockeySnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        if (snapshot.Status == HockeyDataStatus.Unconfigured)
        {
            return UnconfiguredState;
        }

        var selection = snapshot.Selection;
        if (selection is null)
        {
            return snapshot.Status == HockeyDataStatus.Unavailable
                ? UnavailableState
                : NoGameState;
        }

        // None is a verified response with no current or upcoming game; it is not a failed request.
        if (selection.Status == GameSelectionStatus.None)
        {
            return NoGameState;
        }

        if (selection.Status != GameSelectionStatus.Resolved)
        {
            return UnavailableState;
        }

        var state = selection.State;
        if (state.IsLive())
        {
            return selection.Landing?.Clock?.InIntermission == true
                ? IntermissionState
                : LiveState;
        }

        return state switch
        {
            NhlGameState.Scheduled or NhlGameState.PreGame => ScheduledState,
            NhlGameState.Final => FinalState,
            NhlGameState.Postponed => PostponedState,
            NhlGameState.Canceled => CanceledState,
            // The ten-label contract has no suspended label. Suspended is intentionally reported as
            // unknown rather than being guessed into live, final, postponed or canceled.
            _ => UnknownState,
        };
    }
}
