using System.Net;
using System.Text.Json;
using HockeyLiveScores.Nhl;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class NhlApiClientTests
{
    [Fact]
    public async Task GetGameLandingAsync_UsesFixedAddressJsonAcceptAndNoUserAgent()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            StubHttpMessageHandler.JsonResponse(SyntheticNhlJson.FutureLanding));

        using var httpClient = NhlApiClient.CreateHttpClient(handler);
        var client = new NhlApiClient(httpClient);

        var landing = await client.GetGameLandingAsync(2026020471, TestContext.Current.CancellationToken);

        Assert.Equal(2026020471L, landing.Id);
        Assert.Equal("CAR", landing.HomeTeam?.Abbreviation);
        Assert.Equal(
            "https://api-web.nhle.com/v1/gamecenter/2026020471/landing",
            handler.LastRequestUri?.AbsoluteUri);
        Assert.Equal("application/json", handler.LastAcceptHeader);
        Assert.Equal(string.Empty, handler.LastUserAgent);
    }

    [Fact]
    public async Task GetClubScheduleAsync_NormalizesTeamAndUsesApprovedPath()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            StubHttpMessageHandler.JsonResponse(SyntheticNhlJson.Schedule));

        using var httpClient = NhlApiClient.CreateHttpClient(handler);
        var client = new NhlApiClient(httpClient);

        var schedule = await client.GetClubScheduleAsync("tor", TestContext.Current.CancellationToken);

        Assert.Single(schedule.Games ?? []);
        Assert.Equal("TOR", schedule.Games?[0].AwayTeam?.Abbreviation);
        Assert.Equal(
            "https://api-web.nhle.com/v1/club-schedule-season/TOR/now",
            handler.LastRequestUri?.AbsoluteUri);
    }

    [Fact]
    public async Task GetDailyScoresAsync_UsesExplicitDateAndDeserializesGames()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            StubHttpMessageHandler.JsonResponse(SyntheticNhlJson.DailyScores));

        using var httpClient = NhlApiClient.CreateHttpClient(handler);
        var client = new NhlApiClient(httpClient);

        var scores = await client.GetDailyScoresAsync(
            new DateOnly(2026, 12, 6),
            TestContext.Current.CancellationToken);

        Assert.Equal("2026-12-06", scores.CurrentDate);
        Assert.Equal(3, scores.Games?.Count);
        Assert.Equal(
            "https://api-web.nhle.com/v1/score/2026-12-06",
            handler.LastRequestUri?.AbsoluteUri);
        Assert.DoesNotContain("/score/now", handler.LastRequestUri?.AbsoluteUri, StringComparison.Ordinal);

        var live = Assert.Single(scores.Games!, game => game.Id == 2026020478);
        Assert.Equal("LIVE", live.GameState);
        Assert.Equal(600, live.Clock?.SecondsRemaining);
        Assert.Equal(2, live.AwayTeam?.Score);

        var final = Assert.Single(scores.Games!, game => game.Id == 2026020471);
        Assert.Equal("OT", final.GameOutcome?.LastPeriodType);
        Assert.Equal("MTL", scores.Games![0].HomeTeam?.Abbreviation);
    }

    [Fact]
    public async Task GetGameLandingAsync_DeserializesMissingFieldsAsNull()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            StubHttpMessageHandler.JsonResponse(SyntheticNhlJson.MissingFieldsLanding));

        using var httpClient = NhlApiClient.CreateHttpClient(handler);
        var client = new NhlApiClient(httpClient);

        var landing = await client.GetGameLandingAsync(2026020471, TestContext.Current.CancellationToken);

        Assert.Equal(2026020471L, landing.Id);
        Assert.Null(landing.StartTimeUtc);
        Assert.Null(landing.PeriodDescriptor);
        Assert.Null(landing.Clock);
        Assert.Null(landing.HomeTeam);
        Assert.Null(landing.AwayTeam);
    }

    [Fact]
    public async Task GetGameLandingAsync_ThrowsNhlApiExceptionForMalformedJson()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            StubHttpMessageHandler.JsonResponse(SyntheticNhlJson.MalformedJson));

        using var httpClient = NhlApiClient.CreateHttpClient(handler);
        var client = new NhlApiClient(httpClient);

        var exception = await Assert.ThrowsAsync<NhlApiException>(
            () => client.GetGameLandingAsync(2026020471, TestContext.Current.CancellationToken));

        Assert.IsType<JsonException>(exception.InnerException);
        Assert.Equal("gamecenter/2026020471/landing", exception.RequestPath);
        Assert.Null(exception.StatusCode);
    }

    [Fact]
    public async Task GetGameLandingAsync_ThrowsNhlApiExceptionForHttpError()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            StubHttpMessageHandler.EmptyResponse(HttpStatusCode.InternalServerError));

        using var httpClient = NhlApiClient.CreateHttpClient(handler);
        var client = new NhlApiClient(httpClient);

        var exception = await Assert.ThrowsAsync<NhlApiException>(
            () => client.GetGameLandingAsync(2026020471, TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.InternalServerError, exception.StatusCode);
        Assert.Equal("gamecenter/2026020471/landing", exception.RequestPath);
    }

    [Fact]
    public async Task GetGameLandingAsync_ThrowsWhenResponseExceedsLimit()
    {
        var oversized = new string('x', NhlApiClient.MaxResponseBytes + 1);
        var handler = new StubHttpMessageHandler((_, _) =>
            StubHttpMessageHandler.JsonResponse(oversized));

        using var httpClient = NhlApiClient.CreateHttpClient(handler);
        var client = new NhlApiClient(httpClient);

        var exception = await Assert.ThrowsAsync<NhlApiException>(
            () => client.GetGameLandingAsync(2026020471, TestContext.Current.CancellationToken));

        Assert.Contains("limit", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetGameLandingAsync_ThrowsForEmptyJsonDocument()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            StubHttpMessageHandler.JsonResponse("null"));

        using var httpClient = NhlApiClient.CreateHttpClient(handler);
        var client = new NhlApiClient(httpClient);

        await Assert.ThrowsAsync<NhlApiException>(() => client.GetGameLandingAsync(2026020471, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GetGameLandingAsync_RespectsCancellation()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            StubHttpMessageHandler.JsonResponse(SyntheticNhlJson.FutureLanding));

        using var httpClient = NhlApiClient.CreateHttpClient(handler);
        var client = new NhlApiClient(httpClient);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.GetGameLandingAsync(2026020471, cancellation.Token));
    }

    [Fact]
    public async Task GetGameLandingAsync_RejectsInvalidGameIdBeforeRequest()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            StubHttpMessageHandler.JsonResponse(SyntheticNhlJson.FutureLanding));

        using var httpClient = NhlApiClient.CreateHttpClient(handler);
        var client = new NhlApiClient(httpClient);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => client.GetGameLandingAsync(123, TestContext.Current.CancellationToken));
        Assert.Null(handler.LastRequestUri);
    }

    [Fact]
    public async Task GetClubScheduleAsync_RejectsInvalidTeamBeforeRequest()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            StubHttpMessageHandler.JsonResponse(SyntheticNhlJson.Schedule));

        using var httpClient = NhlApiClient.CreateHttpClient(handler);
        var client = new NhlApiClient(httpClient);

        await Assert.ThrowsAsync<ArgumentException>(
            () => client.GetClubScheduleAsync("ZZZ", TestContext.Current.CancellationToken));
        Assert.Null(handler.LastRequestUri);
    }

    [Fact]
    public async Task GetGameLandingAsync_CapturesRetryAfterFromRateLimitResponse()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
        {
            var response = StubHttpMessageHandler.EmptyResponse(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(
                TimeSpan.FromMinutes(2));
            return response;
        });

        using var httpClient = NhlApiClient.CreateHttpClient(handler);
        var client = new NhlApiClient(httpClient);

        var exception = await Assert.ThrowsAsync<NhlApiException>(
            () => client.GetGameLandingAsync(2026020471, TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.TooManyRequests, exception.StatusCode);
        Assert.Equal(TimeSpan.FromMinutes(2), exception.RetryAfter);
    }

    [Fact]
    public async Task GetGameLandingAsync_WithoutRetryAfterLeavesItNull()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            StubHttpMessageHandler.EmptyResponse(HttpStatusCode.InternalServerError));

        using var httpClient = NhlApiClient.CreateHttpClient(handler);
        var client = new NhlApiClient(httpClient);

        var exception = await Assert.ThrowsAsync<NhlApiException>(
            () => client.GetGameLandingAsync(2026020471, TestContext.Current.CancellationToken));

        Assert.Null(exception.RetryAfter);
    }

    [Fact]
    public void Constructor_RejectsDifferentBaseAddress()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            StubHttpMessageHandler.JsonResponse(SyntheticNhlJson.FutureLanding));

        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://example.test/"),
        };

        Assert.Throws<ArgumentException>(() => new NhlApiClient(httpClient));
    }
}
