using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using HockeyLiveScores.Mlb;
using HockeyLiveScores.Mlb.Models;
using HockeyLiveScores.Runtime;
using HockeyLiveScores.Sports;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class MlbProviderTests
{
    private static readonly UiSurface Surface = new()
    {
        Kind = UiSurfaceKinds.Dialog,
        SessionMode = UiSessionModes.Exclusive,
        Attributes = new Dictionary<string, JsonElement>(StringComparer.Ordinal),
    };

    private static readonly JsonSerializerOptions FixtureJsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly DateTimeOffset Start = new(2026, 7, 1, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task MlbApiClient_UsesExplicitDateAndHydratedSchedule()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            StubHttpMessageHandler.JsonResponse(SyntheticMlbJson.Schedule));
        using var http = MlbApiClient.CreateHttpClient(handler);
        var client = new MlbApiClient(http);

        var response = await client.GetScheduleAsync(
            new DateOnly(2026, 7, 1),
            TestContext.Current.CancellationToken);

        Assert.Single(response.Dates!);
        Assert.Equal(
            "https://statsapi.mlb.com/api/v1/schedule?sportId=1&date=2026-07-01&hydrate=team,linescore",
            handler.LastRequestUri?.AbsoluteUri);
        var game = Assert.Single(response.Dates![0].Games!);
        Assert.Equal(824818, game.GamePk);
        Assert.Equal("Final", game.Status?.DetailedState);
        Assert.Equal(9, game.Linescore?.CurrentInning);
    }

    [Fact]
    public void MlbTeamCatalog_ContainsThirtyUniqueTeams()
    {
        Assert.Equal(30, MlbTeamCatalog.All.Count);
        Assert.Equal(
            30,
            MlbTeamCatalog.All.Select(team => team.Abbreviation).Distinct(StringComparer.Ordinal).Count());
        Assert.Contains(MlbTeamCatalog.All, team => team.Abbreviation == "TOR");
        Assert.True(MlbTeamCatalog.TryNormalize("tor", out var normalized));
        Assert.Equal("TOR", normalized);
    }

    [Fact]
    public async Task MlbService_RealCaptureMapsCwsBadgeNameScoreAndStatus()
    {
        var response = JsonSerializer.Deserialize<MlbScheduleResponse>(
            File.ReadAllText(Path.Combine(
                AppContext.BaseDirectory,
                "Fixtures",
                "Mlb",
                "mlb-cws-schedule-20260628-0702.json")),
            FixtureJsonOptions)!;
        await using var harness = new Harness();
        harness.Api.Handler = (_, _) => Task.FromResult(response);
        using var lease = await harness.AcquireAsync();
        await harness.WaitForStatusAsync(SportsDataStatus.Ok);

        var cws = Assert.Single(
            harness.Service.State.Value.Games,
            game => game.GameKey == "824580");
        Assert.Equal("CWS", cws.HomeAbbreviation);
        Assert.Equal("KC", cws.AwayAbbreviation);
        Assert.Equal(4, cws.HomeScore);
        Assert.Equal(5, cws.AwayScore);
        Assert.True(cws.IsFinal);
        Assert.Equal("Final", cws.StatusText);

        var registry = new SportsRegistry([harness.Service]);
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default with { SportId = SportsIds.Mlb });
        var host = UiTestHost.Render(
            HockeySportsCenterView.Build(registry, configuration, Surface),
            Surface);
        host.SetBox(16, 10);

        Assert.NotEmpty(host.ByText("CWS"));
        Assert.NotEmpty(host.ByText("Chicago White Sox"));
        Assert.NotEmpty(host.ByText("Kansas City Royals"));
        Assert.NotEmpty(host.ByText("5"));
        Assert.NotEmpty(host.ByText("4"));
    }

    [Fact]
    public async Task MlbService_BuildsBaseballSituationsAndExtraInnings()
    {
        await using var harness = new Harness();
        harness.Api.Handler = (_, _) => Task.FromResult(SyntheticMlbModels.Schedule(
            SyntheticMlbModels.Game(
                1,
                "2026-07-01T20:00Z",
                "Live",
                "In Progress",
                currentInning: 5,
                inningState: "Bottom",
                outs: 1,
                balls: 2,
                strikes: 1,
                first: true,
                second: true,
                home: "TOR",
                away: "NYY",
                homeScore: 3,
                awayScore: 2),
            SyntheticMlbModels.Game(
                2,
                "2026-07-01T23:00Z",
                "Preview",
                "Scheduled",
                home: "BOS",
                away: "BAL"),
            SyntheticMlbModels.Game(
                3,
                "2026-07-01T18:00Z",
                "Final",
                "Final",
                currentInning: 10,
                home: "CHC",
                away: "STL",
                homeScore: 5,
                awayScore: 4),
            SyntheticMlbModels.Game(
                4,
                "2026-07-01T22:00Z",
                "Postponed",
                "Postponed",
                home: "DET",
                away: "CLE")));

        using var lease = await harness.AcquireAsync();
        await harness.WaitForStatusAsync(SportsDataStatus.Ok);

        var snapshot = harness.Service.State.Value;
        Assert.Equal(SportsIds.Mlb, snapshot.SportId);
        var live = Assert.Single(snapshot.Games, game => game.GameKey == "1");
        Assert.Equal("Live Bottom 5th · 1 out · 2-1 · Runners 1st & 2nd", live.StatusLine);
        Assert.Equal(5, live.Baseball?.Inning);
        Assert.Equal("Bottom", live.Baseball?.Half);
        Assert.Equal(1, live.Baseball?.Outs);
        Assert.Equal(2, live.Baseball?.Balls);
        Assert.Equal(1, live.Baseball?.Strikes);
        Assert.True(live.Baseball?.FirstBase);
        Assert.True(live.Baseball?.SecondBase);

        var scheduled = Assert.Single(snapshot.Games, game => game.GameKey == "2");
        Assert.True(scheduled.IsScheduled);
        Assert.Null(scheduled.AwayScore);

        var final = Assert.Single(snapshot.Games, game => game.GameKey == "3");
        Assert.True(final.IsFinal);
        Assert.Equal("10", final.FinalDetail);
        Assert.Equal("/10", final.FinalDetailSuffix);
        Assert.Equal("Final/10", final.StatusLine);

        var postponed = Assert.Single(snapshot.Games, game => game.GameKey == "4");
        Assert.Equal("Postponed", postponed.StatusText);
        Assert.False(postponed.IsLive || postponed.IsScheduled || postponed.IsFinal);
    }

    [Fact]
    public async Task MlbService_SharesOneRequestAcrossConsumers()
    {
        await using var harness = new Harness();
        harness.Api.Handler = (_, _) => Task.FromResult(SyntheticMlbModels.Schedule(
            SyntheticMlbModels.Game(
                1,
                "2026-07-01T20:00Z",
                "Live",
                "In Progress",
                currentInning: 3,
                inningState: "Top",
                home: "TOR",
                away: "NYY",
                homeScore: 1,
                awayScore: 0)));

        using var first = await harness.AcquireAsync();
        using var second = await harness.AcquireAsync();
        await harness.WaitForStatusAsync(SportsDataStatus.Ok);

        Assert.Equal(1, harness.Api.CallCount);
        Assert.Equal("2026-07-01", Assert.Single(harness.Api.Dates));
    }

    [Fact]
    public async Task MlbService_RetainsStaleGamesAndRecovers()
    {
        await using var harness = new Harness();
        harness.Api.Handler = (_, _) => Task.FromResult(SyntheticMlbModels.Schedule(
            SyntheticMlbModels.Game(
                1,
                "2026-07-01T20:00Z",
                "Live",
                "In Progress",
                currentInning: 3,
                inningState: "Top",
                home: "TOR",
                away: "NYY",
                homeScore: 1,
                awayScore: 0)));

        using var lease = await harness.AcquireAsync();
        await harness.WaitForStatusAsync(SportsDataStatus.Ok);
        harness.Api.Handler = (_, _) => Task.FromException<MlbScheduleResponse>(
            new MlbApiException("offline", System.Net.HttpStatusCode.ServiceUnavailable));
        for (var attempt = 0;
             attempt < 10 && harness.Service.State.Value.Status != SportsDataStatus.Stale;
             attempt++)
        {
            harness.Time.Advance(TimeSpan.FromMinutes(31));
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        await harness.WaitForStatusAsync(SportsDataStatus.Stale);
        Assert.True(harness.Service.State.Value.HasGames);

        harness.Api.Handler = (_, _) => Task.FromResult(SyntheticMlbModels.Schedule(
            SyntheticMlbModels.Game(
                1,
                "2026-07-01T20:00Z",
                "Live",
                "In Progress",
                currentInning: 4,
                inningState: "Bottom",
                home: "TOR",
                away: "NYY",
                homeScore: 2,
                awayScore: 1)));
        for (var attempt = 0;
             attempt < 10 && harness.Service.State.Value.Status != SportsDataStatus.Ok;
             attempt++)
        {
            harness.Time.Advance(HockeyPollingPolicy.GetBackoff(1));
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        await harness.WaitForStatusAsync(SportsDataStatus.Ok);
        Assert.Equal("Bottom 4th", harness.Service.State.Value.Games[0].SituationLine?.Split(" · ")[0]);
    }

    [Fact]
    public async Task MlbService_TeamScheduleMapsRecentAndUpcomingGames()
    {
        await using var harness = new Harness();
        harness.Api.TeamScheduleHandler = (_, _, _, _) => Task.FromResult(new MlbScheduleResponse
        {
            Dates =
            [
                new MlbDate
                {
                    Date = "2026-06-30",
                    Games =
                    [
                        SyntheticMlbModels.Game(
                            1,
                            "2026-06-30T18:00Z",
                            "Final",
                            "Final",
                            home: "BOS",
                            away: "NYY",
                            homeScore: 5,
                            awayScore: 3),
                    ],
                },
                new MlbDate
                {
                    Date = "2026-07-02",
                    Games =
                    [
                        SyntheticMlbModels.Game(
                            2,
                            "2026-07-02T18:00Z",
                            "Preview",
                            "Scheduled",
                            home: "BOS",
                            away: "MIA"),
                    ],
                },
            ],
        });

        var schedule = await harness.Service.GetTeamScheduleAsync(
            "BOS",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("Boston Red Sox", schedule.TeamName);
        var recent = Assert.Single(schedule.RecentResults);
        Assert.Equal("1", recent.Game.GameKey);
        Assert.Equal("W", recent.Result);
        Assert.Equal("NYY", recent.OpponentAbbreviation);
        var next = Assert.Single(schedule.Upcoming);
        Assert.Equal("2", next.Game.GameKey);
        Assert.Equal("MIA", next.OpponentAbbreviation);
    }

    private sealed class Harness : IAsyncDisposable
    {
        public Harness()
        {
            Time = new ManualTimeProvider(Start);
            Service = new MlbScoreboardService(
                Api,
                Time,
                TimeZoneInfo.Utc,
                CultureInfo.InvariantCulture,
                NullLogger<MlbScoreboardService>.Instance);
        }

        public ManualTimeProvider Time { get; }

        public ScriptedMlbApiClient Api { get; } = new();

        public MlbScoreboardService Service { get; }

        public async Task<IDisposable> AcquireAsync()
        {
            await Service.StartAsync(TestContext.Current.CancellationToken);
            return Service.Acquire();
        }

        public async Task WaitForStatusAsync(SportsDataStatus status)
        {
            await TestWait.UntilAsync(
                () => Service.State.Value.Status == status,
                $"MLB scoreboard status {status}");
        }

        public async ValueTask DisposeAsync() => await Service.StopAsync();
    }
}

internal sealed class ScriptedMlbApiClient : IMlbApiClient
{
    private int _callCount;

    public Func<DateOnly, CancellationToken, Task<MlbScheduleResponse>> Handler { get; set; } =
        (_, _) => throw new InvalidOperationException("No MLB handler was configured.");

    public int CallCount => Volatile.Read(ref _callCount);

    public ConcurrentQueue<string> Dates { get; } = new();

    public Task<MlbScheduleResponse> GetScheduleAsync(
        DateOnly requestedDate,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _callCount);
        Dates.Enqueue(requestedDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        return Handler(requestedDate, cancellationToken);
    }

    public Task<MlbFeedResponse> GetFeedLiveAsync(
        long gamePk,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Game Center feed is not scripted in this test.");

    public Func<string, DateOnly, DateOnly, CancellationToken, Task<MlbScheduleResponse>> TeamScheduleHandler { get; set; } =
        (_, _, _, _) => throw new NotSupportedException("MLB team schedule is not scripted in this test.");

    public Task<MlbScheduleResponse> GetTeamScheduleAsync(
        string teamAbbreviation,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken = default) =>
        TeamScheduleHandler(teamAbbreviation, startDate, endDate, cancellationToken);
}

internal static class SyntheticMlbModels
{
    public static MlbScheduleResponse Schedule(params MlbGame[] games) =>
        new()
        {
            Dates = [new MlbDate { Date = "2026-07-01", Games = [.. games] }],
        };

    public static MlbGame Game(
        long gamePk,
        string date,
        string abstractState,
        string detailedState,
        int? currentInning = null,
        string? inningState = null,
        int? outs = null,
        int? balls = null,
        int? strikes = null,
        bool first = false,
        bool second = false,
        bool third = false,
        string home = "TOR",
        string away = "NYY",
        int? homeScore = null,
        int? awayScore = null) =>
        new()
        {
            GamePk = gamePk,
            GameDate = DateTimeOffset.Parse(date, CultureInfo.InvariantCulture),
            Status = new MlbStatus
            {
                AbstractGameState = abstractState,
                DetailedState = detailedState,
                CodedGameState = abstractState[0].ToString(),
            },
            Teams = new MlbTeams
            {
                Home = new MlbTeamSide
                {
                    Score = homeScore,
                    Team = new MlbTeam { Abbreviation = home, Name = home },
                },
                Away = new MlbTeamSide
                {
                    Score = awayScore,
                    Team = new MlbTeam { Abbreviation = away, Name = away },
                },
            },
            Linescore = currentInning is null && inningState is null
                ? null
                : new MlbLinescore
                {
                    CurrentInning = currentInning,
                    CurrentInningOrdinal = currentInning switch
                    {
                        1 => "1st",
                        2 => "2nd",
                        3 => "3rd",
                        _ => $"{currentInning}th",
                    },
                    InningState = inningState,
                    IsTopInning = inningState == "Top",
                    Outs = outs,
                    Balls = balls,
                    Strikes = strikes,
                    Offense = new MlbOffense
                    {
                        First = first ? new MlbRunner { Id = 1 } : null,
                        Second = second ? new MlbRunner { Id = 2 } : null,
                        Third = third ? new MlbRunner { Id = 3 } : null,
                    },
                },
        };
}

internal static class SyntheticMlbJson
{
    public const string Schedule = """
{
  "dates": [
    {
      "date": "2026-07-01",
      "games": [
        {
          "gamePk": 824818,
          "gameDate": "2026-07-01T16:35:00Z",
          "status": { "abstractGameState": "Final", "codedGameState": "F", "detailedState": "Final", "statusCode": "F" },
          "teams": {
            "home": { "score": 6, "team": { "abbreviation": "BAL", "name": "Baltimore Orioles" } },
            "away": { "score": 1, "team": { "abbreviation": "CWS", "name": "Chicago White Sox" } }
          },
          "linescore": { "currentInning": 9, "currentInningOrdinal": "9th", "inningState": "Top", "isTopInning": true, "outs": 3, "balls": 0, "strikes": 2 }
        }
      ]
    }
  ]
}
""";
}
