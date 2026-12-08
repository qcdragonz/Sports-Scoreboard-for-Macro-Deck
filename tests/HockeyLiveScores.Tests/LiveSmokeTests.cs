using HockeyLiveScores.Nhl;
using Xunit;

namespace HockeyLiveScores.Tests;

/// <summary>
/// Optional live smoke test. It is skipped by default and never runs as part of an ordinary build or
/// test run. Remove the Skip argument only when you explicitly want to contact the NHL API.
/// </summary>
public sealed class LiveSmokeTests
{
    [Fact(
        Skip = "Live NHL smoke test. Remove Skip and run explicitly; it is never part of the default test run.",
        DisplayName = "Live NHL endpoints are reachable (manual)")]
    [Trait("Category", "Live")]
    public async Task Endpoints_AreReachable()
    {
        using var httpClient = NhlApiClient.CreateHttpClient();
        var client = new NhlApiClient(httpClient);

        var schedule = await client.GetClubScheduleAsync("TOR", TestContext.Current.CancellationToken);
        var game = (schedule.Games ?? []).First(g => g.Id is not null);
        var landing = await client.GetGameLandingAsync(game.Id!.Value, TestContext.Current.CancellationToken);

        Assert.Equal(game.Id, landing.Id);
    }
}
