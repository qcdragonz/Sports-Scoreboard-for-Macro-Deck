using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using HockeyLiveScores.Nba;
using HockeyLiveScores.Nba.Models;
using HockeyLiveScores.Runtime;
using HockeyLiveScores.Sports;
using MacroDeck.Ui.Runtime;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class NbaProviderTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 6, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task NbaApiClient_UsesExplicitDateAndDeserializesStatus()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            StubHttpMessageHandler.JsonResponse(SyntheticNbaJson.Scoreboard));
        using var http = NbaApiClient.CreateHttpClient(handler);
        var client = new NbaApiClient(http);

        var response = await client.GetScoreboardAsync(
            new DateOnly(2026, 12, 6),
            TestContext.Current.CancellationToken);

        Assert.Equal(2, response.Events?.Count);
        Assert.Equal(
            "https://site.api.espn.com/apis/site/v2/sports/basketball/nba/scoreboard?dates=20261206",
            handler.LastRequestUri?.AbsoluteUri);
        var live = Assert.Single(response.Events!, item => item.Id == "nba-live");
        Assert.Equal("in", live.Status?.Type?.State);
        Assert.Equal("5:42", live.Status?.DisplayClock);
        Assert.Contains(live.Competitions![0].Competitors!, competitor => competitor.Score == "54");
    }

    [Fact]
    public void NbaTeamCatalog_ContainsThirtyUniqueTeams()
    {
        Assert.Equal(30, NbaTeamCatalog.All.Count);
        Assert.Equal(
            30,
            NbaTeamCatalog.All.Select(team => team.Abbreviation).Distinct(StringComparer.Ordinal).Count());
        Assert.Contains(NbaTeamCatalog.All, team => team.Abbreviation == "TOR");
        Assert.True(NbaTeamCatalog.TryNormalize("tor", out var normalized));
        Assert.Equal("TOR", normalized);
    }

    [Fact]
    public void SportsRegistry_ResolvesImplementedSportsAndFallsBackSafely()
    {
        var nhl = new RegistryProvider(SportsIds.Nhl, "NHL");
        var nba = new RegistryProvider(SportsIds.Nba, "NBA");
        var registry = new SportsRegistry([nhl, nba]);

        Assert.Same(nhl, registry.Get(SportsIds.Nhl));
        Assert.Same(nba, registry.Get("NBA"));
        Assert.Same(nhl, registry.Get("unknown"));
        Assert.Equal(2, registry.All.Count);
    }

    [Fact]
    public async Task NbaService_BuildsStatusesWithoutHockeyAssumptions()
    {
        await using var harness = new Harness();
        harness.Api.Handler = (_, _) => Task.FromResult(SyntheticNbaModels.Scoreboard(
            SyntheticNbaModels.Event("live", "2026-12-06T20:00Z", "in",
                description: "In Progress", period: 2, clock: "5:42",
                home: "TOR", away: "BOS", homeScore: "58", awayScore: "54"),
            SyntheticNbaModels.Event("scheduled", "2026-12-06T23:00Z", "pre",
                description: "Scheduled", home: "NYK", away: "PHX"),
            SyntheticNbaModels.Event("halftime", "2026-12-06T21:00Z", "in",
                description: "Halftime", name: "STATUS_HALFTIME", period: 2, clock: "0:00",
                home: "LAL", away: "GS", homeScore: "50", awayScore: "49"),
            SyntheticNbaModels.Event("final", "2026-12-06T18:00Z", "post",
                description: "Final", name: "STATUS_FINAL", detail: "Final/OT",
                home: "BOS", away: "MIA", homeScore: "118", awayScore: "112", period: 5),
            SyntheticNbaModels.Event("postponed", "2026-12-06T22:00Z", "pre",
                description: "Postponed", name: "STATUS_POSTPONED", home: "DET", away: "CLE"),
            SyntheticNbaModels.Event("unknown", "2026-12-06T22:30Z", "unknown",
                description: "Mystery", home: "SAC", away: "POR")));

        using var lease = await harness.AcquireAsync();
        await harness.WaitForStatusAsync(SportsDataStatus.Ok);

        var snapshot = harness.Service.State.Value;
        Assert.Equal(SportsIds.Nba, snapshot.SportId);
        Assert.Equal(6, snapshot.Games.Count);
        var live = Assert.Single(snapshot.Games, game => game.GameKey == "live");
        Assert.Equal("Q2", live.Period);
        Assert.Equal("5:42", live.Clock);
        Assert.Equal("Live Q2 5:42", live.StatusLine);
        var halftime = Assert.Single(snapshot.Games, game => game.GameKey == "halftime");
        Assert.Equal("Halftime", halftime.StatusText);
        Assert.Null(halftime.Clock);
        var final = Assert.Single(snapshot.Games, game => game.GameKey == "final");
        Assert.Equal("Final", final.StatusText);
        Assert.Equal("OT", final.FinalDetail);
        Assert.Equal("Final (OT)", final.StatusLine);
        var postponed = Assert.Single(snapshot.Games, game => game.GameKey == "postponed");
        Assert.Equal("Postponed", postponed.StatusText);
        Assert.False(postponed.IsScheduled || postponed.IsLive || postponed.IsFinal);
        Assert.Equal("Unknown", Assert.Single(snapshot.Games, game => game.GameKey == "unknown").StatusText);
    }

    [Fact]
    public async Task NbaService_SharesOneRequestAcrossConsumers()
    {
        await using var harness = new Harness();
        harness.Api.Handler = (_, _) => Task.FromResult(SyntheticNbaModels.Scoreboard(
            SyntheticNbaModels.Event("live", "2026-12-06T20:00Z", "in",
                description: "In Progress", period: 1, clock: "8:00",
                home: "TOR", away: "BOS", homeScore: "10", awayScore: "8")));

        using var first = await harness.AcquireAsync();
        using var second = await harness.AcquireAsync();
        await harness.WaitForStatusAsync(SportsDataStatus.Ok);

        Assert.Equal(1, harness.Api.CallCount);
        Assert.Equal("2026-12-06", Assert.Single(harness.Api.Dates));
    }

    [Fact]
    public async Task NbaService_RetainsStaleGamesAfterFailureAndRecovers()
    {
        await using var harness = new Harness();
        harness.Api.Handler = (_, _) => Task.FromResult(SyntheticNbaModels.Scoreboard(
            SyntheticNbaModels.Event("live", "2026-12-06T20:00Z", "in",
                description: "In Progress", period: 1, clock: "8:00",
                home: "TOR", away: "BOS", homeScore: "10", awayScore: "8")));

        using var lease = await harness.AcquireAsync();
        await harness.WaitForStatusAsync(SportsDataStatus.Ok);
        harness.Api.Handler = (_, _) => Task.FromException<NbaScoreboardResponse>(
            new NbaApiException("offline", System.Net.HttpStatusCode.ServiceUnavailable));
        harness.Time.Advance(TimeSpan.FromMinutes(31));
        await harness.WaitForStatusAsync(SportsDataStatus.Stale);
        Assert.True(harness.Service.State.Value.HasGames);

        harness.Api.Handler = (_, _) => Task.FromResult(SyntheticNbaModels.Scoreboard(
            SyntheticNbaModels.Event("live", "2026-12-06T20:00Z", "in",
                description: "In Progress", period: 2, clock: "7:00",
                home: "TOR", away: "BOS", homeScore: "20", awayScore: "18")));
        harness.Time.Advance(HockeyPollingPolicy.GetBackoff(1));
        await harness.WaitForStatusAsync(SportsDataStatus.Ok);
        Assert.Equal("Q2", harness.Service.State.Value.Games[0].Period);
    }

    [Fact]
    public async Task NbaService_GameCenterMapsScheduledLiveAndFinalSummaries()
    {
        await using var harness = new Harness();
        harness.Api.Handler = (_, _) => Task.FromResult(SyntheticNbaModels.Scoreboard(
            SyntheticNbaModels.Event("live", "2026-12-06T20:00Z", "in",
                description: "In Progress", period: 4, clock: "4:58",
                home: "DEN", away: "SAC", homeScore: "102", awayScore: "86"),
            SyntheticNbaModels.Event("scheduled", "2026-12-06T23:00Z", "pre",
                description: "Scheduled", home: "NYK", away: "PHX"),
            SyntheticNbaModels.Event("final", "2026-12-06T18:00Z", "post",
                description: "Final", name: "STATUS_FINAL",
                home: "BOS", away: "MIA", homeScore: "118", awayScore: "112")));
        harness.Api.SummaryHandler = (eventId, _) => Task.FromResult(eventId switch
        {
            "live" or "final" => Summary(),
            _ => new NbaSummaryResponse(),
        });

        using var lease = await harness.AcquireAsync();
        await harness.WaitForStatusAsync(SportsDataStatus.Ok);

        using var liveLease = harness.Service.AcquireGame("live");
        var live = harness.Service.StateForGame("live");
        await TestWait.UntilAsync(
            () => live.Value.Status != GameCenterStatus.Loading,
            "live Game Center detail");
        Assert.Equal(GameCenterStatus.Ok, live.Value.Status);
        Assert.True(live.Value.IsLive);
        Assert.NotEmpty(live.Value.Events);
        Assert.NotEmpty(live.Value.Stats);

        using var scheduledLease = harness.Service.AcquireGame("scheduled");
        var scheduled = harness.Service.StateForGame("scheduled");
        await TestWait.UntilAsync(
            () => scheduled.Value.Status != GameCenterStatus.Loading,
            "scheduled Game Center detail");
        Assert.Equal(GameCenterStatus.Ok, scheduled.Value.Status);
        Assert.True(scheduled.Value.IsScheduled);
        Assert.Empty(scheduled.Value.Events);
        Assert.Empty(scheduled.Value.Stats);
        Assert.Null(scheduled.Value.ErrorMessage);

        using var finalLease = harness.Service.AcquireGame("final");
        var final = harness.Service.StateForGame("final");
        await TestWait.UntilAsync(
            () => final.Value.Status != GameCenterStatus.Loading,
            "final Game Center detail");
        Assert.Equal(GameCenterStatus.Ok, final.Value.Status);
        Assert.True(final.Value.IsFinal);
        Assert.NotEmpty(final.Value.Events);
    }

    [Fact]
    public async Task NbaService_GameCenterFailureBecomesUnavailableAndRecovers()
    {
        await using var harness = new Harness();
        harness.Api.Handler = (_, _) => Task.FromResult(SyntheticNbaModels.Scoreboard(
            SyntheticNbaModels.Event("live", "2026-12-06T20:00Z", "in",
                description: "In Progress", period: 1, clock: "8:00",
                home: "DEN", away: "SAC", homeScore: "10", awayScore: "8")));
        harness.Api.SummaryHandler = (_, _) => Task.FromException<NbaSummaryResponse>(
            new NbaApiException("offline", System.Net.HttpStatusCode.ServiceUnavailable));

        using var lease = await harness.AcquireAsync();
        await harness.WaitForStatusAsync(SportsDataStatus.Ok);

        using var detailLease = harness.Service.AcquireGame("live");
        var detail = harness.Service.StateForGame("live");
        await TestWait.UntilAsync(
            () => detail.Value.Status == GameCenterStatus.Unavailable,
            "unavailable Game Center detail");
        Assert.NotEqual(GameCenterStatus.Loading, detail.Value.Status);
        Assert.Equal("offline", detail.Value.ErrorMessage);

        harness.Api.SummaryHandler = (_, _) => Task.FromResult(Summary());
        harness.Time.Advance(TimeSpan.FromSeconds(6));
        await TestWait.UntilAsync(
            () => detail.Value.Status == GameCenterStatus.Ok,
            "recovered Game Center detail");
        Assert.NotEmpty(detail.Value.Events);
    }

    [Fact]
    public async Task NbaService_GameCenterHangingFetchTimesOutInsteadOfLoadingForever()
    {
        await using var harness = new Harness();
        harness.Api.Handler = (_, _) => Task.FromResult(SyntheticNbaModels.Scoreboard(
            SyntheticNbaModels.Event("live", "2026-12-06T20:00Z", "in",
                description: "In Progress", period: 1, clock: "8:00",
                home: "DEN", away: "SAC", homeScore: "10", awayScore: "8")));
        var neverCompletes = new TaskCompletionSource<NbaSummaryResponse>();
        harness.Api.SummaryHandler = (_, _) => neverCompletes.Task;

        using var lease = await harness.AcquireAsync();
        await harness.WaitForStatusAsync(SportsDataStatus.Ok);

        using var detailLease = harness.Service.AcquireGame("live");
        var detail = harness.Service.StateForGame("live");
        Assert.Equal(GameCenterStatus.Loading, detail.Value.Status);

        await TestWait.UntilAsync(
            () => harness.Api.SummaryCallCount > 0,
            "hanging Game Center fetch to start");
        for (var attempt = 0; attempt < 10 && detail.Value.Status == GameCenterStatus.Loading; attempt++)
        {
            harness.Time.Advance(TimeSpan.FromSeconds(31));
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }

        await TestWait.UntilAsync(
            () => detail.Value.Status == GameCenterStatus.Unavailable,
            "timed-out Game Center detail");
        Assert.NotEqual(GameCenterStatus.Loading, detail.Value.Status);
        Assert.Contains("did not complete", detail.Value.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NbaApiClient_SummaryRejectsNonNumericEventIds()
    {
        using var http = NbaApiClient.CreateHttpClient(
            new StubHttpMessageHandler((_, _) => StubHttpMessageHandler.JsonResponse(SyntheticNbaJson.Summary)));
        var client = new NbaApiClient(http);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            client.GetSummaryAsync("../scoreboard", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task NbaApiClient_SummaryMalformedJsonBecomesProviderError()
    {
        using var http = NbaApiClient.CreateHttpClient(
            new StubHttpMessageHandler((_, _) => StubHttpMessageHandler.JsonResponse("{")));
        var client = new NbaApiClient(http);

        var exception = await Assert.ThrowsAsync<NbaApiException>(() =>
            client.GetSummaryAsync("401937102", TestContext.Current.CancellationToken));
        Assert.Contains("malformed JSON", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NbaService_TeamScheduleMapsRecentAndUpcomingGames()
    {
        await using var harness = new Harness();
        harness.Api.TeamScheduleHandler = (_, _, _) => Task.FromResult(SyntheticNbaModels.Scoreboard(
            SyntheticNbaModels.Event("old", "2026-12-06T20:00Z", "post",
                description: "Final", name: "STATUS_FINAL",
                home: "BOS", away: "NYK", homeScore: "108", awayScore: "99"),
            SyntheticNbaModels.Event("next", "2026-12-09T00:00Z", "pre",
                description: "Scheduled", home: "BOS", away: "MIA")));

        var schedule = await harness.Service.GetTeamScheduleAsync(
            "BOS",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("Boston Celtics", schedule.TeamName);
        var recent = Assert.Single(schedule.RecentResults);
        Assert.Equal("old", recent.Game.GameKey);
        Assert.Equal("W", recent.Result);
        Assert.Equal("NYK", recent.OpponentAbbreviation);
        var next = Assert.Single(schedule.Upcoming);
        Assert.Equal("next", next.Game.GameKey);
        Assert.Equal("MIA", next.OpponentAbbreviation);
        Assert.True(next.IsHome);
    }

    private static readonly JsonSerializerOptions SummaryJsonOptions = new(JsonSerializerDefaults.Web);

    private static NbaSummaryResponse Summary() =>
        JsonSerializer.Deserialize<NbaSummaryResponse>(
            SyntheticNbaJson.Summary,
            SummaryJsonOptions)!;

    private sealed class RegistryProvider : ISportsScoreboardService
    {
        public RegistryProvider(string sportId, string displayName)
        {
            SportId = sportId;
            DisplayName = displayName;
            SportsState = new UiState<SportsScoreboardSnapshot>(
                new SportsScoreboardSnapshot
                {
                    SportId = sportId,
                    Date = new DateOnly(2026, 12, 6),
                    Status = SportsDataStatus.Ok,
                });
        }

        public string SportId { get; }

        public string DisplayName { get; }

        public IReadOnlyList<SportTeam> Teams => [];

        public UiState<SportsScoreboardSnapshot> SportsState { get; }

        public Task StartAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task StopAsync() => Task.CompletedTask;

        public IDisposable Acquire() => new NoopLease();

        private sealed class NoopLease : IDisposable
        {
            public void Dispose()
            {
            }
        }
    }

    private sealed class Harness : IAsyncDisposable
    {
        public Harness()
        {
            Time = new ManualTimeProvider(Start);
            Service = new NbaScoreboardService(
                Api,
                Time,
                TimeZoneInfo.Utc,
                CultureInfo.InvariantCulture,
                NullLogger<NbaScoreboardService>.Instance);
        }

        public ManualTimeProvider Time { get; }

        public ScriptedNbaApiClient Api { get; } = new();

        public NbaScoreboardService Service { get; }

        public async Task<IDisposable> AcquireAsync()
        {
            await Service.StartAsync(TestContext.Current.CancellationToken);
            return Service.Acquire();
        }

        public async Task WaitForStatusAsync(SportsDataStatus status)
        {
            await TestWait.UntilAsync(
                () => Service.State.Value.Status == status,
                $"NBA scoreboard status {status}");
        }

        public async ValueTask DisposeAsync() => await Service.StopAsync();
    }
}

internal sealed class ScriptedNbaApiClient : INbaApiClient
{
    private int _callCount;

    public Func<DateOnly, CancellationToken, Task<NbaScoreboardResponse>> Handler { get; set; } =
        (_, _) => throw new InvalidOperationException("No NBA handler was configured.");

    public int CallCount => Volatile.Read(ref _callCount);

    public ConcurrentQueue<string> Dates { get; } = new();

    public Task<NbaScoreboardResponse> GetScoreboardAsync(
        DateOnly requestedDate,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _callCount);
        Dates.Enqueue(requestedDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        return Handler(requestedDate, cancellationToken);
    }

    public Task<NbaSummaryResponse> GetSummaryAsync(
        string eventId,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _summaryCallCount);
        return SummaryHandler(eventId, cancellationToken);
    }

    private int _summaryCallCount;

    public int SummaryCallCount => Volatile.Read(ref _summaryCallCount);

    public Func<string, CancellationToken, Task<NbaSummaryResponse>> SummaryHandler { get; set; } =
        (_, _) => throw new NotSupportedException("Game Center summary is not scripted in this test.");

    public Func<string, int, CancellationToken, Task<NbaScoreboardResponse>> TeamScheduleHandler { get; set; } =
        (_, _, _) => throw new NotSupportedException("NBA team schedule is not scripted in this test.");

    public Task<NbaScoreboardResponse> GetTeamScheduleAsync(
        string teamAbbreviation,
        int season,
        CancellationToken cancellationToken = default) =>
        TeamScheduleHandler(teamAbbreviation, season, cancellationToken);
}

internal static class SyntheticNbaModels
{
    public static NbaScoreboardResponse Scoreboard(params NbaEvent[] events) =>
        new() { Events = [.. events] };

    public static NbaEvent Event(
        string id,
        string date,
        string state,
        string description = "",
        string? name = null,
        string? detail = null,
        int? period = null,
        string? clock = null,
        string home = "TOR",
        string away = "BOS",
        string? homeScore = null,
        string? awayScore = null)
    {
        var homeCompetitor = new NbaCompetitor
        {
            HomeAway = "home",
            Score = homeScore,
            Team = new NbaTeam { Abbreviation = home, DisplayName = home },
        };
        var awayCompetitor = new NbaCompetitor
        {
            HomeAway = "away",
            Score = awayScore,
            Team = new NbaTeam { Abbreviation = away, DisplayName = away },
        };

        return new NbaEvent
        {
            Id = id,
            Date = DateTimeOffset.Parse(date, CultureInfo.InvariantCulture),
            Status = new NbaStatus
            {
                Period = period,
                DisplayClock = clock,
                Type = new NbaStatusType
                {
                    Name = name,
                    State = state,
                    Description = description,
                    Detail = detail ?? description,
                },
            },
            Competitions =
            [
                new NbaCompetition
                {
                    Date = DateTimeOffset.Parse(date, CultureInfo.InvariantCulture),
                    Competitors = [homeCompetitor, awayCompetitor],
                },
            ],
        };
    }
}

internal static class SyntheticNbaJson
{
    public const string Scoreboard = """
{
  "events": [
    {
      "id": "nba-live",
      "date": "2026-12-06T20:00Z",
      "status": {
        "clock": 342,
        "displayClock": "5:42",
        "period": 2,
        "type": { "name": "STATUS_IN_PROGRESS", "state": "in", "description": "In Progress", "detail": "5:42 - 2nd Quarter" }
      },
      "competitions": [
        {
          "date": "2026-12-06T20:00Z",
          "competitors": [
            { "homeAway": "home", "score": "58", "team": { "abbreviation": "TOR", "displayName": "Toronto Raptors" } },
            { "homeAway": "away", "score": "54", "team": { "abbreviation": "BOS", "displayName": "Boston Celtics" } }
          ]
        }
      ]
    },
    {
      "id": "nba-scheduled",
      "date": "2026-12-06T23:00Z",
      "status": { "period": 0, "type": { "name": "STATUS_SCHEDULED", "state": "pre", "description": "Scheduled" } },
      "competitions": [
        {
          "competitors": [
            { "homeAway": "home", "score": "0", "team": { "abbreviation": "NYK" } },
            { "homeAway": "away", "score": "0", "team": { "abbreviation": "PHX" } }
          ]
        }
      ]
    }
  ]
}
""";

    public const string Summary = """
{
  "plays": [
    { "id": "1", "sequenceNumber": "1", "type": { "text": "3PT Jump Shot" }, "text": "Player A makes 3-point jump shot (Player B assists)", "awayScore": 0, "homeScore": 3, "period": { "number": 1, "displayValue": "1st Quarter" }, "clock": { "displayValue": "11:42" }, "scoringPlay": true, "scoreValue": 3, "team": { "id": "19" }, "participants": [ { "athlete": { "id": "1" } }, { "athlete": { "id": "2" } } ] },
    { "id": "2", "sequenceNumber": "2", "type": { "text": "Free Throw" }, "text": "Player C makes free throw 1 of 2", "awayScore": 1, "homeScore": 3, "period": { "number": 1, "displayValue": "1st Quarter" }, "clock": { "displayValue": "11:20" }, "scoringPlay": true, "scoreValue": 1, "team": { "id": "5" }, "participants": [ { "athlete": { "id": "3" } } ] }
  ],
  "boxscore": { "players": [
    { "team": { "id": "19", "abbreviation": "DEN", "displayName": "Denver Nuggets" }, "statistics": [ { "keys": [ "minutes", "points", "rebounds", "assists", "steals", "blocks" ], "labels": [ "MIN", "PTS", "REB", "AST", "STL", "BLK" ], "totals": [ "240", "102", "44", "26", "8", "5" ], "athletes": [ { "athlete": { "id": "1", "displayName": "Player A" }, "stats": [ "32", "30", "8", "6", "2", "1" ] }, { "athlete": { "id": "2", "displayName": "Player B" }, "stats": [ "30", "10", "5", "12", "1", "0" ] } ] } ] },
    { "team": { "id": "5", "abbreviation": "SAC", "displayName": "Sacramento Kings" }, "statistics": [ { "keys": [ "minutes", "points", "rebounds", "assists", "steals", "blocks" ], "labels": [ "MIN", "PTS", "REB", "AST", "STL", "BLK" ], "totals": [ "240", "86", "40", "20", "6", "3" ], "athletes": [ { "athlete": { "id": "3", "displayName": "Player C" }, "stats": [ "28", "20", "4", "3", "1", "2" ] } ] } ] }
  ] }
}
""";
}
