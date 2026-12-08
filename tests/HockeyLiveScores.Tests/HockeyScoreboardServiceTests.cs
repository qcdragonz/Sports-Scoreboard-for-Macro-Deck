using System.Globalization;
using HockeyLiveScores.Nhl;
using HockeyLiveScores.Nhl.Models;
using HockeyLiveScores.Runtime;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class HockeyScoreboardServiceTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 6, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task StartWithoutConsumers_MakesNoRequest()
    {
        await using var harness = new Harness();

        await harness.Service.StartAsync(TestContext.Current.CancellationToken);
        await Task.Delay(100, TestContext.Current.CancellationToken);

        Assert.Equal(0, harness.Api.CallCount);
        Assert.Equal(HockeyScoreboardStatus.Loading, harness.Service.State.Value.Status);
    }

    [Fact]
    public async Task MultipleConsumers_ShareOneDailyRequest()
    {
        await using var harness = new Harness();
        harness.RespondWithFinal();

        using var first = await harness.AcquireAsync();
        using var second = await harness.AcquireAsync();

        await harness.WaitForStatusAsync(HockeyScoreboardStatus.Ok);

        Assert.Equal(1, harness.Api.CallCount);
        Assert.Equal(new DateOnly(2026, 12, 6), harness.Service.State.Value.Date);
        Assert.Equal("score:2026-12-06", Assert.Single(harness.Api.Calls));
    }

    [Fact]
    public async Task DailyRows_CoverLiveIntermissionScheduledFinalAndUnknownGames()
    {
        await using var harness = new Harness();
        harness.Api.DailyScoresHandler = (_, _) => Task.FromResult(SyntheticNhlModels.Daily(
            SyntheticNhlModels.ScheduleGame(
                1,
                "LIVE",
                Start.AddMinutes(-40),
                homeAbbreviation: "MTL",
                awayAbbreviation: "OTT",
                homeScore: 1,
                awayScore: 2,
                period: SyntheticNhlModels.Period(2, "REG"),
                clock: SyntheticNhlModels.Clock(600, running: true)),
            SyntheticNhlModels.ScheduleGame(
                2,
                "LIVE",
                Start.AddMinutes(-30),
                homeAbbreviation: "NYR",
                awayAbbreviation: "BOS",
                homeScore: 1,
                awayScore: 1,
                period: SyntheticNhlModels.Period(2, "REG"),
                clock: SyntheticNhlModels.Clock(645, running: false, inIntermission: true)),
            SyntheticNhlModels.ScheduleGame(
                3,
                "FUT",
                Start.AddHours(2),
                homeAbbreviation: "VGK",
                awayAbbreviation: "SEA"),
            SyntheticNhlModels.ScheduleGame(
                4,
                "OFF",
                Start.AddHours(-3),
                homeAbbreviation: "CAR",
                awayAbbreviation: "CBJ",
                homeScore: 4,
                awayScore: 1,
                period: SyntheticNhlModels.Period(4, "OT"),
                clock: SyntheticNhlModels.Clock(77, running: false),
                gameOutcome: new NhlGameOutcome { LastPeriodType = "OT" }),
            SyntheticNhlModels.ScheduleGame(
                5,
                "OFF",
                Start.AddHours(-2),
                homeAbbreviation: "MTL",
                awayAbbreviation: "TOR",
                homeScore: 2,
                awayScore: 3,
                period: SyntheticNhlModels.Period(4, "SO"),
                clock: SyntheticNhlModels.Clock(0, running: false),
                gameOutcome: new NhlGameOutcome { LastPeriodType = "SO" }),
            SyntheticNhlModels.ScheduleGame(
                6,
                "XYZ",
                Start.AddHours(4),
                homeAbbreviation: "PIT",
                awayAbbreviation: "WSH"),
            SyntheticNhlModels.ScheduleGame(
                7,
                "FUT",
                Start.AddHours(3),
                homeAbbreviation: "LAK",
                awayAbbreviation: "ANA")));

        using var lease = await harness.AcquireAsync();
        await harness.WaitForStatusAsync(HockeyScoreboardStatus.Ok);

        var snapshot = harness.Service.State.Value;
        Assert.Equal(7, snapshot.Games.Count);
        Assert.Equal(2, snapshot.LiveCount);
        Assert.Equal([1L, 2L, 3L, 7L, 4L, 5L, 6L], snapshot.Games.Select(game => game.GameId));

        var live = snapshot.Games[0];
        Assert.True(live.IsLive);
        Assert.Equal("OTT", live.AwayAbbreviation);
        Assert.Equal("MTL", live.HomeAbbreviation);
        Assert.Equal(2, live.AwayScore);
        Assert.Equal(1, live.HomeScore);
        Assert.Equal("Live 2nd 10:00", live.StatusLine);
        Assert.Equal("2nd", live.Period);
        Assert.Equal("10:00", live.Clock);

        var intermission = snapshot.Games[1];
        Assert.True(intermission.IsLive);
        Assert.Equal("2nd Intermission", intermission.StatusLine);
        Assert.Equal("2nd Intermission", intermission.StatusText);

        var scheduled = snapshot.Games[2];
        Assert.True(scheduled.IsScheduled);
        Assert.StartsWith("Scheduled", scheduled.StatusLine, StringComparison.Ordinal);
        Assert.Null(scheduled.AwayScore);
        Assert.Null(scheduled.Clock);

        var finalOt = snapshot.Games[4];
        Assert.True(finalOt.IsFinal);
        Assert.Equal("Final (OT)", finalOt.StatusLine);
        Assert.Equal("Final", finalOt.StatusText);
        Assert.Equal("OT", finalOt.FinalDetail);
        Assert.Equal("OT", finalOt.Period);

        var finalSo = snapshot.Games[5];
        Assert.Equal("Final (SO)", finalSo.StatusLine);

        var unknown = snapshot.Games[6];
        Assert.Equal("Unknown", unknown.StatusLine);
        Assert.Equal(3, unknown.SortRank);

        var filtered = snapshot.GamesFor("MTL");
        Assert.Equal([1L, 5L], filtered.Select(game => game.GameId));
        Assert.Empty(snapshot.GamesFor("ZZZ"));
    }

    [Fact]
    public async Task IntermissionLabels_UseOnlyTheProviderPeriodAndIntermissionFlag()
    {
        await using var harness = new Harness();
        harness.Api.DailyScoresHandler = (_, _) => Task.FromResult(SyntheticNhlModels.Daily(
            IntermissionGame(10, 1, "REG"),
            IntermissionGame(11, 2, "REG"),
            IntermissionGame(12, 3, "REG"),
            IntermissionGame(13, 4, "OT"),
            IntermissionGame(14, 5, "OT"),
            IntermissionGame(15, null, "REG"),
            IntermissionGame(16, 0, "REG"),
            IntermissionGame(17, 3, "SO"),
            SyntheticNhlModels.ScheduleGame(
                18,
                "LIVE",
                Start.AddMinutes(-10),
                homeAbbreviation: "MTL",
                awayAbbreviation: "OTT",
                homeScore: 1,
                awayScore: 1,
                period: SyntheticNhlModels.Period(2, "REG"),
                clock: SyntheticNhlModels.Clock(600, running: true))));

        using var lease = await harness.AcquireAsync();
        await harness.WaitForStatusAsync(HockeyScoreboardStatus.Ok);

        var games = harness.Service.State.Value.Games.ToDictionary(game => game.GameId);
        Assert.Equal("1st Intermission", games[10].StatusLine);
        Assert.Equal("2nd Intermission", games[11].StatusLine);
        Assert.Equal("3rd Intermission", games[12].StatusLine);
        Assert.Equal("OT Intermission", games[13].StatusLine);
        Assert.Equal("2nd OT Intermission", games[14].StatusLine);
        Assert.Equal("Intermission", games[15].StatusLine);
        Assert.Equal("Intermission", games[16].StatusLine);
        Assert.Equal("Intermission", games[17].StatusLine);
        Assert.Equal("2nd Intermission", games[11].StatusText);
        Assert.Equal("Live 2nd 10:00", games[18].StatusLine);
        Assert.Equal("Live", games[18].StatusText);
    }

    [Fact]
    public async Task Intermission_ReturnsToLiveClockOnTheNextPoll()
    {
        await using var harness = new Harness();
        var game = SyntheticNhlModels.ScheduleGame(
            1,
            "LIVE",
            Start.AddMinutes(-40),
            homeAbbreviation: "MTL",
            awayAbbreviation: "OTT",
            homeScore: 1,
            awayScore: 1,
            period: SyntheticNhlModels.Period(2, "REG"),
            clock: SyntheticNhlModels.Clock(1200, running: false, inIntermission: true));
        harness.Api.DailyScoresHandler = (_, _) =>
            Task.FromResult(SyntheticNhlModels.Daily(game));

        using var lease = await harness.AcquireAsync();
        await harness.WaitForStatusAsync(HockeyScoreboardStatus.Ok);
        Assert.Equal("2nd Intermission", harness.Service.State.Value.Games[0].StatusLine);
        Assert.Equal("2nd Intermission", harness.Service.State.Value.Games[0].StatusText);

        game = SyntheticNhlModels.ScheduleGame(
            1,
            "LIVE",
            Start.AddMinutes(-40),
            homeAbbreviation: "MTL",
            awayAbbreviation: "OTT",
            homeScore: 1,
            awayScore: 1,
            period: SyntheticNhlModels.Period(2, "REG"),
            clock: SyntheticNhlModels.Clock(1200, running: true, inIntermission: false));

        harness.Time.Advance(TimeSpan.FromSeconds(31));
        await harness.WaitForCallCountAsync(2);
        await TestWait.UntilAsync(
            () => harness.Service.State.Value.Games[0].StatusLine.StartsWith(
                "Live 2nd",
                StringComparison.Ordinal),
            "intermission returned to a live clock");

        Assert.Equal("Live", harness.Service.State.Value.Games[0].StatusText);
        Assert.Equal("20:00", harness.Service.State.Value.Games[0].Clock);
    }

    private static NhlScheduleGame IntermissionGame(long id, int? period, string? periodType) =>
        SyntheticNhlModels.ScheduleGame(
            id,
            "LIVE",
            Start.AddMinutes(-30),
            homeAbbreviation: "MTL",
            awayAbbreviation: "OTT",
            homeScore: 1,
            awayScore: 1,
            period: SyntheticNhlModels.Period(period, periodType),
            clock: SyntheticNhlModels.Clock(1200, running: false, inIntermission: true));

    [Fact]
    public async Task NoGames_IsAnEmptyOkBoard()
    {
        await using var harness = new Harness();
        harness.Api.DailyScoresHandler = (_, _) =>
            Task.FromResult(SyntheticNhlModels.Daily());

        using var lease = await harness.AcquireAsync();
        await harness.WaitForStatusAsync(HockeyScoreboardStatus.Ok);

        Assert.False(harness.Service.State.Value.HasGames);
        Assert.Equal(0, harness.Service.State.Value.LiveCount);
    }

    [Fact]
    public async Task LivePolling_RespectsMinimumSpacing()
    {
        await using var harness = new Harness();
        harness.RespondWithLive();

        using var lease = await harness.AcquireAsync();
        await harness.WaitForStatusAsync(HockeyScoreboardStatus.Ok);

        var initialCalls = harness.Api.CallCount;
        harness.Time.Advance(TimeSpan.FromSeconds(19));
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.Equal(initialCalls, harness.Api.CallCount);

        harness.Time.Advance(TimeSpan.FromSeconds(1));
        await harness.WaitForCallCountAsync(initialCalls + 1);
    }

    [Fact]
    public async Task TransientFailure_KeepsStaleRowsAndRecoversOnTheNextPoll()
    {
        await using var harness = new Harness();
        harness.RespondWithFinal();

        using var lease = await harness.AcquireAsync();
        await harness.WaitForStatusAsync(HockeyScoreboardStatus.Ok);
        var calls = harness.Api.CallCount;

        harness.Api.DailyScoresHandler = (_, _) =>
            Task.FromException<NhlDailyScoreResponse>(
                new NhlApiException("offline", System.Net.HttpStatusCode.ServiceUnavailable, "score/2026-12-06"));
        harness.Time.Advance(TimeSpan.FromMinutes(31));
        await harness.WaitForStatusAsync(HockeyScoreboardStatus.Stale);

        Assert.NotEmpty(harness.Service.State.Value.Games);
        Assert.NotNull(harness.Service.State.Value.ErrorMessage);

        harness.Api.DailyScoresHandler = (_, _) =>
            Task.FromResult(SyntheticNhlModels.Daily(FinalGame()));
        harness.Time.Advance(HockeyPollingPolicy.GetBackoff(1));
        await harness.WaitForStatusAsync(HockeyScoreboardStatus.Ok);

        Assert.True(harness.Api.CallCount > calls);
    }

    [Fact]
    public async Task FirstFailure_IsUnavailableWithoutRows()
    {
        await using var harness = new Harness();
        harness.Api.DailyScoresHandler = (_, _) =>
            Task.FromException<NhlDailyScoreResponse>(
                new NhlApiException("offline", System.Net.HttpStatusCode.ServiceUnavailable, "score/2026-12-06"));

        using var lease = await harness.AcquireAsync();
        await harness.WaitForStatusAsync(HockeyScoreboardStatus.Unavailable);

        Assert.False(harness.Service.State.Value.HasGames);
        Assert.NotNull(harness.Service.State.Value.ErrorMessage);
    }

    [Fact]
    public async Task LocalDateChange_RequestsTheNewExplicitDate()
    {
        await using var harness = new Harness(
            start: new DateTimeOffset(2026, 12, 6, 23, 59, 50, TimeSpan.Zero));
        harness.RespondWithFinal();

        using var lease = await harness.AcquireAsync();
        await harness.WaitForStatusAsync(HockeyScoreboardStatus.Ok);
        Assert.Equal(new DateOnly(2026, 12, 6), harness.Service.State.Value.Date);

        for (var attempt = 0;
             attempt < 10 && harness.Service.State.Value.Date == new DateOnly(2026, 12, 6);
             attempt++)
        {
            harness.Time.Advance(TimeSpan.FromMinutes(31));
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        await harness.WaitForDateAsync(new DateOnly(2026, 12, 7));

        Assert.Contains("score:2026-12-07", harness.Api.Calls);
    }

    [Fact]
    public async Task ReleasingTheLastConsumer_StopsPolling()
    {
        await using var harness = new Harness();
        harness.RespondWithLive();

        var lease = await harness.AcquireAsync();
        await harness.WaitForStatusAsync(HockeyScoreboardStatus.Ok);
        var calls = harness.Api.CallCount;

        lease.Dispose();
        harness.Time.Advance(TimeSpan.FromMinutes(5));
        await Task.Delay(150, TestContext.Current.CancellationToken);

        Assert.Equal(calls, harness.Api.CallCount);
    }

    private static NhlScheduleGame FinalGame() =>
        SyntheticNhlModels.ScheduleGame(
            2026020471,
            "OFF",
            Start.AddHours(-2),
            homeAbbreviation: "MTL",
            awayAbbreviation: "TOR",
            homeScore: 4,
            awayScore: 2,
            period: SyntheticNhlModels.Period(3, "REG"),
            clock: SyntheticNhlModels.Clock(0, running: false));

    private sealed class Harness : IAsyncDisposable
    {
        public Harness(DateTimeOffset? start = null)
        {
            Time = new ManualTimeProvider(start ?? Start);
            Service = new HockeyScoreboardService(
                Api,
                Time,
                TimeZoneInfo.Utc,
                CultureInfo.InvariantCulture,
                NullLogger<HockeyScoreboardService>.Instance);
        }

        public ManualTimeProvider Time { get; }

        public ScriptedNhlApiClient Api { get; } = new();

        public HockeyScoreboardService Service { get; }

        public async Task<IDisposable> AcquireAsync()
        {
            await Service.StartAsync(TestContext.Current.CancellationToken);
            return Service.Acquire();
        }

        public void RespondWithLive()
        {
            Api.DailyScoresHandler = (_, _) => Task.FromResult(SyntheticNhlModels.Daily(
                SyntheticNhlModels.ScheduleGame(
                    1,
                    "LIVE",
                    Start.AddMinutes(-10),
                    homeAbbreviation: "MTL",
                    awayAbbreviation: "OTT",
                    homeScore: 1,
                    awayScore: 1,
                    period: SyntheticNhlModels.Period(1, "REG"),
                    clock: SyntheticNhlModels.Clock(1200, running: true))));
        }

        public void RespondWithFinal()
        {
            Api.DailyScoresHandler = (_, _) =>
                Task.FromResult(SyntheticNhlModels.Daily(FinalGame()));
        }

        public async Task WaitForStatusAsync(HockeyScoreboardStatus status)
        {
            try
            {
                await TestWait.UntilAsync(
                    () => Service.State.Value.Status == status,
                    $"scoreboard status {status}");
            }
            catch (TimeoutException exception)
            {
                throw new TimeoutException(
                    $"scoreboard status {status}; actual {Service.State.Value.Status}; " +
                    $"error {Service.State.Value.ErrorMessage ?? "none"}; calls {Api.CallCount}",
                    exception);
            }
        }

        public async Task WaitForCallCountAsync(int count)
        {
            await TestWait.UntilAsync(
                () => Api.CallCount >= count,
                $"scoreboard API call count {count}");
        }

        public async Task WaitForDateAsync(DateOnly date)
        {
            await TestWait.UntilAsync(
                () => Service.State.Value.Date == date
                    && Service.State.Value.Status == HockeyScoreboardStatus.Ok,
                $"scoreboard date {date}");
        }

        public async ValueTask DisposeAsync()
        {
            await Service.StopAsync();
        }
    }
}
