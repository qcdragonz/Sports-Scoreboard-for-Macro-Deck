using HockeyLiveScores.Nhl;
using HockeyLiveScores.Runtime;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class HostUserAgentHandlerTests
{
    [Fact]
    public async Task EveryRequestUsesTheHostUserAgent()
    {
        var host = new StubHostHttp { UserAgent = "MacroDeck/3.0" };
        var stub = new StubHttpMessageHandler((_, _) => StubHttpMessageHandler.JsonResponse("""{"id":2026020471}"""));

        using var httpClient = NhlApiClient.CreateHttpClient(new HostUserAgentHandler(host, stub));
        var client = new NhlApiClient(httpClient);

        host.UserAgent = "MacroDeck/3.0";
        await client.GetGameLandingAsync(2026020471, TestContext.Current.CancellationToken);
        Assert.Equal("MacroDeck/3.0", stub.LastUserAgent);

        // The host can change its agent while the plugin runs; the handler must read it per request.
        host.UserAgent = "MacroDeck/3.1";
        await client.GetGameLandingAsync(2026020471, TestContext.Current.CancellationToken);
        Assert.Equal("MacroDeck/3.1", stub.LastUserAgent);
    }

    [Fact]
    public async Task BlankHostUserAgent_DoesNotAddAnEmptyHeader()
    {
        var host = new StubHostHttp { UserAgent = " " };
        var stub = new StubHttpMessageHandler((_, _) => StubHttpMessageHandler.JsonResponse("""{"id":2026020471}"""));

        using var httpClient = NhlApiClient.CreateHttpClient(new HostUserAgentHandler(host, stub));
        var client = new NhlApiClient(httpClient);

        await client.GetGameLandingAsync(2026020471, TestContext.Current.CancellationToken);

        Assert.Equal(string.Empty, stub.LastUserAgent);
    }

    [Fact]
    public void Constructor_RejectsNullHostContext()
    {
        Assert.Throws<ArgumentNullException>(() => new HostUserAgentHandler(null!));
    }
}
