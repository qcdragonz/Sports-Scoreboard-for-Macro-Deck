using System.Globalization;
using System.Text.Json;
using HockeyLiveScores.Nba;
using HockeyLiveScores.Nba.Models;
using HockeyLiveScores.Runtime;
using HockeyLiveScores.Sports;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace HockeyLiveScores.Tests;

/// <summary>
/// Regression coverage for the two ESPN NBA score shapes and the team-focused schedule mapping.
/// The fixtures are captures of the live provider response; the live variant is a real event whose
/// status and score shape were changed to the live/object form so the parser path is exercised
/// without depending on a game being in progress when the suite runs.
/// </summary>
public sealed class NbaScheduleCompatibilityTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 20, 0, 0, TimeSpan.Zero);
    private static readonly UiSurface Surface = new()
    {
        Kind = UiSurfaceKinds.Dialog,
        SessionMode = UiSessionModes.Exclusive,
        Attributes = new Dictionary<string, JsonElement>(StringComparer.Ordinal),
    };
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Theory]
    [InlineData("\"108\"", "108")]
    [InlineData("108", "108")]
    [InlineData("108.0", "108")]
    [InlineData("{\"value\":103.0,\"displayValue\":\"103\"}", "103")]
    [InlineData("{\"value\":101.0}", "101")]
    [InlineData("{\"value\":\"105\"}", "105")]
    [InlineData("{\"displayValue\":104}", "104")]
    [InlineData("{\"value\":null,\"displayValue\":null}", null)]
    [InlineData("{\"displayValue\":\"-\"}", "-")]
    [InlineData("null", null)]
    [InlineData("true", null)]
    [InlineData("[1,2]", null)]
    public void NbaScoreConverter_NormalizesStringNumberObjectAndUnexpectedShapes(
        string scoreJson,
        string? expected)
    {
        var json = $$"""
        {
          "events": [
            {
              "id": "score-shape",
              "competitions": [
                {
                  "competitors": [
                    { "homeAway": "home", "score": {{scoreJson}}, "team": { "abbreviation": "BOS" } },
                    { "homeAway": "away", "score": "0", "team": { "abbreviation": "NYK" } }
                  ]
                }
              ]
            }
          ]
        }
        """;

        var response = JsonSerializer.Deserialize<NbaScoreboardResponse>(json, JsonOptions);

        var competitor = Assert.Single(
            response!.Events![0].Competitions![0].Competitors!,
            item => item.HomeAway == "home");
        Assert.Equal(expected, competitor.Score);
    }

    [Fact]
    public void NbaGameCenter_LiveFixtureRendersHeaderTimelineAndScoreBadges()
    {
        var response = LoadSummary("espn-summary-401937102-live.json");
        var snapshot = GameCenterMappers.MapNba(response, null, Now);
        var provider = new FixedGameCenterProvider(snapshot);
        var registry = new SportsRegistry([provider]);
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default with { SportId = SportsIds.Nba });
        using var controller = new GameCenterController(registry, configuration);
        controller.Select("401937102", "SAC", "DEN");
        var host = UiTestHost.Render(
            HockeyGameCenterView.Build(controller, "narrow", "Dec 6, 2026"),
            Surface);
        host.SetBox(16, 9);

        Assert.NotEmpty(host.ByText("Live 4:58 - 4th Quarter"));
        Assert.NotEmpty(host.ByText("Sacramento Kings"));
        Assert.NotEmpty(host.ByText("Denver Nuggets"));
        Assert.NotEmpty(host.ByText("86"));
        Assert.NotEmpty(host.ByText("102"));
        Assert.Contains("GameCenter.Timeline", host.Describe(), StringComparison.Ordinal);
        Assert.NotEmpty(host.ByText("SCORE"));
    }

    [Fact]
    public void NbaGameCenter_HistoricalFinalUsesProviderStatusAndFullNames()
    {
        var response = LoadSummary("espn-summary-401937097-final.json");

        var snapshot = GameCenterMappers.MapNba(response, null, Now);

        Assert.Equal("401937097", snapshot.GameKey);
        Assert.True(snapshot.IsFinal);
        Assert.False(snapshot.IsScheduled);
        Assert.False(snapshot.IsLive);
        Assert.Equal("Final", snapshot.StatusLine);
        Assert.Equal("Milwaukee Bucks", snapshot.AwayName);
        Assert.Equal("Utah Jazz", snapshot.HomeName);
        Assert.Equal("MIL", snapshot.AwayAbbreviation);
        Assert.Equal("UTAH", snapshot.HomeAbbreviation);
        Assert.Equal(109, snapshot.AwayScore);
        Assert.Equal(136, snapshot.HomeScore);
        Assert.NotEmpty(snapshot.Events);
    }

    [Fact]
    public void NbaGameCenter_LiveSummaryUsesProviderStatusAndFullNames()
    {
        var response = LoadSummary("espn-summary-401937102-live.json");

        var snapshot = GameCenterMappers.MapNba(response, null, Now);

        Assert.True(snapshot.IsLive);
        Assert.False(snapshot.IsFinal);
        Assert.False(snapshot.IsScheduled);
        Assert.Equal("Live 4:58 - 4th Quarter", snapshot.StatusLine);
        Assert.Equal("Sacramento Kings", snapshot.AwayName);
        Assert.Equal("Denver Nuggets", snapshot.HomeName);
        Assert.Equal(86, snapshot.AwayScore);
        Assert.Equal(102, snapshot.HomeScore);
    }

    [Fact]
    public void NbaGameCenter_ScheduledSummaryUsesScheduledStatusAndNoScores()
    {
        var response = LoadSummary("espn-summary-401937103-scheduled.json");

        var snapshot = GameCenterMappers.MapNba(response, null, Now);

        Assert.True(snapshot.IsScheduled);
        Assert.False(snapshot.IsFinal);
        Assert.False(snapshot.IsLive);
        Assert.Equal("Scheduled", snapshot.StatusLine);
        Assert.Equal("Miami Heat", snapshot.AwayName);
        Assert.Equal("Indiana Pacers", snapshot.HomeName);
        Assert.Null(snapshot.AwayScore);
        Assert.Null(snapshot.HomeScore);
        Assert.Empty(snapshot.Events);
    }

    [Fact]
    public void NbaGameCenter_OvertimeFinalKeepsOvertimeDescription()
    {
        const string json = """
        {
          "header": {
            "competitions": [
              {
                "status": { "type": { "state": "post", "description": "Final/OT", "detail": "Final/OT" } },
                "competitors": [
                  { "homeAway": "home", "score": "118", "team": { "abbreviation": "BOS", "displayName": "Boston Celtics" } },
                  { "homeAway": "away", "score": "112", "team": { "abbreviation": "MIA", "displayName": "Miami Heat" } }
                ]
              }
            ]
          }
        }
        """;

        var response = JsonSerializer.Deserialize<NbaSummaryResponse>(json, JsonOptions)!;
        var snapshot = GameCenterMappers.MapNba(response, null, Now);

        Assert.True(snapshot.IsFinal);
        Assert.Equal("Final (OT)", snapshot.StatusLine);
        Assert.Equal(112, snapshot.AwayScore);
        Assert.Equal(118, snapshot.HomeScore);
    }

    [Fact]
    public async Task NbaService_UpcomingUtahGamesUseScheduledStatus()
    {
        var fixture = LoadFixture("espn-team-schedule-utah-2027.json");
        var api = new ScriptedNbaApiClient
        {
            TeamScheduleHandler = (_, _, _) => Task.FromResult(fixture),
        };
        var service = new NbaScoreboardService(
            api,
            new ManualTimeProvider(Now),
            TimeZoneInfo.Utc,
            CultureInfo.InvariantCulture,
            NullLogger<NbaScoreboardService>.Instance);

        var schedule = await service.GetTeamScheduleAsync(
            "UTAH",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(3, schedule.Upcoming.Count);
        Assert.All(schedule.Upcoming, game =>
        {
            Assert.True(game.Game.IsScheduled);
            Assert.Equal("Scheduled", game.Game.StatusText);
            Assert.StartsWith("Scheduled", game.Game.StatusLine, StringComparison.Ordinal);
            Assert.Null(game.TeamScore);
            Assert.Null(game.OpponentScore);
        });
    }

    [Theory]
    [InlineData("STATUS_POSTPONED", "Postponed")]
    [InlineData("STATUS_CANCELED", "Canceled")]
    [InlineData("STATUS_DELAYED", "Delayed")]
    public async Task NbaService_ExceptionalUpcomingStatesKeepProviderStatusWithoutScores(
        string providerName,
        string expectedStatus)
    {
        var api = new ScriptedNbaApiClient
        {
            TeamScheduleHandler = (_, _, _) => Task.FromResult(SyntheticNbaModels.Scoreboard(
                SyntheticNbaModels.Event(
                    "exceptional",
                    "2026-12-08T00:00Z",
                    "pre",
                    description: expectedStatus,
                    name: providerName,
                    home: "BOS",
                    away: "NYK"))),
        };
        var service = new NbaScoreboardService(
            api,
            new ManualTimeProvider(Now),
            TimeZoneInfo.Utc,
            CultureInfo.InvariantCulture,
            NullLogger<NbaScoreboardService>.Instance);

        var schedule = await service.GetTeamScheduleAsync(
            "BOS",
            cancellationToken: TestContext.Current.CancellationToken);

        var exceptional = Assert.Single(schedule.Upcoming);
        Assert.Equal(expectedStatus, exceptional.Game.StatusText);
        Assert.False(exceptional.Game.IsScheduled);
        Assert.Null(exceptional.TeamScore);
        Assert.Null(exceptional.OpponentScore);
    }

    [Fact]
    public void NbaScoreConverter_MissingScorePropertyBecomesNull()
    {
        const string json = """
        {
          "events": [
            {
              "id": "missing-score",
              "competitions": [
                {
                  "competitors": [
                    { "homeAway": "home", "team": { "abbreviation": "BOS" } },
                    { "homeAway": "away", "score": "0", "team": { "abbreviation": "NYK" } }
                  ]
                }
              ]
            }
          ]
        }
        """;

        var response = JsonSerializer.Deserialize<NbaScoreboardResponse>(json, JsonOptions);

        Assert.Null(response!.Events![0].Competitions![0].Competitors![0].Score);
    }

    [Fact]
    public async Task NbaApiClient_TeamScheduleObjectScoresAreNotMalformedJson()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            StubHttpMessageHandler.JsonResponse(ReadFixture("espn-team-schedule-bos-2027.json")));
        using var http = NbaApiClient.CreateHttpClient(handler);
        var client = new NbaApiClient(http);

        var response = await client.GetTeamScheduleAsync(
            "BOS",
            2027,
            TestContext.Current.CancellationToken);

        Assert.Equal(82, response.Events?.Count);
        Assert.Contains(
            response.Events!,
            item => item.Competitions![0].Competitors!.Any(competitor => competitor.Score == "121"));
        Assert.Contains(
            response.Events!,
            item => item.Competitions![0].Competitors!.Any(competitor => competitor.Score is null));
        Assert.Equal(
            "https://site.api.espn.com/apis/site/v2/sports/basketball/nba/teams/2/schedule?season=2027",
            handler.LastRequestUri?.AbsoluteUri);
    }

    [Fact]
    public async Task NbaApiClient_TeamScheduleTrulyMalformedJsonStillFailsHonestly()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            StubHttpMessageHandler.JsonResponse("{\"events\": ["));
        using var http = NbaApiClient.CreateHttpClient(handler);
        var client = new NbaApiClient(http);

        var exception = await Assert.ThrowsAsync<NbaApiException>(() =>
            client.GetTeamScheduleAsync("BOS", 2027, TestContext.Current.CancellationToken));

        Assert.Contains("malformed JSON", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NbaService_RealScheduleWithObjectScoresMapsRecentLiveAndUpcoming()
    {
        var real = LoadFixture("espn-team-schedule-bos-2027.json");
        var live = LoadFixture("espn-team-schedule-live-derived.json");
        var api = new ScriptedNbaApiClient
        {
            TeamScheduleHandler = (_, _, _) => Task.FromResult(
                new NbaScoreboardResponse { Events = [.. real.Events!, .. live.Events!] }),
        };
        var service = new NbaScoreboardService(
            api,
            new ManualTimeProvider(Now),
            TimeZoneInfo.Utc,
            CultureInfo.InvariantCulture,
            NullLogger<NbaScoreboardService>.Instance);
        var schedule = await service.GetTeamScheduleAsync(
            "BOS",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("Boston Celtics", schedule.TeamName);
        Assert.NotNull(schedule.Live);
        Assert.Equal("live-bos-nyk", schedule.Live!.Game.GameKey);
        Assert.True(schedule.Live.IsHome);
        Assert.Equal("NY", schedule.Live.OpponentAbbreviation);
        Assert.Equal("New York Knicks", schedule.Live.OpponentName);
        Assert.Equal(74, schedule.Live.TeamScore);
        Assert.Equal(78, schedule.Live.OpponentScore);
        Assert.Null(schedule.Live.Result);
        Assert.Equal("Live Q3 7:00", schedule.Live.Game.StatusLine);

        Assert.Equal(3, schedule.RecentResults.Count);
        AssertRecent(schedule.RecentResults[0], "DET", "Detroit Pistons", home: false, 117, 103, "W");
        AssertRecent(schedule.RecentResults[1], "CHA", "Charlotte Hornets", home: true, 105, 99, "W");
        AssertRecent(schedule.RecentResults[2], "DAL", "Dallas Mavericks", home: false, 125, 101, "W");

        Assert.Equal(3, schedule.Upcoming.Count);
        AssertUpcoming(schedule.Upcoming[0], "ATL", "Atlanta Hawks", home: false, new DateTimeOffset(2026, 12, 9, 0, 0, 0, TimeSpan.Zero));
        AssertUpcoming(schedule.Upcoming[1], "BKN", "Brooklyn Nets", home: false, new DateTimeOffset(2026, 12, 13, 20, 0, 0, TimeSpan.Zero));
        AssertUpcoming(schedule.Upcoming[2], "WSH", "Washington Wizards", home: true, new DateTimeOffset(2026, 12, 15, 0, 30, 0, TimeSpan.Zero));

        static void AssertRecent(
            TeamScheduleGame game,
            string opponent,
            string opponentName,
            bool home,
            int teamScore,
            int opponentScore,
            string result)
        {
            Assert.True(game.Game.IsFinal);
            Assert.Equal(opponent, game.OpponentAbbreviation);
            Assert.Equal(opponentName, game.OpponentName);
            Assert.Equal(home, game.IsHome);
            Assert.Equal(teamScore, game.TeamScore);
            Assert.Equal(opponentScore, game.OpponentScore);
            Assert.Equal(result, game.Result);
            Assert.NotNull(game.Game.StartTimeUtc);
            Assert.False(string.IsNullOrWhiteSpace(game.StartTimeLocal));
        }

        static void AssertUpcoming(
            TeamScheduleGame game,
            string opponent,
            string opponentName,
            bool home,
            DateTimeOffset start)
        {
            Assert.True(game.Game.IsScheduled);
            Assert.Equal(opponent, game.OpponentAbbreviation);
            Assert.Equal(opponentName, game.OpponentName);
            Assert.Equal(home, game.IsHome);
            Assert.Null(game.TeamScore);
            Assert.Null(game.OpponentScore);
            Assert.Equal(start, game.Game.StartTimeUtc);
            Assert.False(string.IsNullOrWhiteSpace(game.StartTimeLocal));
        }
    }

    [Fact]
    public async Task NbaService_NullAndUnexpectedCompetitorStructuresAreSkippedSafely()
    {
        var fixture = LoadFixture("espn-team-schedule-missing-structures.json");
        var api = new ScriptedNbaApiClient
        {
            TeamScheduleHandler = (_, _, _) => Task.FromResult(fixture),
        };
        var service = new NbaScoreboardService(
            api,
            new ManualTimeProvider(Now),
            TimeZoneInfo.Utc,
            CultureInfo.InvariantCulture,
            NullLogger<NbaScoreboardService>.Instance);

        var schedule = await service.GetTeamScheduleAsync(
            "BOS",
            cancellationToken: TestContext.Current.CancellationToken);

        var upcoming = Assert.Single(schedule.Upcoming);
        Assert.Equal("scheduled-null", upcoming.Game.GameKey);
        Assert.Null(upcoming.TeamScore);
        Assert.Null(upcoming.OpponentScore);
        Assert.Equal("NYK", upcoming.OpponentAbbreviation);
        Assert.Empty(schedule.RecentResults);
        Assert.Null(schedule.Live);
    }

    [Fact]
    public async Task NbaService_NumericScoreShapeRemainsUsable()
    {
        var fixture = LoadFixture("espn-team-schedule-numeric-score.json");
        var api = new ScriptedNbaApiClient
        {
            TeamScheduleHandler = (_, _, _) => Task.FromResult(fixture),
        };
        var service = new NbaScoreboardService(
            api,
            new ManualTimeProvider(Now),
            TimeZoneInfo.Utc,
            CultureInfo.InvariantCulture,
            NullLogger<NbaScoreboardService>.Instance);

        var schedule = await service.GetTeamScheduleAsync(
            "BOS",
            cancellationToken: TestContext.Current.CancellationToken);

        var recent = Assert.Single(schedule.RecentResults);
        Assert.Equal(99, recent.TeamScore);
        Assert.Equal(101, recent.OpponentScore);
        Assert.Equal("L", recent.Result);
        Assert.Equal("NYK", recent.OpponentAbbreviation);
    }

    [Fact]
    public async Task NbaApiClient_RealScoreboardStillUsesStringScores()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            StubHttpMessageHandler.JsonResponse(ReadFixture("espn-scoreboard-20261206.json")));
        using var http = NbaApiClient.CreateHttpClient(handler);
        var client = new NbaApiClient(http);

        var response = await client.GetScoreboardAsync(
            new DateOnly(2026, 12, 6),
            TestContext.Current.CancellationToken);

        Assert.Contains(
            response.Events!,
            item => item.Competitions![0].Competitors!.Any(competitor => competitor.Score == "102"));
        var live = Assert.Single(response.Events!, item => item.Id == "401937102");
        Assert.Equal("in", live.Status?.Type?.State);
        Assert.Equal("4:58", live.Status?.DisplayClock);
    }

    private static NbaScoreboardResponse LoadFixture(string name) =>
        JsonSerializer.Deserialize<NbaScoreboardResponse>(ReadFixture(name), JsonOptions)!;

    private static NbaSummaryResponse LoadSummary(string name) =>
        JsonSerializer.Deserialize<NbaSummaryResponse>(ReadFixture(name), JsonOptions)!;

    private static string ReadFixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Nba", name));

    private sealed class FixedGameCenterProvider : ISportsScoreboardService, IGameCenterProvider
    {
        private readonly UiState<GameCenterSnapshot> _state;

        public FixedGameCenterProvider(GameCenterSnapshot snapshot)
        {
            _state = new UiState<GameCenterSnapshot>(snapshot);
        }

        public string SportId => SportsIds.Nba;
        public string DisplayName => "NBA";
        public IReadOnlyList<SportTeam> Teams => [];
        public UiState<SportsScoreboardSnapshot> SportsState { get; } =
            new(new SportsScoreboardSnapshot { SportId = SportsIds.Nba });
        public Task StartAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task StopAsync() => Task.CompletedTask;
        public IDisposable Acquire() => new NoopLease();
        public UiState<GameCenterSnapshot> StateForGame(string gameKey) => _state;
        public IDisposable AcquireGame(string gameKey) => new NoopLease();

        private sealed class NoopLease : IDisposable
        {
            public void Dispose()
            {
            }
        }
    }
}
