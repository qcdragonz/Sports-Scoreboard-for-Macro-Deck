using HockeyLiveScores.Nhl;
using HockeyLiveScores.Nhl.Models;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class GameResolverTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 5, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public void FavoriteTeam_PrefersTheLiveGame()
    {
        var schedule = SyntheticNhlModels.Schedule(
            SyntheticNhlModels.ScheduleGame(1, "FUT", Now.AddHours(3)),
            SyntheticNhlModels.ScheduleGame(2, "LIVE", Now.AddHours(-1)));

        var selection = GameResolver.ResolveFavoriteTeam(
            schedule,
            "TOR",
            new GameResolutionContext { NowUtc = Now });

        Assert.Equal(GameSelectionStatus.Resolved, selection.Status);
        Assert.Equal(2, selection.GameId);
        Assert.Equal(NhlGameState.Live, selection.State);
        Assert.NotNull(selection.ScheduleGame);
    }

    [Fact]
    public void FavoriteTeam_TreatsCriticalAsLive()
    {
        var schedule = SyntheticNhlModels.Schedule(
            SyntheticNhlModels.ScheduleGame(1, "CRIT", Now.AddHours(-1)));

        var selection = GameResolver.ResolveFavoriteTeam(
            schedule,
            "TOR",
            new GameResolutionContext { NowUtc = Now });

        Assert.Equal(GameSelectionStatus.Resolved, selection.Status);
        Assert.Equal(NhlGameState.Critical, selection.State);
    }

    [Fact]
    public void FavoriteTeam_ChoosesNextScheduledGameWhenFinalIsNotObserved()
    {
        var schedule = SyntheticNhlModels.Schedule(
            SyntheticNhlModels.ScheduleGame(1, "FINAL", Now.AddHours(-3), homeScore: 1, awayScore: 2),
            SyntheticNhlModels.ScheduleGame(2, "FUT", Now.AddHours(3)));

        var selection = GameResolver.ResolveFavoriteTeam(
            schedule,
            "TOR",
            new GameResolutionContext { NowUtc = Now });

        Assert.Equal(2, selection.GameId);
        Assert.Equal(NhlGameState.Scheduled, selection.State);
    }

    [Fact]
    public void FavoriteTeam_ShowsFinalWithinTheTwoHourWindow()
    {
        var schedule = SyntheticNhlModels.Schedule(
            SyntheticNhlModels.ScheduleGame(1, "FINAL", Now.AddHours(-3), homeScore: 1, awayScore: 2),
            SyntheticNhlModels.ScheduleGame(2, "FUT", Now.AddHours(20)));

        var selection = GameResolver.ResolveFavoriteTeam(
            schedule,
            "TOR",
            new GameResolutionContext
            {
                NowUtc = Now,
                FinalObservation = new FinalObservation(1, Now.AddHours(-1)),
            });

        Assert.Equal(1, selection.GameId);
        Assert.Equal(NhlGameState.Final, selection.State);
    }

    [Fact]
    public void FavoriteTeam_HidesFinalAfterTheWindow()
    {
        var schedule = SyntheticNhlModels.Schedule(
            SyntheticNhlModels.ScheduleGame(1, "FINAL", Now.AddHours(-4), homeScore: 1, awayScore: 2),
            SyntheticNhlModels.ScheduleGame(2, "FUT", Now.AddHours(20)));

        var selection = GameResolver.ResolveFavoriteTeam(
            schedule,
            "TOR",
            new GameResolutionContext
            {
                NowUtc = Now,
                FinalObservation = new FinalObservation(1, Now.AddHours(-3)),
            });

        Assert.Equal(2, selection.GameId);
        Assert.Equal(NhlGameState.Scheduled, selection.State);
    }

    [Fact]
    public void FavoriteTeam_IgnoresFinalObservationForAnotherGame()
    {
        var schedule = SyntheticNhlModels.Schedule(
            SyntheticNhlModels.ScheduleGame(1, "FINAL", Now.AddHours(-3), homeScore: 1, awayScore: 2),
            SyntheticNhlModels.ScheduleGame(2, "FUT", Now.AddHours(3)));

        var selection = GameResolver.ResolveFavoriteTeam(
            schedule,
            "TOR",
            new GameResolutionContext
            {
                NowUtc = Now,
                FinalObservation = new FinalObservation(999, Now.AddMinutes(-30)),
            });

        Assert.Equal(2, selection.GameId);
        Assert.Equal(NhlGameState.Scheduled, selection.State);
    }

    [Fact]
    public void FavoriteTeam_DoesNotPromoteUnknownStateUsingFinalObservation()
    {
        var schedule = SyntheticNhlModels.Schedule(
            SyntheticNhlModels.ScheduleGame(1, "XYZ", Now.AddHours(-1)),
            SyntheticNhlModels.ScheduleGame(2, "FUT", Now.AddHours(48)));

        var selection = GameResolver.ResolveFavoriteTeam(
            schedule,
            "TOR",
            new GameResolutionContext
            {
                NowUtc = Now,
                FinalObservation = new FinalObservation(1, Now.AddMinutes(-30)),
            });

        Assert.Equal(1, selection.GameId);
        Assert.Equal(NhlGameState.Unknown, selection.State);
        Assert.NotEqual(NhlGameState.Final, selection.State);
    }

    [Fact]
    public void FavoriteTeam_ShowsUpcomingPostponedGameRatherThanSkippingIt()
    {
        var schedule = SyntheticNhlModels.Schedule(
            SyntheticNhlModels.ScheduleGame(1, "PPD", Now.AddHours(2)),
            SyntheticNhlModels.ScheduleGame(2, "FUT", Now.AddHours(48)));

        var selection = GameResolver.ResolveFavoriteTeam(
            schedule,
            "TOR",
            new GameResolutionContext { NowUtc = Now });

        Assert.Equal(1, selection.GameId);
        Assert.Equal(NhlGameState.Postponed, selection.State);
    }

    [Fact]
    public void FavoriteTeam_ShowsRecentlyPostponedGameWithinLookback()
    {
        var schedule = SyntheticNhlModels.Schedule(
            SyntheticNhlModels.ScheduleGame(1, "PPD", Now.AddHours(-2)),
            SyntheticNhlModels.ScheduleGame(2, "FUT", Now.AddHours(48)));

        var selection = GameResolver.ResolveFavoriteTeam(
            schedule,
            "TOR",
            new GameResolutionContext { NowUtc = Now });

        Assert.Equal(1, selection.GameId);
        Assert.Equal(NhlGameState.Postponed, selection.State);
    }

    [Fact]
    public void FavoriteTeam_ShowsCanceledGame()
    {
        var schedule = SyntheticNhlModels.Schedule(
            SyntheticNhlModels.ScheduleGame(1, "CANC", Now.AddHours(2)),
            SyntheticNhlModels.ScheduleGame(2, "FUT", Now.AddHours(48)));

        var selection = GameResolver.ResolveFavoriteTeam(
            schedule,
            "TOR",
            new GameResolutionContext { NowUtc = Now });

        Assert.Equal(1, selection.GameId);
        Assert.Equal(NhlGameState.Canceled, selection.State);
    }

    [Fact]
    public void FavoriteTeam_UnknownStateRemainsUnknown()
    {
        var schedule = SyntheticNhlModels.Schedule(
            SyntheticNhlModels.ScheduleGame(1, "XYZ", Now.AddHours(2)),
            SyntheticNhlModels.ScheduleGame(2, "FUT", Now.AddHours(48)));

        var selection = GameResolver.ResolveFavoriteTeam(
            schedule,
            "TOR",
            new GameResolutionContext { NowUtc = Now });

        Assert.Equal(1, selection.GameId);
        Assert.Equal(NhlGameState.Unknown, selection.State);
        Assert.NotEqual(NhlGameState.Live, selection.State);
        Assert.NotEqual(NhlGameState.Final, selection.State);
        Assert.NotEqual(NhlGameState.Postponed, selection.State);
        Assert.NotEqual(NhlGameState.Canceled, selection.State);
    }

    [Fact]
    public void FavoriteTeam_UnknownGameStateCanUsePostponedScheduleState()
    {
        var schedule = SyntheticNhlModels.Schedule(
            SyntheticNhlModels.ScheduleGame(1, "XYZ", Now.AddHours(2), scheduleState: "PPD"));

        var selection = GameResolver.ResolveFavoriteTeam(
            schedule,
            "TOR",
            new GameResolutionContext { NowUtc = Now });

        Assert.Equal(1, selection.GameId);
        Assert.Equal(NhlGameState.Postponed, selection.State);
    }

    [Fact]
    public void FavoriteTeam_AcceptsLowercaseTeam()
    {
        var schedule = SyntheticNhlModels.Schedule(
            SyntheticNhlModels.ScheduleGame(1, "FUT", Now.AddHours(2)));

        var selection = GameResolver.ResolveFavoriteTeam(
            schedule,
            "tor",
            new GameResolutionContext { NowUtc = Now });

        Assert.Equal(GameSelectionStatus.Resolved, selection.Status);
        Assert.Equal(1, selection.GameId);
    }

    [Fact]
    public void FavoriteTeam_RejectsUnknownTeam()
    {
        var schedule = SyntheticNhlModels.Schedule(
            SyntheticNhlModels.ScheduleGame(1, "FUT", Now.AddHours(2)));

        var selection = GameResolver.ResolveFavoriteTeam(
            schedule,
            "ZZZ",
            new GameResolutionContext { NowUtc = Now });

        Assert.Equal(GameSelectionStatus.InvalidRequest, selection.Status);
    }

    [Fact]
    public void FavoriteTeam_NoGamesReturnsNone()
    {
        var selection = GameResolver.ResolveFavoriteTeam(
            SyntheticNhlModels.Schedule(),
            "TOR",
            new GameResolutionContext { NowUtc = Now });

        Assert.Equal(GameSelectionStatus.None, selection.Status);
        Assert.Null(selection.GameId);
    }

    [Fact]
    public void FavoriteTeam_UnobservedFinalWithNoNextGameReturnsNone()
    {
        var schedule = SyntheticNhlModels.Schedule(
            SyntheticNhlModels.ScheduleGame(1, "FINAL", Now.AddHours(-3)));

        var selection = GameResolver.ResolveFavoriteTeam(
            schedule,
            "TOR",
            new GameResolutionContext { NowUtc = Now });

        Assert.Equal(GameSelectionStatus.None, selection.Status);
    }

    [Fact]
    public void PinnedGame_ResolvesTheRequestedGameDirectly()
    {
        var landing = SyntheticNhlModels.Landing(2026020471, "FUT");

        var selection = GameResolver.ResolvePinned(2026020471, landing);

        Assert.Equal(GameSelectionStatus.Resolved, selection.Status);
        Assert.Equal(2026020471, selection.GameId);
        Assert.Equal(NhlGameState.Scheduled, selection.State);
        Assert.Same(landing, selection.Landing);
    }

    [Fact]
    public void PinnedGame_DoesNotApplyTheFavoriteFinalWindow()
    {
        var landing = SyntheticNhlModels.Landing(2026010007, "FINAL");

        var selection = GameResolver.ResolvePinned(2026010007, landing);

        Assert.Equal(GameSelectionStatus.Resolved, selection.Status);
        Assert.Equal(NhlGameState.Final, selection.State);
    }

    [Fact]
    public void PinnedGame_RejectsInvalidId()
    {
        var selection = GameResolver.ResolvePinned(123, null);

        Assert.Equal(GameSelectionStatus.InvalidRequest, selection.Status);
    }

    [Fact]
    public void PinnedGame_ReportsUnavailableWhenResponseIsMissing()
    {
        var selection = GameResolver.ResolvePinned(2026020471, null);

        Assert.Equal(GameSelectionStatus.Unavailable, selection.Status);
    }

    [Fact]
    public void PinnedGame_RejectsMismatchedResponse()
    {
        var landing = SyntheticNhlModels.Landing(2026020472, "FUT");

        var selection = GameResolver.ResolvePinned(2026020471, landing);

        Assert.Equal(GameSelectionStatus.InvalidRequest, selection.Status);
    }

    [Fact]
    public void PinnedGame_RejectsResponseWithoutId()
    {
        var landing = new NhlGameLandingResponse { GameState = "FUT" };

        var selection = GameResolver.ResolvePinned(2026020471, landing);

        Assert.Equal(GameSelectionStatus.InvalidRequest, selection.Status);
    }

    [Fact]
    public void PinnedGame_UnknownStateRemainsUnknown()
    {
        var landing = SyntheticNhlModels.Landing(2026020471, "XYZ");

        var selection = GameResolver.ResolvePinned(2026020471, landing);

        Assert.Equal(GameSelectionStatus.Resolved, selection.Status);
        Assert.Equal(NhlGameState.Unknown, selection.State);
    }
}
