using System.Text.Json;
using HockeyLiveScores.Nhl;
using HockeyLiveScores.Mlb.Models;
using HockeyLiveScores.Nba.Models;
using HockeyLiveScores.Nhl.Models;
using HockeyLiveScores.Runtime;
using HockeyLiveScores.Soccer.Models;
using HockeyLiveScores.Sports;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Testing;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class GameCenterTests
{
    private static readonly DateTimeOffset Observed = new(2026, 12, 7, 0, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Initials_UseCompactAbbreviationAndRejectProviderPlaceholders()
    {
        Assert.Equal("MTL", HockeyUiPrimitives.Initials("MTL", "Montreal Canadiens"));
        Assert.Equal("OS", HockeyUiPrimitives.Initials("Away", "Ottawa Senators"));
        Assert.Equal("MC", HockeyUiPrimitives.Initials("Home", "Montreal Canadiens"));
        Assert.Equal("FA", HockeyUiPrimitives.Initials("2617", "FC Arsenal"));
    }

    [Fact]
    public void NhlMapper_BuildsGoalsAssistsPenaltiesAndStrength()
    {
        var response = JsonSerializer.Deserialize<NhlPlayByPlayResponse>(NhlJson)!;
        var snapshot = GameCenterMappers.MapNhl(response, null, Observed);

        Assert.Equal(3, snapshot.Events.Count);
        Assert.Equal("Nashville Predators", snapshot.AwayName);
        Assert.Equal("St. Louis Blues", snapshot.HomeName);
        Assert.Equal(2, snapshot.AwayScore);
        Assert.Equal(1, snapshot.HomeScore);

        var first = snapshot.Events[0];
        Assert.Equal("Player One", first.Player);
        Assert.Equal("Player Two", first.PrimaryAssist);
        Assert.Equal("Player Three", first.SecondaryAssist);
        Assert.Equal("1st period", first.Period);
        Assert.Equal("08:08", first.Clock);
        Assert.Equal("1–0", first.ScoreAfter);
        Assert.Equal("Goal", first.EventType);

        var penalty = snapshot.Events[1];
        Assert.Equal(GameCenterEventKind.Penalty, penalty.Kind);
        Assert.False(penalty.IsScoring);
        Assert.Equal("Player Four", penalty.Player);
        Assert.Equal("STL", penalty.Team);
        Assert.Contains("slashing", penalty.Description!, StringComparison.Ordinal);
        Assert.Contains(penalty.Details, detail => detail.Label == "Drawn by" && detail.Value == "Player Five");

        var overtime = snapshot.Events[2];
        Assert.Equal("Overtime · Power play", overtime.EventType);
        Assert.Equal("2–1", overtime.ScoreAfter);
        Assert.Equal("goal-3", snapshot.NewestEventId);
    }

    [Fact]
    public void NbaMapper_BuildsScoringPlaysAndPlayerStats()
    {
        var response = JsonSerializer.Deserialize<NbaSummaryResponse>(NbaJson)!;
        var game = new SportGame
        {
            GameKey = "401937098",
            SportId = SportsIds.Nba,
            AwayAbbreviation = "CLE",
            HomeAbbreviation = "ORL",
            AwayName = "Cleveland Cavaliers",
            HomeName = "Orlando Magic",
            IsLive = true,
        };

        var snapshot = GameCenterMappers.MapNba(response, game, Observed);

        Assert.Equal(2, snapshot.Events.Count);
        var first = snapshot.Events[0];
        Assert.Equal("Player A", first.Player);
        Assert.Equal("Player B", first.PrimaryAssist);
        Assert.Equal("3-pointer", first.EventType);
        Assert.Equal("1st Quarter", first.Period);
        Assert.Equal("11:42", first.Clock);
        Assert.Equal("0–3", first.ScoreAfter);

        var freeThrow = snapshot.Events[1];
        Assert.Equal("Free throw", freeThrow.EventType);
        Assert.Equal("1–3", freeThrow.ScoreAfter);

        Assert.Contains(snapshot.Stats, stat => stat.Player == "Player A"
            && stat.Line.Contains("30 PTS", StringComparison.Ordinal)
            && stat.Line.Contains("8 REB", StringComparison.Ordinal));
        Assert.Contains(snapshot.Stats, stat => stat.Player == "Player B"
            && stat.Line.Contains("12 AST", StringComparison.Ordinal));
    }

    [Fact]
    public void MlbMapper_BuildsBatterRbiPitcherInningAndNoAssists()
    {
        var response = JsonSerializer.Deserialize<MlbFeedResponse>(MlbJson)!;
        var snapshot = GameCenterMappers.MapMlb(response, null, Observed);

        Assert.Equal(2, snapshot.Events.Count);
        var homeRun = snapshot.Events[0];
        Assert.Equal("Player A", homeRun.Player);
        Assert.Equal("Home Run", homeRun.EventType);
        Assert.Equal("Top 1st", homeRun.Period);
        Assert.Equal("1–0", homeRun.ScoreAfter);
        Assert.Null(homeRun.PrimaryAssist);
        Assert.Null(homeRun.SecondaryAssist);
        Assert.Contains(homeRun.Details, detail => detail.Label == "Batter" && detail.Value == "Player A");
        Assert.Contains(homeRun.Details, detail => detail.Label == "RBI" && detail.Value == "1");
        Assert.Contains(homeRun.Details, detail => detail.Label == "Pitcher" && detail.Value == "Pitcher X");
        Assert.Contains(homeRun.Details, detail => detail.Label == "Outs" && detail.Value == "0");

        var single = snapshot.Events[1];
        Assert.Equal("BAL", single.Team);
        Assert.Equal("Bottom 3rd", single.Period);
        Assert.Equal("1–2", single.ScoreAfter);
        Assert.Contains(single.Details, detail => detail.Label == "Runner(s) scored" && detail.Value == "Player C");
        Assert.Contains(snapshot.Stats, stat => stat.Line.Contains("1 R", StringComparison.Ordinal));
        Assert.Contains(snapshot.Stats, stat => stat.Line.Contains("2 R", StringComparison.Ordinal));
        Assert.Contains(snapshot.Stats, stat => stat.Line == "W: Pitcher X");
    }

    [Fact]
    public void SoccerMapper_BuildsGoalsFlagsAndUnavailableNotes()
    {
        var match = JsonSerializer.Deserialize<SoccerMatchDto>(SoccerJson)!;
        var snapshot = GameCenterMappers.MapSoccer(match, null, Observed);

        Assert.True(snapshot.IsFinal);
        Assert.Equal(2, snapshot.Events.Count);
        var first = snapshot.Events[0];
        Assert.Equal("Player A", first.Player);
        Assert.Equal("Arsenal", first.Team);
        Assert.Equal("15'", first.Period);
        Assert.Equal("1–0", first.ScoreAfter);
        Assert.Equal("Goal", first.EventType);

        var penalty = snapshot.Events[1];
        Assert.Equal("Penalty", penalty.EventType);
        Assert.Equal("Coventry", penalty.Team);
        Assert.Equal("1–1", penalty.ScoreAfter);
        Assert.Contains(penalty.Details, detail => detail.Label == "Assist"
            && detail.Value.Contains("Not provided", StringComparison.Ordinal));
        Assert.Contains(snapshot.Notes, note => note.Contains("cards or substitutions", StringComparison.Ordinal));
        Assert.Contains(snapshot.Stats, stat => stat.Line == "Full time: 1–1");
    }

    [Fact]
    public void Merge_DeduplicatesOrdersAndMarksOnlyNewLiveEvents()
    {
        var previous = new GameCenterSnapshot
        {
            GameKey = "g",
            SportId = SportsIds.Nhl,
            Status = GameCenterStatus.Ok,
            IsLive = true,
            Events =
            [
                Event("a", 1),
            ],
        };
        var incoming = new GameCenterSnapshot
        {
            GameKey = "g",
            SportId = SportsIds.Nhl,
            Status = GameCenterStatus.Ok,
            IsLive = true,
            Events =
            [
                Event("a", 1),
                Event("b", 2),
                Event("b", 2),
            ],
        };

        var merged = GameCenterPoller.Merge(previous, incoming, Observed);

        Assert.Equal(2, merged.Events.Count);
        Assert.False(merged.Events[0].IsNew);
        Assert.True(merged.Events[1].IsNew);
        Assert.Equal("b", merged.NewestEventId);
        Assert.Equal("a", merged.Events[0].EventId);
        Assert.Equal("b", merged.Events[1].EventId);
    }

    [Fact]
    public void Merge_DoesNotMarkNewEventsInFinalGames()
    {
        var previous = new GameCenterSnapshot
        {
            GameKey = "g",
            SportId = SportsIds.Nhl,
            Status = GameCenterStatus.Ok,
            Events = [Event("a", 1)],
        };
        var incoming = new GameCenterSnapshot
        {
            GameKey = "g",
            SportId = SportsIds.Nhl,
            Status = GameCenterStatus.Ok,
            IsFinal = true,
            Events = Enumerable.Range(1, 45).Select(index => Event($"e{index}", index)).ToList(),
        };

        var merged = GameCenterPoller.Merge(previous, incoming, Observed);

        Assert.All(merged.Events, item => Assert.False(item.IsNew));
    }

    [Fact]
    public void Controller_SelectingAndBackAcquiresAndReleasesDetailLease()
    {
        var provider = new FakeProvider();
        var registry = new SportsRegistry(new ISportsScoreboardService[] { provider });
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default with { SportId = SportsIds.Nhl });
        using var controller = new GameCenterController(registry, configuration);

        controller.Select("g1");
        Assert.Equal("g1", controller.SelectedGameKey.Value);
        Assert.NotNull(controller.Detail);
        Assert.Equal(1, provider.Acquires);

        controller.Select("g2");
        Assert.Equal("g2", controller.SelectedGameKey.Value);
        Assert.Equal(2, provider.Acquires);
        Assert.Equal(1, provider.Releases);

        controller.Back();
        Assert.Null(controller.SelectedGameKey.Value);
        Assert.Null(controller.Detail);
        Assert.Equal(2, provider.Releases);
    }

    [Fact]
    public void Controller_PagesLongTimelinesWithoutLosingBounds()
    {
        var provider = new FakeProvider();
        var registry = new SportsRegistry(new ISportsScoreboardService[] { provider });
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default with { SportId = SportsIds.Nhl });
        using var controller = new GameCenterController(registry, configuration);
        provider.StateForGame("g1").Value = new GameCenterSnapshot
        {
            GameKey = "g1",
            SportId = SportsIds.Nhl,
            Status = GameCenterStatus.Ok,
            Events = Enumerable.Range(1, 45).Select(index => Event($"e{index}", index)).ToList(),
        };
        controller.Select("g1");

        Assert.Equal(0, controller.EventPage.Value);
        var pages = (45 + GameCenterController.PageSize - 1) / GameCenterController.PageSize;
        for (var expected = 1; expected < pages; expected++)
        {
            controller.Older();
            Assert.Equal(expected, controller.EventPage.Value);
        }

        controller.Older();
        Assert.Equal(pages - 1, controller.EventPage.Value);
        controller.Newer();
        Assert.Equal(pages - 2, controller.EventPage.Value);
        controller.Latest();
        Assert.Equal(0, controller.EventPage.Value);
    }

    [Fact]
    public void GameCenterView_AdaptsHeaderTimelineAndStatsToContainer()
    {
        var provider = new FakeProvider();
        var registry = new SportsRegistry(new ISportsScoreboardService[] { provider });
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default with { SportId = SportsIds.Nhl });
        using var controller = new GameCenterController(registry, configuration);

        var events = Enumerable.Range(1, 45)
            .Select(index => index == 45
                ? new GameCenterEvent
                {
                    EventId = "e45",
                    Order = 45,
                    Kind = GameCenterEventKind.Score,
                    Team = "SEA",
                    Player = "Matty Beniers",
                    PrimaryAssist = "Mackie Samoskevich",
                    SecondaryAssist = "Brandon Montour",
                    Period = "3rd period",
                    Clock = "12:18",
                    ScoreAfter = "2–1",
                    EventType = "Goal · Power play",
                    Description = "Even strength",
                }
                : Event($"e{index}", index))
            .ToList();

        provider.StateForGame("g1").Value = new GameCenterSnapshot
        {
            GameKey = "g1",
            SportId = SportsIds.Nhl,
            Status = GameCenterStatus.Ok,
            AwayName = "Tampa Bay Lightning",
            HomeName = "Montreal Canadiens",
            AwayAbbreviation = "Away",
            HomeAbbreviation = "Home",
            AwayScore = 2,
            HomeScore = 1,
            StatusLine = "Live 3rd 12:18",
            IsLive = true,
            NewestEventId = "e45",
            Events = events,
            Stats =
            [
                new GameCenterStat { Key = "a", Line = "Stat A" },
                new GameCenterStat { Key = "b", Line = "Stat B" },
                new GameCenterStat { Key = "c", Line = "Stat C" },
            ],
            Notes = ["note"],
            Attribution = "test",
        };
        controller.Select("g1", "TBL", "MTL");

        var surface = new UiSurface
        {
            Kind = UiSurfaceKinds.Dialog,
            SessionMode = UiSessionModes.Exclusive,
            Attributes = new Dictionary<string, JsonElement>(StringComparer.Ordinal),
        };

        // Portrait tablet: two team rows, two-column statistics, latest marker and large controls.
        var portrait = UiTestHost.Render(
            HockeyGameCenterView.Build(controller, "narrow", "Dec 6, 2026"),
            surface);
        portrait.SetBox(6.7, 10);
        Assert.NotEmpty(portrait.ByText("2"));
        Assert.NotEmpty(portrait.ByText("1"));
        Assert.Contains("Dec 6, 2026", portrait.Describe(), StringComparison.Ordinal);
        Assert.NotEmpty(portrait.ByText("TBL"));
        Assert.NotEmpty(portrait.ByText("MTL"));
        Assert.Contains("stl-two", portrait.Describe(), StringComparison.Ordinal);
        Assert.True(HockeyGameCenterView.UseTwoColumnStats(6.7));
        Assert.True(HockeyGameCenterView.UseTabletEventCard(6.7));
        Assert.False(HockeyGameCenterView.UseTabletEventCard(4.5));
        Assert.Contains("Scorer: Matty Beniers", portrait.Describe(), StringComparison.Ordinal);
        Assert.Contains("Mackie Samoskevich", portrait.Describe(), StringComparison.Ordinal);
        Assert.NotEmpty(portrait.ByText("2–1"));
        Assert.NotEmpty(portrait.ByText("LATEST"));
        Assert.Contains("GameCenter.Older", portrait.Describe(), StringComparison.Ordinal);
        Assert.Contains("GameCenter.Back", portrait.Describe(), StringComparison.Ordinal);
        Assert.NotEmpty(portrait.ByText("Stat A"));

        // Phone: the statistics fall back to one column.
        var phone = UiTestHost.Render(
            HockeyGameCenterView.Build(controller, "narrow", "Dec 6, 2026"),
            surface);
        phone.SetBox(3.2, 6);
        Assert.False(HockeyGameCenterView.UseTwoColumnStats(3.2));
        Assert.NotEmpty(phone.ByText("Stat A"));
        Assert.NotEmpty(phone.ByText("Stat C"));

        // Landscape: balanced header, but the 36% statistics panel is too narrow for two columns.
        var landscape = UiTestHost.Render(
            HockeyGameCenterView.Build(controller, "wide", "Dec 6, 2026"),
            surface);
        landscape.SetBox(10, 6.7);
        Assert.NotEmpty(landscape.ByText("2–1"));
        Assert.False(HockeyGameCenterView.UseTwoColumnStats(3.6));
        Assert.NotEmpty(landscape.ByText("Stat A"));
        Assert.NotEmpty(landscape.ByText("LATEST"));
        Assert.Contains("GameCenter.Back", landscape.Describe(), StringComparison.Ordinal);
    }

    [Fact]
    public void NarrowGameCenter_IncludesTabletEventCard()
    {
        var provider = new FakeProvider();
        var registry = new SportsRegistry(new ISportsScoreboardService[] { provider });
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default with { SportId = SportsIds.Nhl });
        using var controller = new GameCenterController(registry, configuration);
        provider.StateForGame("g1").Value = new GameCenterSnapshot
        {
            GameKey = "g1",
            SportId = SportsIds.Nhl,
            Status = GameCenterStatus.Ok,
            AwayAbbreviation = "OTT",
            HomeAbbreviation = "MTL",
            AwayScore = 2,
            HomeScore = 1,
            IsLive = true,
            Events =
            [
                new GameCenterEvent
                {
                    EventId = "goal",
                    Order = 1,
                    Kind = GameCenterEventKind.Score,
                    Team = "OTT",
                    Player = "Scorer One",
                    PrimaryAssist = "Assist One",
                    SecondaryAssist = "Assist Two",
                    Period = "2nd period",
                    Clock = "18:58",
                    ScoreAfter = "2–1",
                    EventType = "Power play",
                },
                new GameCenterEvent
                {
                    EventId = "penalty",
                    Order = 2,
                    Kind = GameCenterEventKind.Penalty,
                    IsScoring = false,
                    Team = "MTL",
                    Player = "Player Four",
                    Period = "2nd period",
                    Clock = "17:52",
                    EventType = "Penalty",
                    Details =
                    [
                        new GameCenterDetail("Drawn by", "Player Five"),
                        new GameCenterDetail("Duration", "2 min"),
                    ],
                },
            ],
        };
        controller.Select("g1", "OTT", "MTL");
        var surface = new UiSurface
        {
            Kind = UiSurfaceKinds.Dialog,
            SessionMode = UiSessionModes.Exclusive,
            Attributes = new Dictionary<string, JsonElement>(StringComparer.Ordinal),
        };
        var host = UiTestHost.Render(
            HockeyGameCenterView.Build(controller, "narrow", "Dec 6, 2026"),
            surface);
        host.SetBox(8, 10);
        var text = host.Describe();

        Assert.Contains("te1", text, StringComparison.Ordinal);
        Assert.Contains("tp", text, StringComparison.Ordinal);
        Assert.Contains("tcl", text, StringComparison.Ordinal);
        Assert.Contains("pill", text, StringComparison.Ordinal);
        Assert.Contains("Scorer: Scorer One", text, StringComparison.Ordinal);
        Assert.Contains("Assist: Assist One", text, StringComparison.Ordinal);
        Assert.Contains("Drawn by: Player Five", text, StringComparison.Ordinal);
        Assert.Contains("Duration: 2 min", text, StringComparison.Ordinal);
        Assert.Contains("scb", text, StringComparison.Ordinal);
        Assert.Contains("Power play", text, StringComparison.Ordinal);
    }

    [Fact]
    public void GameCenterView_RendersNarrowAndWideLayouts()
    {
        var provider = new FakeProvider();
        var registry = new SportsRegistry(new ISportsScoreboardService[] { provider });
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default with { SportId = SportsIds.Nhl });
        using var controller = new GameCenterController(registry, configuration);
        controller.Select("g1");
        provider.StateForGame("g1").Value = new GameCenterSnapshot
        {
            GameKey = "g1",
            SportId = SportsIds.Nhl,
            Status = GameCenterStatus.Ok,
            AwayName = "Away",
            HomeName = "Home",
            AwayScore = 2,
            HomeScore = 1,
            IsLive = true,
            Events = Enumerable.Range(1, 45).Select(index => Event($"e{index}", index)).ToList(),
            Stats = [new GameCenterStat { Key = "1", Line = "1 R" }],
            Notes = ["note"],
            Attribution = "test",
        };
        var surface = new UiSurface
        {
            Kind = UiSurfaceKinds.Dialog,
            SessionMode = UiSessionModes.Exclusive,
            Attributes = new Dictionary<string, JsonElement>(StringComparer.Ordinal),
        };

        foreach (var layout in new[] { "narrow", "wide" })
        {
            var host = UiTestHost.Render(HockeyGameCenterView.Build(controller, layout), surface);
            host.SetBox(8, 6);
            Assert.NotEmpty(host.ByType("ui.text"));
        }
    }

    private static GameCenterEvent Event(string id, int order) =>
        new()
        {
            EventId = id,
            Order = order,
            Player = id,
            ScoreAfter = $"{order}–0",
        };

    private sealed class FakeProvider : ISportsScoreboardService, IGameCenterProvider
    {
        private readonly Dictionary<string, UiState<GameCenterSnapshot>> _states = new(StringComparer.Ordinal);

        public string SportId => SportsIds.Nhl;

        public string DisplayName => "NHL";

        public IReadOnlyList<SportTeam> Teams => [];

        public UiState<SportsScoreboardSnapshot> SportsState { get; } =
            new(new SportsScoreboardSnapshot { SportId = SportsIds.Nhl });

        public int Acquires { get; private set; }

        public int Releases { get; private set; }

        public Task StartAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task StopAsync() => Task.CompletedTask;

        public IDisposable Acquire() => new Lease(() => { });

        public UiState<GameCenterSnapshot> StateForGame(string gameKey)
        {
            if (!_states.TryGetValue(gameKey, out var state))
            {
                state = new UiState<GameCenterSnapshot>(
                    new GameCenterSnapshot
                    {
                        GameKey = gameKey,
                        SportId = SportsIds.Nhl,
                        Status = GameCenterStatus.Ok,
                    });
                _states[gameKey] = state;
            }

            return state;
        }

        public IDisposable AcquireGame(string gameKey)
        {
            Acquires++;
            return new Lease(() => Releases++);
        }

        private sealed class Lease : IDisposable
        {
            private readonly Action _dispose;
            private int _disposed;

            public Lease(Action dispose) => _dispose = dispose;

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) == 0)
                {
                    _dispose();
                }
            }
        }
    }

    private const string NhlJson = """
    {
      "id": 2026020477,
      "gameState": "FINAL",
      "awayTeam": { "id": 9, "abbrev": "NSH", "placeName": { "default": "Nashville" }, "commonName": { "default": "Predators" } },
      "homeTeam": { "id": 19, "abbrev": "STL", "placeName": { "default": "St. Louis" }, "commonName": { "default": "Blues" } },
      "plays": [
        { "eventId": 1, "periodDescriptor": { "number": 1, "periodType": "REG" }, "timeInPeriod": "08:08", "sortOrder": 1, "typeDescKey": "goal", "situationCode": "1551", "details": { "scoringPlayerId": 1, "assist1PlayerId": 2, "assist2PlayerId": 3, "awayScore": 1, "homeScore": 0, "eventOwnerTeamId": 9 } },
        { "eventId": 2, "periodDescriptor": { "number": 1, "periodType": "REG" }, "timeInPeriod": "05:00", "sortOrder": 2, "typeDescKey": "penalty", "situationCode": "1551", "details": { "committedByPlayerId": 4, "drawnByPlayerId": 5, "descKey": "slashing", "duration": 2, "eventOwnerTeamId": 19 } },
        { "eventId": 3, "periodDescriptor": { "number": 4, "periodType": "OT" }, "timeInPeriod": "01:20", "sortOrder": 3, "typeDescKey": "goal", "situationCode": "1541", "details": { "scoringPlayerId": 6, "assist1PlayerId": 2, "awayScore": 2, "homeScore": 1, "eventOwnerTeamId": 9 } }
      ],
      "rosterSpots": [
        { "teamId": 9, "playerId": 1, "firstName": { "default": "Player" }, "lastName": { "default": "One" } },
        { "teamId": 9, "playerId": 2, "firstName": { "default": "Player" }, "lastName": { "default": "Two" } },
        { "teamId": 9, "playerId": 3, "firstName": { "default": "Player" }, "lastName": { "default": "Three" } },
        { "teamId": 19, "playerId": 4, "firstName": { "default": "Player" }, "lastName": { "default": "Four" } },
        { "teamId": 19, "playerId": 5, "firstName": { "default": "Player" }, "lastName": { "default": "Five" } },
        { "teamId": 9, "playerId": 6, "firstName": { "default": "Player" }, "lastName": { "default": "Six" } }
      ]
    }
    """;

    private const string NbaJson = """
    {
      "plays": [
        { "id": "1", "sequenceNumber": "1", "type": { "text": "3PT Jump Shot" }, "text": "Player A makes 3-point jump shot (Player B assists)", "awayScore": 0, "homeScore": 3, "period": { "number": 1, "displayValue": "1st Quarter" }, "clock": { "displayValue": "11:42" }, "scoringPlay": true, "scoreValue": 3, "team": { "id": "19" }, "participants": [ { "athlete": { "id": "1" } }, { "athlete": { "id": "2" } } ] },
        { "id": "2", "sequenceNumber": "2", "type": { "text": "Free Throw" }, "text": "Player C makes free throw 1 of 2", "awayScore": 1, "homeScore": 3, "period": { "number": 1, "displayValue": "1st Quarter" }, "clock": { "displayValue": "11:20" }, "scoringPlay": true, "scoreValue": 1, "team": { "id": "5" }, "participants": [ { "athlete": { "id": "3" } } ] }
      ],
      "boxscore": { "players": [
        { "team": { "id": "19", "abbreviation": "ORL", "displayName": "Orlando Magic" }, "statistics": [ { "keys": [ "minutes", "points", "rebounds", "assists", "steals", "blocks" ], "labels": [ "MIN", "PTS", "REB", "AST", "STL", "BLK" ], "athletes": [ { "athlete": { "id": "1", "displayName": "Player A" }, "stats": [ "32", "30", "8", "6", "2", "1" ] }, { "athlete": { "id": "2", "displayName": "Player B" }, "stats": [ "30", "10", "5", "12", "1", "0" ] } ] } ] },
        { "team": { "id": "5", "abbreviation": "CLE", "displayName": "Cleveland Cavaliers" }, "statistics": [ { "keys": [ "minutes", "points", "rebounds", "assists", "steals", "blocks" ], "labels": [ "MIN", "PTS", "REB", "AST", "STL", "BLK" ], "athletes": [ { "athlete": { "id": "3", "displayName": "Player C" }, "stats": [ "28", "20", "4", "3", "1", "2" ] } ] } ] }
      ] }
    }
    """;

    private const string MlbJson = """
    {
      "gamePk": 824818,
      "gameData": { "status": { "abstractGameState": "Final", "detailedState": "Final" }, "teams": { "away": { "team": { "id": 145, "name": "Chicago White Sox", "abbreviation": "CWS" } }, "home": { "team": { "id": 110, "name": "Baltimore Orioles", "abbreviation": "BAL" } } } },
      "liveData": {
        "plays": { "allPlays": [
          { "result": { "event": "Home Run", "eventType": "home_run", "description": "Player A homers.", "rbi": 1, "awayScore": 1, "homeScore": 0 }, "about": { "atBatIndex": 0, "halfInning": "top", "isTopInning": true, "inning": 1, "isScoringPlay": true }, "count": { "outs": 0 }, "matchup": { "batter": { "fullName": "Player A" }, "pitcher": { "fullName": "Pitcher X" } }, "runners": [ { "movement": { "end": "score" }, "details": { "runner": { "fullName": "Player A" }, "isScoringEvent": true } } ] },
          { "result": { "event": "Single", "eventType": "single", "description": "Player B singles, Player C scores.", "rbi": 1, "awayScore": 1, "homeScore": 2 }, "about": { "atBatIndex": 10, "halfInning": "bottom", "isTopInning": false, "inning": 3, "isScoringPlay": true }, "count": { "outs": 2 }, "matchup": { "batter": { "fullName": "Player B" }, "pitcher": { "fullName": "Pitcher Y" } }, "runners": [ { "movement": { "end": "score" }, "details": { "runner": { "fullName": "Player C" }, "isScoringEvent": true } } ] }
        ] },
        "linescore": { "teams": { "away": { "runs": 1, "hits": 4, "errors": 0 }, "home": { "runs": 2, "hits": 7, "errors": 0 } } },
        "decisions": { "winner": { "fullName": "Pitcher X" }, "loser": { "fullName": "Pitcher Y" } }
      }
    }
    """;

    private const string SoccerJson = """
    {
      "matchID": 86528,
      "matchDateTimeUTC": "2026-08-21T19:00:00Z",
      "matchIsFinished": true,
      "team1": { "teamId": 2617, "teamName": "FC Arsenal", "shortName": "Arsenal" },
      "team2": { "teamId": 18, "teamName": "Coventry City", "shortName": "Coventry" },
      "goals": [
        { "goalID": 1, "matchMinute": 15, "goalGetterName": "Player A", "scoringTeamId": 2617, "scoreTeam1": 1, "scoreTeam2": 0, "isPenalty": false, "isOwnGoal": false, "isOvertime": false },
        { "goalID": 2, "matchMinute": 90, "goalGetterName": "Player B", "scoringTeamId": 18, "scoreTeam1": 1, "scoreTeam2": 1, "isPenalty": true, "isOwnGoal": false, "isOvertime": false }
      ],
      "matchResults": [ { "resultTypeKind": "After90Minutes", "pointsTeam1": 1, "pointsTeam2": 1 } ]
    }
    """;
}
