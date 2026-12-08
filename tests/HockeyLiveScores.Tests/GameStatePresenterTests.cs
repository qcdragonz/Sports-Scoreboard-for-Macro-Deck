using HockeyLiveScores.Nhl;
using HockeyLiveScores.Nhl.Models;
using HockeyLiveScores.Runtime;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class GameStatePresenterTests
{
    [Fact]
    public void AllStates_HasTheTenStaticLabelsAndNoDuplicates()
    {
        Assert.Equal(10, GameStatePresenter.AllStates.Count);
        Assert.Equal(
            GameStatePresenter.AllStates.Count,
            GameStatePresenter.AllStates.Distinct(StringComparer.Ordinal).Count());
        Assert.Contains(GameStatePresenter.UnconfiguredState, GameStatePresenter.AllStates);
        Assert.Contains(GameStatePresenter.NoGameState, GameStatePresenter.AllStates);
        Assert.Contains(GameStatePresenter.UnavailableState, GameStatePresenter.AllStates);
        Assert.Contains(GameStatePresenter.UnknownState, GameStatePresenter.AllStates);
    }

    [Fact]
    public void UnconfiguredSnapshot_IsUnconfigured()
    {
        Assert.Equal(
            GameStatePresenter.UnconfiguredState,
            GameStatePresenter.GetStateId(HockeySnapshot.Unconfigured));
    }

    [Fact]
    public void OkWithoutSelection_IsNoGame()
    {
        var snapshot = new HockeySnapshot
        {
            Status = HockeyDataStatus.Ok,
            Selection = GameSelection.None(),
        };

        Assert.Equal(GameStatePresenter.NoGameState, GameStatePresenter.GetStateId(snapshot));
    }

    [Fact]
    public void UnavailableWithoutSelection_IsUnavailable()
    {
        Assert.Equal(
            GameStatePresenter.UnavailableState,
            GameStatePresenter.GetStateId(HockeySnapshot.Unavailable));
    }

    [Fact]
    public void UnresolvedSelection_IsUnavailable()
    {
        var snapshot = new HockeySnapshot
        {
            Status = HockeyDataStatus.Ok,
            Selection = GameSelection.InvalidRequest("bad response"),
        };

        Assert.Equal(GameStatePresenter.UnavailableState, GameStatePresenter.GetStateId(snapshot));
    }

    [Theory]
    [InlineData(NhlGameState.Scheduled, "scheduled")]
    [InlineData(NhlGameState.PreGame, "scheduled")]
    [InlineData(NhlGameState.Live, "live")]
    [InlineData(NhlGameState.Critical, "live")]
    [InlineData(NhlGameState.Final, "final")]
    [InlineData(NhlGameState.Postponed, "postponed")]
    [InlineData(NhlGameState.Canceled, "canceled")]
    [InlineData(NhlGameState.Suspended, "unknown")]
    [InlineData(NhlGameState.Unknown, "unknown")]
    public void ResolvedState_MapsToTheExpectedLabel(NhlGameState state, string expected)
    {
        var snapshot = new HockeySnapshot
        {
            Status = HockeyDataStatus.Ok,
            Selection = GameSelection.Resolved(1, state),
        };

        Assert.Equal(expected, GameStatePresenter.GetStateId(snapshot));
    }

    [Fact]
    public void LiveGameInIntermission_IsIntermission()
    {
        var landing = SyntheticNhlModels.Landing(
            1,
            "LIVE",
            period: SyntheticNhlModels.Period(1, "REG"),
            clock: SyntheticNhlModels.Clock(1200, running: false, inIntermission: true));

        var snapshot = new HockeySnapshot
        {
            Status = HockeyDataStatus.Ok,
            Selection = GameSelection.Resolved(1, NhlGameState.Live, landing: landing),
        };

        Assert.Equal(GameStatePresenter.IntermissionState, GameStatePresenter.GetStateId(snapshot));
    }

    [Fact]
    public void StaleSnapshot_KeepsTheLastVerifiedState()
    {
        var landing = SyntheticNhlModels.Landing(1, "LIVE");
        var snapshot = new HockeySnapshot
        {
            Status = HockeyDataStatus.Stale,
            Selection = GameSelection.Resolved(1, NhlGameState.Live, landing: landing),
            LastSuccessUtc = DateTimeOffset.UtcNow.AddMinutes(-5),
            ErrorMessage = "transient failure",
        };

        Assert.Equal(GameStatePresenter.LiveState, GameStatePresenter.GetStateId(snapshot));
        Assert.Equal(GameStatePresenter.LiveState, snapshot.StateId);
    }
}
