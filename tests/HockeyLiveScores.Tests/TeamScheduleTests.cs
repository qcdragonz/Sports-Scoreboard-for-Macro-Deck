using System.Globalization;
using HockeyLiveScores.Nhl;
using HockeyLiveScores.Nhl.Models;
using HockeyLiveScores.Runtime;
using HockeyLiveScores.Soccer;
using HockeyLiveScores.Soccer.Models;
using HockeyLiveScores.Sports;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Model.Serialization;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class TeamScheduleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    private static readonly UiSurface Surface = new()
    {
        Kind = UiSurfaceKinds.Dialog,
        SessionMode = UiSessionModes.Exclusive,
        Attributes = new Dictionary<string, System.Text.Json.JsonElement>(StringComparer.Ordinal),
    };

    [Fact]
    public void Classifier_SeparatesRecentLiveAndUpcomingAcrossDateBoundaries()
    {
        var games = new List<TeamScheduleGame>
        {
            Game("yesterday", Now.AddDays(-1), final: true, home: true, teamScore: 3, opponentScore: 2),
            Game("today", Now.AddHours(-2), final: true, home: false, teamScore: 1, opponentScore: 2),
            Game("live", Now.AddMinutes(-30), live: true, home: true, teamScore: 1, opponentScore: 0),
            Game("old1", Now.AddDays(-2), final: true, home: true, teamScore: 0, opponentScore: 1),
            Game("old2", Now.AddDays(-3), final: true, home: true, teamScore: 2, opponentScore: 1),
            Game("old3", Now.AddDays(-4), final: true, home: true, teamScore: 1, opponentScore: 0),
            Game("tomorrow", Now.AddDays(1), scheduled: true, home: false),
            Game("plus2", Now.AddDays(2), scheduled: true, home: true),
            Game("plus3", Now.AddDays(3), scheduled: true, home: true),
            Game("plus4", Now.AddDays(4), scheduled: true, home: true),
        };

        var snapshot = TeamScheduleClassifier.Classify(
            SportsIds.Nhl,
            "MTL",
            "Montreal Canadiens",
            games,
            Now);

        Assert.Equal("live", snapshot.Live?.Game.GameKey);
        Assert.Equal(3, snapshot.RecentResults.Count);
        Assert.Equal("today", snapshot.RecentResults[0].Game.GameKey);
        Assert.Equal("yesterday", snapshot.RecentResults[1].Game.GameKey);
        Assert.Equal("old1", snapshot.RecentResults[2].Game.GameKey);
        Assert.Equal("L", snapshot.RecentResults[0].Result);
        Assert.Equal("W", snapshot.RecentResults[1].Result);
        Assert.Equal(3, snapshot.Upcoming.Count);
        Assert.Equal("tomorrow", snapshot.Upcoming[0].Game.GameKey);
        Assert.Equal("plus2", snapshot.Upcoming[1].Game.GameKey);
        Assert.Equal("plus3", snapshot.Upcoming[2].Game.GameKey);
    }

    [Fact]
    public void Classifier_KeepsPostponedGamesInUpcomingWithoutFabricatedScores()
    {
        var postponed = new TeamScheduleGame
        {
            Game = new SportGame
            {
                GameKey = "postponed",
                SportId = SportsIds.Nhl,
                AwayAbbreviation = "MTL",
                HomeAbbreviation = "OTT",
                StatusText = "Postponed",
                StatusLine = "Postponed",
                StartTimeUtc = Now.AddDays(1),
                IsScheduled = false,
            },
            TeamAbbreviation = "MTL",
            IsHome = false,
            OpponentAbbreviation = "OTT",
        };

        var snapshot = TeamScheduleClassifier.Classify(
            SportsIds.Nhl,
            "MTL",
            "Montreal Canadiens",
            [postponed],
            Now);

        var game = Assert.Single(snapshot.Upcoming);
        Assert.Equal("postponed", game.Game.GameKey);
        Assert.Null(game.TeamScore);
        Assert.Null(game.OpponentScore);
        Assert.Equal("Postponed", game.Game.StatusText);
    }

    [Fact]
    public async Task Montreal_YesterdayFinal_AndNextGame_AreShownInsteadOfEmptyToday()
    {
        var api = new FakeNhlApiClient
        {
            ClubSchedule = new NhlClubScheduleResponse
            {
                Games =
                [
                    NhlGame(2026020001, new DateTimeOffset(2026, 12, 6, 23, 0, 0, TimeSpan.Zero), "FINAL", "MTL", 3, "OTT", 2),
                    NhlGame(2026020002, new DateTimeOffset(2026, 12, 9, 0, 0, 0, TimeSpan.Zero), "FUT", "BOS", null, "MTL", null),
                    NhlGame(2026020003, new DateTimeOffset(2026, 12, 4, 0, 0, 0, TimeSpan.Zero), "FINAL", "MTL", 1, "TOR", 4),
                ],
            },
        };
        var service = new HockeyScoreboardService(
            api,
            new ManualTimeProvider(Now),
            TimeZoneInfo.Utc,
            CultureInfo.InvariantCulture,
            NullLogger<HockeyScoreboardService>.Instance);

        var schedule = await service.GetTeamScheduleAsync("MTL", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("Montreal Canadiens", schedule.TeamName);
        Assert.Null(schedule.Live);
        Assert.Equal(2, schedule.RecentResults.Count);
        Assert.Equal("2026020001", schedule.RecentResults[0].Game.GameKey);
        Assert.Equal("W", schedule.RecentResults[0].Result);
        Assert.Equal("OTT", schedule.RecentResults[0].OpponentAbbreviation);
        Assert.True(schedule.RecentResults[0].IsHome);
        var next = Assert.Single(schedule.Upcoming);
        Assert.Equal("2026020002", next.Game.GameKey);
        Assert.Equal("BOS", next.OpponentAbbreviation);
        Assert.False(next.IsHome);
        Assert.NotNull(next.StartTimeLocal);
    }

    [Fact]
    public async Task SoccerService_TeamScheduleUsesSeasonMatchesAndTeamName()
    {
        var api = new FakeSoccerApiClient
        {
            Teams =
            [
                new SoccerTeamDto { TeamId = 19, TeamName = "Team Alpha", ShortName = "Alpha" },
                new SoccerTeamDto { TeamId = 20, TeamName = "Team Beta", ShortName = "Beta" },
            ],
            Matches =
            [
                new SoccerMatchDto
                {
                    MatchId = 1,
                    MatchDateTimeUtc = "2026-12-06T18:00:00Z",
                    MatchIsFinished = true,
                    LeagueSeason = 2026,
                    Team1 = new SoccerTeamDto { TeamId = 19, TeamName = "Team Alpha" },
                    Team2 = new SoccerTeamDto { TeamId = 20, TeamName = "Team Beta" },
                    MatchResults =
                    [
                        new SoccerResultDto
                        {
                            ResultTypeId = 2,
                            ResultTypeKind = "After90Minutes",
                            PointsTeam1 = 2,
                            PointsTeam2 = 1,
                        },
                    ],
                },
                new SoccerMatchDto
                {
                    MatchId = 2,
                    MatchDateTimeUtc = "2026-12-09T18:00:00Z",
                    MatchIsFinished = false,
                    LeagueSeason = 2026,
                    Team1 = new SoccerTeamDto { TeamId = 20, TeamName = "Team Beta" },
                    Team2 = new SoccerTeamDto { TeamId = 19, TeamName = "Team Alpha" },
                },
            ],
        };
        var service = new SoccerScoreboardService(
            api,
            new ManualTimeProvider(Now),
            TimeZoneInfo.Utc,
            CultureInfo.InvariantCulture,
            NullLogger<SoccerScoreboardService>.Instance);

        var schedule = await service.GetTeamScheduleAsync(
            "19",
            "pl",
            2026,
            TestContext.Current.CancellationToken);

        Assert.Equal("Team Alpha", schedule.TeamName);
        var recent = Assert.Single(schedule.RecentResults);
        Assert.Equal("1", recent.Game.GameKey);
        Assert.Equal("W", recent.Result);
        Assert.Equal("20", recent.OpponentAbbreviation);
        Assert.True(recent.IsHome);
        var next = Assert.Single(schedule.Upcoming);
        Assert.Equal("2", next.Game.GameKey);
        Assert.Equal("20", next.OpponentAbbreviation);
        Assert.False(next.IsHome);
    }

    [Fact]
    public async Task TeamView_ShowsSectionsAndOpensGameCenterForHistoricalGame()
    {
        var provider = new FakeTeamProvider();
        var registry = new SportsRegistry([provider]);
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default with
            {
                SportId = SportsIds.Nba,
                TeamScope = HockeyScoreboardConfiguration.TeamScopeSelected,
                Teams = ["BOS"],
            });
        var gameCenter = new GameCenterController(registry, configuration);
        using var teamSchedule = new TeamScheduleController(
            registry,
            configuration,
            new ManualTimeProvider(Now));
        await TestWait.UntilAsync(
            () => teamSchedule.State.Value.Status == SportsDataStatus.Ok,
            "team schedule");

        var host = UiTestHost.Render(
            HockeySportsCenterView.Build(registry, configuration, Surface, null, gameCenter, teamSchedule),
            Surface);
        host.SetBox(8, 10);

        Assert.Contains("Boston Celtics schedule", host.Describe(), StringComparison.Ordinal);
        Assert.Contains("Widget.LiveNow", host.Describe(), StringComparison.Ordinal);
        Assert.Contains("Widget.RecentResults", host.Describe(), StringComparison.Ordinal);
        Assert.Contains("Widget.UpcomingGames", host.Describe(), StringComparison.Ordinal);
        Assert.Contains("@ New York Knicks", host.Describe(), StringComparison.Ordinal);
        Assert.DoesNotContain("state-live", host.Describe(), StringComparison.Ordinal);

        var row = host.ByType("ui.button")
            .First(button => button.Id.Contains("ts-game-recent-1", StringComparison.Ordinal));
        row.Raise(UiComponentEvents.Press);
        Assert.Equal("recent-1", gameCenter.SelectedGameKey.Value);
        Assert.NotNull(gameCenter.SelectedGame);
        Assert.Equal("NY", gameCenter.SelectedGame!.HomeAbbreviation);
    }

    [Fact]
    public async Task TeamScheduleDialog_StaysBelowHostEnvelopeLimit()
    {
        var provider = new FakeTeamProvider();
        var registry = new SportsRegistry([provider]);
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default with
            {
                SportId = SportsIds.Nba,
                TeamScope = HockeyScoreboardConfiguration.TeamScopeSelected,
                Teams = ["BOS"],
            });
        var gameCenter = new GameCenterController(registry, configuration);
        using var teamSchedule = new TeamScheduleController(
            registry,
            configuration,
            new ManualTimeProvider(Now));
        await TestWait.UntilAsync(
            () => teamSchedule.State.Value.Status == SportsDataStatus.Ok,
            "team schedule");

        var host = UiTestHost.Render(
            HockeySportsCenterView.Build(registry, configuration, Surface, null, gameCenter, teamSchedule),
            Surface);
        host.SetBox(8, 10);
        var bytes = UiCanonicalJson.SerializeToUtf8Bytes(host.View.Tree).Length;
        Assert.True(bytes < 262_144, $"Team schedule dialog tree was {bytes} bytes.");
    }

    private static TeamScheduleGame Game(
        string key,
        DateTimeOffset start,
        bool final = false,
        bool live = false,
        bool scheduled = false,
        bool home = true,
        int? teamScore = null,
        int? opponentScore = null)
    {
        var game = new SportGame
        {
            GameKey = key,
            SportId = SportsIds.Nhl,
            AwayAbbreviation = home ? "OPP" : "MTL",
            HomeAbbreviation = home ? "MTL" : "OPP",
            AwayScore = home ? opponentScore : teamScore,
            HomeScore = home ? teamScore : opponentScore,
            StatusText = final ? "Final" : live ? "Live" : scheduled ? "Scheduled" : "Unknown",
            StatusLine = final ? "Final" : live ? "Live 3rd 10:00" : scheduled ? "Scheduled · 7:00 PM" : "Unknown",
            StartTimeUtc = start,
            IsFinal = final,
            IsLive = live,
            IsScheduled = scheduled,
        };
        return new TeamScheduleGame
        {
            Game = game,
            TeamAbbreviation = "MTL",
            IsHome = home,
            OpponentAbbreviation = "OPP",
            OpponentName = "Opponent",
            TeamScore = teamScore,
            OpponentScore = opponentScore,
            Result = final ? TeamScheduleClassifier.ResultFor(teamScore, opponentScore) : null,
        };
    }

    private static NhlScheduleGame NhlGame(
        long id,
        DateTimeOffset start,
        string state,
        string home,
        int? homeScore,
        string away,
        int? awayScore) => new()
    {
        Id = id,
        StartTimeUtc = start,
        GameState = state,
        GameScheduleState = "OK",
        GameType = 2,
        HomeTeam = new NhlTeam { Abbreviation = home, Score = homeScore },
        AwayTeam = new NhlTeam { Abbreviation = away, Score = awayScore },
        PeriodDescriptor = state == "FINAL" ? new NhlPeriodDescriptor { Number = 3, PeriodType = "REG" } : null,
    };

    private sealed class FakeNhlApiClient : INhlApiClient
    {
        public NhlClubScheduleResponse ClubSchedule { get; set; } = new();

        public Task<NhlGameLandingResponse> GetGameLandingAsync(long gameId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<NhlClubScheduleResponse> GetClubScheduleAsync(string teamAbbreviation, CancellationToken cancellationToken = default) =>
            Task.FromResult(ClubSchedule);

        public Task<NhlDailyScoreResponse> GetDailyScoresAsync(DateOnly requestedDate, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<NhlPlayByPlayResponse> GetPlayByPlayAsync(long gameId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class FakeSoccerApiClient : ISoccerApiClient
    {
        public IReadOnlyList<SoccerTeamDto> Teams { get; set; } = [];
        public IReadOnlyList<SoccerMatchDto> Matches { get; set; } = [];

        public Task<IReadOnlyList<SoccerLeagueDto>> GetAvailableLeaguesAsync(int season, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SoccerLeagueDto>>([]);

        public Task<IReadOnlyList<SoccerTeamDto>> GetAvailableTeamsAsync(string leagueShortcut, int season, CancellationToken cancellationToken = default) =>
            Task.FromResult(Teams);

        public Task<IReadOnlyList<SoccerMatchDto>> GetMatchesAsync(string leagueShortcut, int season, CancellationToken cancellationToken = default) =>
            Task.FromResult(Matches);

        public Task<IReadOnlyList<SoccerMatchDto>> GetMatchesAsync(string leagueShortcut, int season, int groupOrderId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Matches);

        public Task<SoccerMatchDto?> GetMatchAsync(long matchId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Matches.FirstOrDefault(match => match.MatchId == matchId));

        public Task<string?> GetLastChangeAsync(string leagueShortcut, int season, int groupOrderId, CancellationToken cancellationToken = default) =>
            Task.FromResult<string?>(null);
    }

    private sealed class FakeTeamProvider : ISportsScoreboardService, IGameCenterProvider, ITeamScheduleProvider
    {
        private readonly Dictionary<string, UiState<GameCenterSnapshot>> _states = new(StringComparer.Ordinal);

        public string SportId => SportsIds.Nba;
        public string DisplayName => "NBA";
        public IReadOnlyList<SportTeam> Teams => [];
        public UiState<SportsScoreboardSnapshot> SportsState { get; } = new(new SportsScoreboardSnapshot { SportId = SportsIds.Nba });
        public Task StartAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task StopAsync() => Task.CompletedTask;
        public IDisposable Acquire() => new NoopLease();

        public Task<TeamScheduleSnapshot> GetTeamScheduleAsync(
            string teamAbbreviation,
            string? competitionId = null,
            int? season = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new TeamScheduleSnapshot
            {
                SportId = SportsIds.Nba,
                TeamAbbreviation = "BOS",
                TeamName = "Boston Celtics",
                RecentResults =
                [
                    new TeamScheduleGame
                    {
                        Game = new SportGame
                        {
                            GameKey = "recent-1",
                            SportId = SportsIds.Nba,
                            AwayAbbreviation = "BOS",
                            HomeAbbreviation = "NY",
                            AwayScore = 108,
                            HomeScore = 99,
                            StatusText = "Final",
                            StatusLine = "Final",
                            IsFinal = true,
                            StartTimeUtc = Now.AddDays(-1),
                        },
                        TeamAbbreviation = "BOS",
                        IsHome = false,
                        OpponentAbbreviation = "NY",
                        OpponentName = "New York Knicks",
                        TeamScore = 108,
                        OpponentScore = 99,
                        Result = "W",
                    },
                ],
                Live = null,
                Upcoming =
                [
                    new TeamScheduleGame
                    {
                        Game = new SportGame
                        {
                            GameKey = "upcoming-1",
                            SportId = SportsIds.Nba,
                            AwayAbbreviation = "MIA",
                            HomeAbbreviation = "BOS",
                            StatusText = "Scheduled",
                            StatusLine = "7:30 PM",
                            IsScheduled = true,
                            StartTimeUtc = Now.AddDays(2),
                        },
                        TeamAbbreviation = "BOS",
                        IsHome = true,
                        OpponentAbbreviation = "MIA",
                        OpponentName = "Miami Heat",
                        StartTimeLocal = "7:30 PM",
                    },
                ],
                Status = SportsDataStatus.Ok,
                CoverageNote = "test schedule",
            });

        public UiState<GameCenterSnapshot> StateForGame(string gameKey)
        {
            if (!_states.TryGetValue(gameKey, out var state))
            {
                state = new UiState<GameCenterSnapshot>(new GameCenterSnapshot
                {
                    GameKey = gameKey,
                    SportId = SportsIds.Nba,
                    Status = GameCenterStatus.Loading,
                });
                _states[gameKey] = state;
            }

            return state;
        }

        public IDisposable AcquireGame(string gameKey) => new NoopLease();

        private sealed class NoopLease : IDisposable
        {
            public void Dispose()
            {
            }
        }
    }
}
