using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using HockeyLiveScores.Runtime;
using HockeyLiveScores.Soccer;
using HockeyLiveScores.Soccer.Models;
using HockeyLiveScores.Sports;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class SoccerProviderTests
{
    private static readonly UiSurface Surface = new()
    {
        Kind = UiSurfaceKinds.Dialog,
        SessionMode = UiSessionModes.Exclusive,
        Attributes = new Dictionary<string, JsonElement>(StringComparer.Ordinal),
    };

    private static readonly JsonSerializerOptions FixtureJsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly DateTimeOffset Start = new(2026, 12, 6, 20, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task SoccerService_RealBundesligaCaptureMapsLongNamesBadgesScoresAndAttribution()
    {
        var matches = JsonSerializer.Deserialize<List<SoccerMatchDto>>(
            File.ReadAllText(Path.Combine(
                AppContext.BaseDirectory,
                "Fixtures",
                "Soccer",
                "openliga-bl1-2026.json")),
            FixtureJsonOptions)!;
        await using var harness = new Harness(new DateTimeOffset(2026, 8, 29, 15, 0, 0, TimeSpan.Zero));
        harness.ConfigureCatalog(League("bl1", "1. Fußball-Bundesliga 2026/2027"));
        var teams = matches
            .SelectMany(match => new[] { match.Team1, match.Team2 })
            .Where(team => team?.TeamId is > 0)
            .GroupBy(team => team!.TeamId)
            .Select(group => group.First()!)
            .ToList();
        harness.Api.TeamsHandler = (_, _, _) => Task.FromResult<IReadOnlyList<SoccerTeamDto>>(teams);
        harness.Api.MatchesHandler = (_, _, _) => Task.FromResult<IReadOnlyList<SoccerMatchDto>>(matches);
        harness.Api.GroupMatchesHandler = (_, _, _, _) => Task.FromResult<IReadOnlyList<SoccerMatchDto>>(matches);
        harness.Api.LastChangeHandler = (_, _, _, _) => Task.FromResult<string?>("2026-08-29T15:00:00");
        using var lease = await harness.AcquireAsync("bl1", 2026);
        await harness.WaitForStatusAsync("bl1", 2026, SportsDataStatus.Ok);

        var snapshot = harness.Service.StateFor("bl1", 2026).Value;
        var game = Assert.Single(snapshot.Games, item => item.GameKey == "83158");
        Assert.Equal("RB Leipzig", game.HomeName);
        Assert.Equal("Borussia Mönchengladbach", game.AwayName);
        Assert.Equal(3, game.HomeScore);
        Assert.Equal(0, game.AwayScore);
        Assert.True(game.IsFinal);

        var registry = new SportsRegistry([harness.Service]);
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default with
            {
                SportId = SportsIds.Soccer,
                CompetitionId = "bl1",
                Season = 2026,
            });
        var host = UiTestHost.Render(
            HockeySportsCenterView.Build(registry, configuration, Surface),
            Surface);
        host.SetBox(16, 10);

        Assert.NotEmpty(host.ByText("RB Leipzig"));
        Assert.NotEmpty(host.ByText("Borussia Mönchengladbach"));
        Assert.NotEmpty(host.ByText("RL"));
        Assert.NotEmpty(host.ByText("BM"));
        Assert.NotEmpty(host.ByText("3–0"));
        Assert.Contains("SportsCenter.DataSource", host.Describe(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SoccerApiClient_UsesExactNoAuthPathsAndDeserializes()
    {
        var handler = new StubHttpMessageHandler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            var json = path switch
            {
                "/getavailableleagues/2026" => LeagueJson,
                "/getavailableteams/pl/2026" => TeamJson,
                "/getmatchdata/pl/2026" => MatchJson,
                "/getmatchdata/pl/2026/1" => MatchJson,
                "/getlastchangedate/pl/2026/1" => "\"2026-12-06T19:30:00\"",
                _ => "[]",
            };
            return StubHttpMessageHandler.JsonResponse(json);
        });
        using var http = SoccerApiClient.CreateHttpClient(handler);
        var client = new SoccerApiClient(http);

        var leagues = await client.GetAvailableLeaguesAsync(
            2026,
            TestContext.Current.CancellationToken);
        Assert.Single(leagues);
        Assert.Equal("pl", leagues[0].LeagueShortcut);
        Assert.Equal(1, leagues[0].Sport?.SportId);
        Assert.Equal(
            "https://api.openligadb.de/getavailableleagues/2026",
            handler.LastRequestUri?.AbsoluteUri);
        Assert.Null(handler.LastAuthorization);
        Assert.Contains("application/json", handler.LastAcceptHeader, StringComparison.Ordinal);

        var teams = await client.GetAvailableTeamsAsync(
            "pl",
            2026,
            TestContext.Current.CancellationToken);
        Assert.Equal(2, teams.Count);
        Assert.Equal(
            "https://api.openligadb.de/getavailableteams/pl/2026",
            handler.LastRequestUri?.AbsoluteUri);

        var season = await client.GetMatchesAsync(
            "pl",
            2026,
            TestContext.Current.CancellationToken);
        Assert.Single(season);
        Assert.Equal(1, season[0].Group?.GroupOrderId);
        Assert.Equal(2026, season[0].LeagueSeason);
        Assert.Equal(45, season[0].Goals![0].MatchMinute);
        Assert.Equal("HalfTime", season[0].MatchResults![0].ResultTypeKind);
        Assert.Equal(
            "https://api.openligadb.de/getmatchdata/pl/2026",
            handler.LastRequestUri?.AbsoluteUri);

        var group = await client.GetMatchesAsync(
            "pl",
            2026,
            1,
            TestContext.Current.CancellationToken);
        Assert.Single(group);
        Assert.Equal(
            "https://api.openligadb.de/getmatchdata/pl/2026/1",
            handler.LastRequestUri?.AbsoluteUri);

        var change = await client.GetLastChangeAsync(
            "pl",
            2026,
            1,
            TestContext.Current.CancellationToken);
        Assert.Equal("2026-12-06T19:30:00", change);
        Assert.Equal(
            "https://api.openligadb.de/getlastchangedate/pl/2026/1",
            handler.LastRequestUri?.AbsoluteUri);
    }

    [Fact]
    public async Task SoccerApiClient_ReportsRetryAfterAndHttpErrors()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
        {
            var response = StubHttpMessageHandler.JsonResponse(
                "{}",
                HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new RetryConditionHeaderValue(
                TimeSpan.FromSeconds(60));
            return response;
        });
        using var http = SoccerApiClient.CreateHttpClient(handler);
        var client = new SoccerApiClient(http);

        var exception = await Assert.ThrowsAsync<SoccerApiException>(() =>
            client.GetAvailableLeaguesAsync(
                2026,
                TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.TooManyRequests, exception.StatusCode);
        Assert.Equal(TimeSpan.FromSeconds(60), exception.RetryAfter);
    }

    [Fact]
    public async Task SoccerApiClient_PropagatesCancellation()
    {
        using var http = SoccerApiClient.CreateHttpClient(
            new StubHttpMessageHandler((_, _) =>
                StubHttpMessageHandler.JsonResponse("[]")));
        var client = new SoccerApiClient(http);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.GetAvailableLeaguesAsync(2026, cancellation.Token));
    }

    [Fact]
    public async Task SoccerService_SelectsResultsByKindNotArrayOrder()
    {
        await using var harness = new Harness(Start);
        harness.ConfigureCatalog(League("pl", "Premier League"));
        harness.Api.TeamsHandler = (_, _, _) => Task.FromResult<IReadOnlyList<SoccerTeamDto>>(
        [
            Team(1, "FC Arsenal", "Arsenal"),
            Team(2, "Liverpool", "Liverpool"),
        ]);
        harness.Api.MatchesHandler = (_, _, _) => Task.FromResult<IReadOnlyList<SoccerMatchDto>>(
        [
            Match(
                1,
                "2026-12-06T14:00:00Z",
                true,
                1,
                "FC Arsenal",
                2,
                "Liverpool",
                results:
                [
                    Result("AfterPenalties", 3, 5, 4),
                    Result("Unknown", 9, 9, 9),
                    Result("AfterExtraTime", 1, 1, 3),
                    Result("After90Minutes", 1, 1, 2),
                ]),
        ]);
        harness.Api.LastChangeHandler = (_, _, _, _) =>
            Task.FromResult<string?>("2026-12-06T12:00:00");

        using var lease = await harness.AcquireAsync();
        await harness.WaitForStatusAsync("pl", 2026, SportsDataStatus.Ok);

        var game = Assert.Single(harness.Service.StateFor("pl", 2026).Value.Games);
        Assert.Equal(1, game.HomeScore);
        Assert.Equal(1, game.AwayScore);
        Assert.Equal("pens 3–5", game.FinalDetail);
        Assert.Equal(3, game.Soccer?.PenaltyHome);
        Assert.Equal(5, game.Soccer?.PenaltyAway);
    }

    [Fact]
    public async Task SoccerService_EmptyCatalogExposesFallbackAndUnavailableState()
    {
        await using var harness = new Harness(Start);
        harness.Api.LeaguesHandler = (_, _) =>
            Task.FromResult<IReadOnlyList<SoccerLeagueDto>>([]);

        await harness.Service.EnsureCatalogAsync(TestContext.Current.CancellationToken);

        var catalog = harness.Service.CatalogState.Value;
        Assert.Equal(SportsDataStatus.Unavailable, catalog.Status);
        Assert.Empty(catalog.Competitions);
        Assert.False(string.IsNullOrWhiteSpace(catalog.ErrorMessage));
        Assert.Contains(
            harness.Service.Competitions,
            competition => competition.CompetitionId == SoccerCompetitionCatalog.DefaultCompetitionId);
    }

    [Fact]
    public async Task SoccerService_BuildsHonestStatusesAndStageScores()
    {
        await using var harness = new Harness(Start);
        harness.ConfigureCatalog(League("pl", "Premier League"));
        harness.Api.TeamsHandler = (_, _, _) => Task.FromResult<IReadOnlyList<SoccerTeamDto>>(
        [
            Team(1, "FC Arsenal", "Arsenal"),
            Team(2, "Liverpool", "Liverpool"),
        ]);

        var matches = new List<SoccerMatchDto>
        {
            Match(
                1,
                "2026-12-06T20:00:00Z",
                false,
                1,
                "FC Arsenal",
                2,
                "Liverpool",
                results: [Result("HalfTime", 0, 1, 1)],
                goals: [Goal(22, "Saka", 0, 1)]),
            Match(2, "2026-12-06T23:00:00Z", false, 1, "FC Arsenal", 2, "Liverpool"),
            Match(
                3,
                "2026-12-06T14:00:00Z",
                true,
                1,
                "FC Arsenal",
                2,
                "Liverpool",
                results: [Result("HalfTime", 1, 0, 1), Result("After90Minutes", 2, 1, 2)]),
            Match(
                4,
                "2026-12-06T15:00:00Z",
                true,
                1,
                "FC Arsenal",
                2,
                "Liverpool",
                results: [Result("After90Minutes", 1, 1, 1), Result("AfterExtraTime", 2, 1, 2)]),
            Match(
                5,
                "2026-12-06T16:00:00Z",
                true,
                1,
                "FC Arsenal",
                2,
                "Liverpool",
                results:
                [
                    Result("After90Minutes", 1, 1, 1),
                    Result("AfterExtraTime", 1, 1, 2),
                    Result("AfterPenalties", 3, 5, 3),
                ]),
            Match(6, "2026-12-06T19:00:00Z", false, 1, "FC Arsenal", 2, "Liverpool"),
        };

        harness.Api.MatchesHandler = (_, _, _) =>
            Task.FromResult<IReadOnlyList<SoccerMatchDto>>(matches);
        harness.Api.LastChangeHandler = (_, _, _, _) =>
            Task.FromResult<string?>("2026-12-06T12:00:00");

        using var lease = await harness.AcquireAsync();
        await harness.WaitForStatusAsync("pl", 2026, SportsDataStatus.Ok);

        var snapshot = harness.Service.StateFor("pl", 2026).Value;
        Assert.Equal(SportsIds.Soccer, snapshot.SportId);
        Assert.Equal("Premier League", snapshot.CompetitionName);
        Assert.Equal(6, snapshot.Games.Count);

        var inProgress = Assert.Single(snapshot.Games, game => game.GameKey == "1");
        Assert.True(inProgress.IsInProgress);
        Assert.False(inProgress.IsLive);
        Assert.Equal("In progress", inProgress.StatusText);
        Assert.Null(inProgress.HomeScore);
        Assert.Null(inProgress.AwayScore);
        Assert.Equal("HT 0–1", inProgress.SituationLine);
        Assert.True(inProgress.Soccer?.HasHalfTime);
        Assert.Equal(1, inProgress.Soccer?.Goals.Count);

        var scheduled = Assert.Single(snapshot.Games, game => game.GameKey == "2");
        Assert.True(scheduled.IsScheduled);
        Assert.Null(scheduled.HomeScore);

        var final = Assert.Single(snapshot.Games, game => game.GameKey == "3");
        Assert.True(final.IsFinal);
        Assert.Equal(2, final.HomeScore);
        Assert.Equal(1, final.AwayScore);
        Assert.Null(final.FinalDetail);

        var afterExtraTime = Assert.Single(snapshot.Games, game => game.GameKey == "4");
        Assert.Equal("AET", afterExtraTime.FinalDetail);
        Assert.Equal("Final (AET)", afterExtraTime.StatusLine);

        var penalties = Assert.Single(snapshot.Games, game => game.GameKey == "5");
        Assert.Equal(1, penalties.HomeScore);
        Assert.Equal(1, penalties.AwayScore);
        Assert.Equal("pens 3–5", penalties.FinalDetail);
        Assert.Equal(3, penalties.Soccer?.PenaltyHome);
        Assert.Equal(5, penalties.Soccer?.PenaltyAway);

        var awaiting = Assert.Single(snapshot.Games, game => game.GameKey == "6");
        Assert.Equal("Awaiting update", awaiting.StatusText);
        Assert.False(awaiting.IsLive);
        Assert.False(awaiting.IsInProgress);
        Assert.Null(awaiting.HomeScore);
        Assert.Null(awaiting.SituationLine);
        Assert.Null(awaiting.Clock);
    }

    [Fact]
    public async Task SoccerService_NeverInventsLiveStateFromKickoffTime()
    {
        await using var harness = new Harness(Start);
        harness.ConfigureCatalog(League("pl", "Premier League"));
        harness.Api.TeamsHandler = (_, _, _) => Task.FromResult<IReadOnlyList<SoccerTeamDto>>(
        [
            Team(1, "FC Arsenal", "Arsenal"),
            Team(2, "Liverpool", "Liverpool"),
        ]);
        harness.Api.MatchesHandler = (_, _, _) => Task.FromResult<IReadOnlyList<SoccerMatchDto>>(
        [
            Match(1, "2026-12-06T20:00:00Z", false, 1, "FC Arsenal", 2, "Liverpool"),
        ]);
        harness.Api.LastChangeHandler = (_, _, _, _) =>
            Task.FromResult<string?>("2026-12-06T12:00:00");

        using var lease = await harness.AcquireAsync();
        await harness.WaitForStatusAsync("pl", 2026, SportsDataStatus.Ok);

        var game = Assert.Single(harness.Service.StateFor("pl", 2026).Value.Games);
        Assert.False(game.IsLive);
        Assert.False(game.IsInProgress);
        Assert.Equal("Awaiting update", game.StatusText);
        Assert.Null(game.Clock);
        Assert.Null(game.Period);
        Assert.Null(game.SituationLine);
    }

    [Fact]
    public async Task SoccerService_SharesOneRequestAcrossConsumers()
    {
        await using var harness = new Harness(Start);
        harness.ConfigureCatalog(League("pl", "Premier League"));
        harness.Api.TeamsHandler = (_, _, _) => Task.FromResult<IReadOnlyList<SoccerTeamDto>>(
        [
            Team(1, "FC Arsenal", "Arsenal"),
            Team(2, "Liverpool", "Liverpool"),
        ]);
        harness.Api.MatchesHandler = (_, _, _) => Task.FromResult<IReadOnlyList<SoccerMatchDto>>(
        [
            Match(1, "2026-12-06T20:00:00Z", false, 1, "FC Arsenal", 2, "Liverpool"),
        ]);
        harness.Api.LastChangeHandler = (_, _, _, _) =>
            Task.FromResult<string?>("2026-12-06T12:00:00");

        using var first = await harness.AcquireAsync();
        using var second = await harness.AcquireAsync();
        await harness.WaitForStatusAsync("pl", 2026, SportsDataStatus.Ok);

        Assert.Equal(1, harness.Api.LeagueCalls);
        Assert.Equal(1, harness.Api.SeasonCalls);
        Assert.Equal(1, harness.Api.TeamCalls);
    }

    [Fact]
    public async Task SoccerService_KeepsIndependentCompetitionSnapshots()
    {
        await using var harness = new Harness(Start);
        harness.ConfigureCatalog(
            League("pl", "Premier League"),
            League("bl1", "Bundesliga"));
        harness.Api.TeamsHandler = (shortcut, _, _) =>
            Task.FromResult<IReadOnlyList<SoccerTeamDto>>(
                string.Equals(shortcut, "pl", StringComparison.OrdinalIgnoreCase)
                    ? [Team(1, "FC Arsenal", "Arsenal"), Team(2, "Liverpool", "Liverpool")]
                    : [Team(10, "FC Bayern", "Bayern"), Team(20, "Dortmund", "Dortmund")]);
        harness.Api.MatchesHandler = (shortcut, _, _) =>
            Task.FromResult<IReadOnlyList<SoccerMatchDto>>(
                string.Equals(shortcut, "pl", StringComparison.OrdinalIgnoreCase)
                    ? [Match(100, "2026-12-06T20:00:00Z", false, 1, "FC Arsenal", 2, "Liverpool")]
                    : [Match(200, "2026-12-06T20:00:00Z", false, 10, "FC Bayern", 20, "Dortmund")]);
        harness.Api.LastChangeHandler = (_, _, _, _) =>
            Task.FromResult<string?>("2026-12-06T12:00:00");

        using var premier = await harness.AcquireAsync("pl", 2026);
        using var bundesliga = await harness.AcquireAsync("bl1", 2026);
        await harness.WaitForStatusAsync("pl", 2026, SportsDataStatus.Ok);
        await harness.WaitForStatusAsync("bl1", 2026, SportsDataStatus.Ok);

        var pl = harness.Service.StateFor("pl", 2026).Value;
        var bl1 = harness.Service.StateFor("bl1", 2026).Value;
        Assert.Equal("Premier League", pl.CompetitionName);
        Assert.Equal("Bundesliga", bl1.CompetitionName);
        Assert.Equal("100", Assert.Single(pl.Games).GameKey);
        Assert.Equal("200", Assert.Single(bl1.Games).GameKey);
        Assert.Equal(2, harness.Api.SeasonCalls);
        Assert.Equal(2, harness.Api.TeamCalls);
        Assert.Equal(1, harness.Api.LeagueCalls);
    }

    [Fact]
    public async Task SoccerService_PollsLastChangeAndRefreshesOnlyTheGroup()
    {
        await using var harness = new Harness(Start);
        harness.ConfigureCatalog(League("pl", "Premier League"));
        harness.Api.TeamsHandler = (_, _, _) => Task.FromResult<IReadOnlyList<SoccerTeamDto>>(
        [
            Team(1, "FC Arsenal", "Arsenal"),
            Team(2, "Liverpool", "Liverpool"),
        ]);

        var initial = Match(
            1,
            "2026-12-06T20:00:00Z",
            false,
            1,
            "FC Arsenal",
            2,
            "Liverpool",
            goals: [Goal(10, "Saka", 1, 0)],
            lastUpdate: "v1");
        harness.Api.MatchesHandler = (_, _, _) =>
            Task.FromResult<IReadOnlyList<SoccerMatchDto>>([initial]);
        harness.Api.LastChangeHandler = (_, _, _, _) =>
            Task.FromResult<string?>("v1");
        harness.Api.GroupMatchesHandler = (_, _, _, _) =>
            Task.FromResult<IReadOnlyList<SoccerMatchDto>>([initial]);

        using var lease = await harness.AcquireAsync();
        await harness.WaitForStatusAsync("pl", 2026, SportsDataStatus.Ok);
        Assert.Equal(0, harness.Api.GroupCalls);

        var updated = Match(
            1,
            "2026-12-06T20:00:00Z",
            false,
            1,
            "FC Arsenal",
            2,
            "Liverpool",
            goals: [Goal(10, "Saka", 1, 0), Goal(20, "Salah", 1, 1)],
            lastUpdate: "v2");
        harness.Api.LastChangeHandler = (_, _, _, _) =>
            Task.FromResult<string?>("v2");
        harness.Api.GroupMatchesHandler = (_, _, _, _) =>
            Task.FromResult<IReadOnlyList<SoccerMatchDto>>([updated]);

        harness.Time.Advance(TimeSpan.FromSeconds(90));
        await TestWait.UntilAsync(
            () => harness.Service.StateFor("pl", 2026).Value.Games
                .Single()
                .Soccer?.Goals.Count == 2,
            "Soccer group refresh");

        Assert.Equal(1, harness.Api.SeasonCalls);
        Assert.True(harness.Api.GroupCalls >= 1);
    }

    [Fact]
    public async Task SoccerService_RetainsStaleGamesAndRecovers()
    {
        await using var harness = new Harness(Start);
        harness.ConfigureCatalog(League("pl", "Premier League"));
        harness.Api.TeamsHandler = (_, _, _) => Task.FromResult<IReadOnlyList<SoccerTeamDto>>(
        [
            Team(1, "FC Arsenal", "Arsenal"),
            Team(2, "Liverpool", "Liverpool"),
        ]);
        var match = Match(
            1,
            "2026-12-06T20:00:00Z",
            false,
            1,
            "FC Arsenal",
            2,
            "Liverpool",
            goals: [Goal(10, "Saka", 1, 0)]);
        harness.Api.MatchesHandler = (_, _, _) =>
            Task.FromResult<IReadOnlyList<SoccerMatchDto>>([match]);
        harness.Api.LastChangeHandler = (_, _, _, _) =>
            Task.FromResult<string?>("2026-12-06T12:00:00");
        harness.Api.GroupMatchesHandler = (_, _, _, _) =>
            Task.FromResult<IReadOnlyList<SoccerMatchDto>>([match]);

        using var lease = await harness.AcquireAsync();
        await harness.WaitForStatusAsync("pl", 2026, SportsDataStatus.Ok);

        harness.Api.LastChangeHandler = (_, _, _, _) =>
            Task.FromException<string?>(new SoccerApiException(
                "offline",
                HttpStatusCode.ServiceUnavailable));
        harness.Time.Advance(TimeSpan.FromSeconds(90));
        await harness.WaitForStatusAsync("pl", 2026, SportsDataStatus.Stale);
        Assert.True(harness.Service.StateFor("pl", 2026).Value.HasGames);

        harness.Api.LastChangeHandler = (_, _, _, _) =>
            Task.FromResult<string?>("2026-12-06T12:00:00");
        harness.Time.Advance(TimeSpan.FromSeconds(30));
        await harness.WaitForStatusAsync("pl", 2026, SportsDataStatus.Ok);
    }

    [Fact]
    public async Task SoccerService_HonoursRetryAfterWithoutHammering()
    {
        await using var harness = new Harness(Start);
        harness.ConfigureCatalog(League("pl", "Premier League"));
        harness.Api.TeamsHandler = (_, _, _) => Task.FromResult<IReadOnlyList<SoccerTeamDto>>(
        [
            Team(1, "FC Arsenal", "Arsenal"),
            Team(2, "Liverpool", "Liverpool"),
        ]);
        var match = Match(
            1,
            "2026-12-06T20:00:00Z",
            false,
            1,
            "FC Arsenal",
            2,
            "Liverpool",
            goals: [Goal(10, "Saka", 1, 0)]);
        harness.Api.MatchesHandler = (_, _, _) =>
            Task.FromResult<IReadOnlyList<SoccerMatchDto>>([match]);
        harness.Api.LastChangeHandler = (_, _, _, _) =>
            Task.FromResult<string?>("2026-12-06T12:00:00");
        harness.Api.GroupMatchesHandler = (_, _, _, _) =>
            Task.FromResult<IReadOnlyList<SoccerMatchDto>>([match]);

        using var lease = await harness.AcquireAsync();
        await harness.WaitForStatusAsync("pl", 2026, SportsDataStatus.Ok);

        harness.Api.LastChangeHandler = (_, _, _, _) =>
            Task.FromException<string?>(new SoccerApiException(
                "rate limited",
                HttpStatusCode.TooManyRequests,
                TimeSpan.FromSeconds(120)));
        harness.Time.Advance(TimeSpan.FromSeconds(90));
        await harness.WaitForStatusAsync("pl", 2026, SportsDataStatus.Stale);
        var callsAfterFailure = harness.Api.ChangeCalls;

        harness.Time.Advance(TimeSpan.FromSeconds(60));
        Assert.Equal(callsAfterFailure, harness.Api.ChangeCalls);

        harness.Api.LastChangeHandler = (_, _, _, _) =>
            Task.FromResult<string?>("2026-12-06T12:00:00");
        harness.Time.Advance(TimeSpan.FromSeconds(60));
        await TestWait.UntilAsync(
            () => harness.Api.ChangeCalls > callsAfterFailure,
            "Soccer retry-after poll");
    }

    [Fact]
    public async Task SoccerService_UsesTorontoLocalDateForCrossMidnightFixtures()
    {
        var toronto = TimeZoneInfo.FindSystemTimeZoneById("America/Toronto");
        await using var harness = new Harness(
            new DateTimeOffset(2026, 12, 7, 3, 0, 0, TimeSpan.Zero),
            toronto);
        harness.ConfigureCatalog(League("pl", "Premier League"));
        harness.Api.TeamsHandler = (_, _, _) => Task.FromResult<IReadOnlyList<SoccerTeamDto>>(
        [
            Team(1, "FC Arsenal", "Arsenal"),
            Team(2, "Liverpool", "Liverpool"),
        ]);
        harness.Api.MatchesHandler = (_, _, _) =>
            Task.FromResult<IReadOnlyList<SoccerMatchDto>>(
            [
                Match(
                    1,
                    "2026-12-07T02:00:00Z",
                    true,
                    1,
                    "FC Arsenal",
                    2,
                    "Liverpool",
                    results: [Result("After90Minutes", 2, 1, 1)],
                    group: 1),
                Match(
                    2,
                    "2026-12-06T04:00:00Z",
                    true,
                    1,
                    "FC Arsenal",
                    2,
                    "Liverpool",
                    results: [Result("After90Minutes", 0, 1, 1)],
                    group: 2),
            ]);
        harness.Api.LastChangeHandler = (_, _, _, _) =>
            Task.FromResult<string?>("2026-12-06T12:00:00");

        using var lease = await harness.AcquireAsync();
        await harness.WaitForStatusAsync("pl", 2026, SportsDataStatus.Ok);

        var snapshot = harness.Service.StateFor("pl", 2026).Value;
        Assert.Equal(new DateOnly(2026, 12, 6), snapshot.Date);
        var game = Assert.Single(snapshot.Games);
        Assert.Equal("1", game.GameKey);
        Assert.Equal("9:00 PM", game.StartTime);
    }

    [Fact]
    public async Task SoccerCompetitionCatalog_MatchesOnlySupportedFootballCompetitions()
    {
        await using var harness = new Harness(Start);
        harness.Api.LeaguesHandler = (_, _) => Task.FromResult<IReadOnlyList<SoccerLeagueDto>>(
        [
            League("pl", "Premier League 2026/2027"),
            League("epl", "Eng Premierleague"),
            League("bl1", "1. Fußball-Bundesliga 2026/2027"),
            League("ucl", "Champions League 2026/2027"),
            League("uel2026", "Europa League 2026/27"),
            League("uecl2026", "Conference League 2026/27"),
            League("ERE", "Eredivisie"),
            League("WCL", "UEFA Women's Champions League"),
            League("PDC", "PDC Darts-WM", sport: "Darts", sportId: 2),
            League("test", "OpenLigaDB-Testliga"),
        ]);

        await harness.Service.EnsureCatalogAsync(TestContext.Current.CancellationToken);

        var catalog = harness.Service.CatalogState.Value;
        Assert.Equal(SportsDataStatus.Ok, catalog.Status);
        Assert.Equal(2026, catalog.Season);
        var ids = catalog.Competitions.Select(competition => competition.CompetitionId).ToList();
        Assert.Contains("pl", ids);
        Assert.Contains("bl1", ids);
        Assert.Contains("ucl", ids);
        Assert.Contains("uel", ids);
        Assert.Contains("uecl", ids);
        Assert.Contains("ere", ids);
        Assert.DoesNotContain("WCL", ids);
        Assert.DoesNotContain("PDC", ids);
        Assert.DoesNotContain("test", ids);

        var premier = catalog.Competitions.Single(competition => competition.CompetitionId == "pl");
        Assert.Equal("pl", premier.ProviderShortcut);
        var europa = catalog.Competitions.Single(competition => competition.CompetitionId == "uel");
        Assert.Equal("uel2026", europa.ProviderShortcut);
    }

    [Fact]
    public async Task SoccerService_RetainsTheLastGoodCatalogOnFailure()
    {
        await using var harness = new Harness(Start);
        harness.ConfigureCatalog(League("pl", "Premier League"));

        await harness.Service.EnsureCatalogAsync(TestContext.Current.CancellationToken);
        Assert.Equal(SportsDataStatus.Ok, harness.Service.CatalogState.Value.Status);
        Assert.Single(harness.Service.CatalogState.Value.Competitions);

        harness.Api.LeaguesHandler = (_, _) =>
            Task.FromException<IReadOnlyList<SoccerLeagueDto>>(
                new SoccerApiException("offline", HttpStatusCode.ServiceUnavailable));
        harness.Time.Advance(TimeSpan.FromHours(7));

        await harness.Service.EnsureCatalogAsync(TestContext.Current.CancellationToken);

        var catalog = harness.Service.CatalogState.Value;
        Assert.Equal(SportsDataStatus.Stale, catalog.Status);
        Assert.Single(catalog.Competitions);
        Assert.False(string.IsNullOrWhiteSpace(catalog.ErrorMessage));
    }

    [Fact]
    public async Task SoccerService_ScopesTeamIdsToTheirCompetition()
    {
        await using var harness = new Harness(Start);
        harness.ConfigureCatalog(
            League("pl", "Premier League"),
            League("bl1", "Bundesliga"));
        harness.Api.TeamsHandler = (shortcut, _, _) =>
            Task.FromResult<IReadOnlyList<SoccerTeamDto>>(
                string.Equals(shortcut, "pl", StringComparison.OrdinalIgnoreCase)
                    ? [Team(1, "FC Arsenal", "Arsenal")]
                    : [Team(2, "FC Arsenal", "Arsenal")]);
        harness.Api.MatchesHandler = (_, _, _) =>
            Task.FromResult<IReadOnlyList<SoccerMatchDto>>([]);
        harness.Api.LastChangeHandler = (_, _, _, _) =>
            Task.FromResult<string?>("2026-12-06T12:00:00");

        using var premier = await harness.AcquireAsync("pl", 2026);
        using var bundesliga = await harness.AcquireAsync("bl1", 2026);
        await harness.WaitForStatusAsync("pl", 2026, SportsDataStatus.Ok);
        await harness.WaitForStatusAsync("bl1", 2026, SportsDataStatus.Ok);

        var plTeams = harness.Service.TeamsFor("pl", 2026);
        var blTeams = harness.Service.TeamsFor("bl1", 2026);
        Assert.Equal("1", Assert.Single(plTeams).Abbreviation);
        Assert.Equal("2", Assert.Single(blTeams).Abbreviation);
    }

    [Fact]
    public async Task SoccerService_RefreshesTheSeasonAtLocalMidnight()
    {
        var toronto = TimeZoneInfo.FindSystemTimeZoneById("America/Toronto");
        await using var harness = new Harness(
            new DateTimeOffset(2026, 12, 6, 23, 50, 0, TimeSpan.Zero),
            toronto);
        harness.ConfigureCatalog(League("pl", "Premier League"));
        harness.Api.TeamsHandler = (_, _, _) => Task.FromResult<IReadOnlyList<SoccerTeamDto>>(
        [
            Team(1, "FC Arsenal", "Arsenal"),
            Team(2, "Liverpool", "Liverpool"),
        ]);
        harness.Api.MatchesHandler = (_, _, _) =>
            Task.FromResult<IReadOnlyList<SoccerMatchDto>>(
            [
                Match(
                    1,
                    "2026-12-06T23:00:00Z",
                    true,
                    1,
                    "FC Arsenal",
                    2,
                    "Liverpool",
                    results: [Result("After90Minutes", 2, 1, 1)]),
            ]);
        harness.Api.LastChangeHandler = (_, _, _, _) =>
            Task.FromResult<string?>("2026-12-06T12:00:00");

        using var lease = await harness.AcquireAsync();
        await harness.WaitForStatusAsync("pl", 2026, SportsDataStatus.Ok);
        Assert.Equal(new DateOnly(2026, 12, 6), harness.Service.StateFor("pl", 2026).Value.Date);
        Assert.Single(harness.Service.StateFor("pl", 2026).Value.Games);
        Assert.Equal(1, harness.Api.SeasonCalls);

        // Let the loop schedule its long delay before the manual clock jumps. The provider adds
        // one second to the local-midnight boundary so the local date has actually rolled over.
        await Task.Delay(100, TestContext.Current.CancellationToken);
        harness.Time.Advance(
            TimeSpan.FromHours(5)
            + TimeSpan.FromMinutes(11)
            + TimeSpan.FromSeconds(1));
        await TestWait.UntilAsync(
            () => harness.Service.StateFor("pl", 2026).Value.Date == new DateOnly(2026, 12, 7)
                && harness.Service.StateFor("pl", 2026).Value.Games.Count == 0,
            "Soccer local-date rollover");

        Assert.Equal(2, harness.Api.SeasonCalls);
    }

    private sealed class Harness : IAsyncDisposable
    {
        public Harness(DateTimeOffset start, TimeZoneInfo? timeZone = null)
        {
            Time = new ManualTimeProvider(start);
            Service = new SoccerScoreboardService(
                Api,
                Time,
                timeZone ?? TimeZoneInfo.Utc,
                CultureInfo.InvariantCulture,
                NullLogger<SoccerScoreboardService>.Instance);
        }

        public ManualTimeProvider Time { get; }

        public ScriptedSoccerApiClient Api { get; } = new();

        public SoccerScoreboardService Service { get; }

        public void ConfigureCatalog(params SoccerLeagueDto[] leagues)
        {
            Api.LeaguesHandler = (_, _) =>
                Task.FromResult<IReadOnlyList<SoccerLeagueDto>>(leagues);
        }

        public async Task<IDisposable> AcquireAsync(
            string competition = "pl",
            int season = 2026)
        {
            await Service.StartAsync(TestContext.Current.CancellationToken);
            return Service.Acquire(competition, season);
        }

        public async Task WaitForStatusAsync(
            string competition,
            int season,
            SportsDataStatus status)
        {
            await TestWait.UntilAsync(
                () => Service.StateFor(competition, season).Value.Status == status,
                $"Soccer scoreboard status {status}");
        }

        public async ValueTask DisposeAsync() => await Service.StopAsync();
    }

    private static SoccerLeagueDto League(
        string shortcut,
        string name,
        string sport = "Fußball",
        int sportId = 1) =>
        new()
        {
            LeagueId = 5000 + (int)(unchecked((uint)shortcut.GetHashCode(StringComparison.Ordinal)) % 1000),
            LeagueName = name,
            LeagueShortcut = shortcut,
            LeagueSeason = "2026",
            Sport = new SoccerSportDto { SportId = sportId, SportName = sport },
        };

    private static SoccerTeamDto Team(int id, string name, string? shortName = null) =>
        new()
        {
            TeamId = id,
            TeamName = name,
            ShortName = shortName ?? name,
        };

    private static SoccerMatchDto Match(
        long id,
        string utc,
        bool finished,
        int homeId,
        string homeName,
        int awayId,
        string awayName,
        IReadOnlyList<SoccerResultDto>? results = null,
        IReadOnlyList<SoccerGoalDto>? goals = null,
        int group = 1,
        string lastUpdate = "2026-12-06T12:00:00") =>
        new()
        {
            MatchId = id,
            MatchDateTimeUtc = utc,
            MatchDateTime = utc,
            LeagueSeason = 2026,
            Group = new SoccerGroupDto
            {
                GroupName = $"{group}. Spieltag",
                GroupOrderId = group,
                GroupId = 6000 + group,
            },
            Team1 = new SoccerTeamDto
            {
                TeamId = homeId,
                TeamName = homeName,
                ShortName = homeName,
            },
            Team2 = new SoccerTeamDto
            {
                TeamId = awayId,
                TeamName = awayName,
                ShortName = awayName,
            },
            MatchIsFinished = finished,
            MatchResults = results is null ? [] : [.. results],
            Goals = goals is null ? [] : [.. goals],
            LastUpdateDateTime = lastUpdate,
        };

    private static SoccerResultDto Result(string kind, int home, int away, int order) =>
        new()
        {
            ResultTypeKind = kind,
            ResultTypeId = kind switch
            {
                "HalfTime" => 1,
                "After90Minutes" => 2,
                "AfterExtraTime" => 4,
                "AfterPenalties" => 5,
                _ => 3,
            },
            PointsTeam1 = home,
            PointsTeam2 = away,
            ResultOrderId = order,
        };

    private static SoccerGoalDto Goal(int? minute, string scorer, int home, int away) =>
        new()
        {
            MatchMinute = minute,
            GoalGetterName = scorer,
            ScoreTeam1 = home,
            ScoreTeam2 = away,
        };

    private const string LeagueJson =
        """
        [
          {
            "leagueId": 5996,
            "leagueName": "Premier League 2026/2027",
            "leagueShortcut": "pl",
            "leagueSeason": "2026",
            "sport": { "sportId": 1, "sportName": "Fußball" }
          }
        ]
        """;

    private const string TeamJson =
        """
        [
          { "teamId": 1, "teamName": "FC Arsenal", "shortName": "Arsenal", "tla": null },
          { "teamId": 2, "teamName": "Liverpool", "shortName": "Liverpool", "tla": null }
        ]
        """;

    private const string MatchJson =
        """
        [
          {
            "matchID": 100,
            "matchDateTime": "2026-12-06T20:00:00",
            "matchDateTimeUTC": "2026-12-06T19:00:00Z",
            "leagueId": 5996,
            "leagueName": "Premier League 2026/2027",
            "leagueShortcut": "pl",
            "leagueSeason": 2026,
            "group": { "groupName": "1. Spieltag", "groupOrderID": 1, "groupID": 7001 },
            "team1": { "teamId": 1, "teamName": "FC Arsenal", "shortName": "Arsenal", "tla": null },
            "team2": { "teamId": 2, "teamName": "Liverpool", "shortName": "Liverpool", "tla": null },
            "matchIsFinished": false,
            "matchResults": [
              { "resultID": 1, "resultName": "Halbzeit", "pointsTeam1": 0, "pointsTeam2": 1, "resultOrderID": 1, "resultTypeID": 1, "resultTypeKind": "HalfTime" }
            ],
            "goals": [
              { "goalID": 1, "scoreTeam1": 0, "scoreTeam2": 1, "matchMinute": "45+2", "goalGetterName": "Salah", "isPenalty": false, "isOwnGoal": false, "isOvertime": false }
            ],
            "lastUpdateDateTime": "2026-12-06T19:30:00"
          }
        ]
        """;
}

internal sealed class ScriptedSoccerApiClient : ISoccerApiClient
{
    private int _leagueCalls;
    private int _seasonCalls;
    private int _teamCalls;
    private int _groupCalls;
    private int _changeCalls;

    public Func<int, CancellationToken, Task<IReadOnlyList<SoccerLeagueDto>>> LeaguesHandler { get; set; } =
        (_, _) => throw new InvalidOperationException("No Soccer league handler was configured.");

    public Func<string, int, CancellationToken, Task<IReadOnlyList<SoccerTeamDto>>> TeamsHandler { get; set; } =
        (_, _, _) => throw new InvalidOperationException("No Soccer team handler was configured.");

    public Func<string, int, CancellationToken, Task<IReadOnlyList<SoccerMatchDto>>> MatchesHandler { get; set; } =
        (_, _, _) => throw new InvalidOperationException("No Soccer match handler was configured.");

    public Func<string, int, int, CancellationToken, Task<IReadOnlyList<SoccerMatchDto>>> GroupMatchesHandler { get; set; } =
        (_, _, _, _) => throw new InvalidOperationException("No Soccer group handler was configured.");

    public Func<string, int, int, CancellationToken, Task<string?>> LastChangeHandler { get; set; } =
        (_, _, _, _) => throw new InvalidOperationException("No Soccer change handler was configured.");

    public int LeagueCalls => Volatile.Read(ref _leagueCalls);

    public int SeasonCalls => Volatile.Read(ref _seasonCalls);

    public int TeamCalls => Volatile.Read(ref _teamCalls);

    public int GroupCalls => Volatile.Read(ref _groupCalls);

    public int ChangeCalls => Volatile.Read(ref _changeCalls);

    public ConcurrentQueue<string> Calls { get; } = new();

    public Task<IReadOnlyList<SoccerLeagueDto>> GetAvailableLeaguesAsync(
        int season,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _leagueCalls);
        Calls.Enqueue($"leagues:{season}");
        return LeaguesHandler(season, cancellationToken);
    }

    public Task<IReadOnlyList<SoccerTeamDto>> GetAvailableTeamsAsync(
        string leagueShortcut,
        int season,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _teamCalls);
        Calls.Enqueue($"teams:{leagueShortcut}:{season}");
        return TeamsHandler(leagueShortcut, season, cancellationToken);
    }

    public Task<IReadOnlyList<SoccerMatchDto>> GetMatchesAsync(
        string leagueShortcut,
        int season,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _seasonCalls);
        Calls.Enqueue($"matches:{leagueShortcut}:{season}");
        return MatchesHandler(leagueShortcut, season, cancellationToken);
    }

    public Task<IReadOnlyList<SoccerMatchDto>> GetMatchesAsync(
        string leagueShortcut,
        int season,
        int groupOrderId,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _groupCalls);
        Calls.Enqueue($"group:{leagueShortcut}:{season}:{groupOrderId}");
        return GroupMatchesHandler(leagueShortcut, season, groupOrderId, cancellationToken);
    }

    public Task<string?> GetLastChangeAsync(
        string leagueShortcut,
        int season,
        int groupOrderId,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _changeCalls);
        Calls.Enqueue($"change:{leagueShortcut}:{season}:{groupOrderId}");
        return LastChangeHandler(leagueShortcut, season, groupOrderId, cancellationToken);
    }

    public Task<SoccerMatchDto?> GetMatchAsync(
        long matchId,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Game Center match details are not scripted in this test.");
}
