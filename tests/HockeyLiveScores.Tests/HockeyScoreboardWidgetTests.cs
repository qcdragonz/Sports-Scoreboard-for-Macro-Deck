using System.Text.Json;
using HockeyLiveScores.Nhl;
using HockeyLiveScores.Runtime;
using HockeyLiveScores.Sports;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Testing;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class HockeyScoreboardWidgetTests
{
    [Fact]
    public void ResponsiveLayout_SmallShowsOneGame_MediumThree_LargeAll()
    {
        var state = new UiState<SportsScoreboardSnapshot>(Snapshot());
        var surface = WidgetSurface();
        var host = UiTestHost.Render(HockeyScoreboardWidget.BuildRoot(state, string.Empty, surface), surface);

        host.SetBox(1, 1);
        Assert.NotEmpty(host.ByText("NHL"));
        Assert.NotEmpty(host.ByText("Live 2nd 10:00"));
        Assert.Empty(host.ByText("2nd Intermission"));
        Assert.Empty(host.ByText("Final (OT)"));

        host.SetBox(2.1, 1);
        Assert.NotEmpty(host.ByText("2nd Intermission"));
        Assert.Empty(host.ByText("Final (OT)"));

        host.SetBox(4.1, 1);
        Assert.NotEmpty(host.ByText("Final (OT)"));
        Assert.NotEmpty(host.ByText("Final (SO)"));
    }

    [Fact]
    public void TeamFilter_ShowsOnlyGamesForThatTeam()
    {
        var state = new UiState<SportsScoreboardSnapshot>(Snapshot());
        var surface = WidgetSurface();
        var host = UiTestHost.Render(HockeyScoreboardWidget.BuildRoot(state, "MTL", surface), surface);

        host.SetBox(4.1, 1);

        Assert.NotEmpty(host.ByText("MTL"));
        Assert.NotEmpty(host.ByText("Live 2nd 10:00"));
        Assert.NotEmpty(host.ByText("Final (SO)"));
        Assert.Empty(host.ByText("Final (OT)"));
        Assert.Empty(host.ByText("Unknown"));
    }

    [Fact]
    public void EmptyAndUnavailableStates_UseReadableMessages()
    {
        var surface = WidgetSurface();
        var emptyState = new UiState<SportsScoreboardSnapshot>(new SportsScoreboardSnapshot
        {
            Date = new DateOnly(2026, 12, 6),
            Status = SportsDataStatus.Ok,
        });
        var empty = UiTestHost.Render(
            HockeyScoreboardWidget.BuildRoot(emptyState, string.Empty, surface),
            surface);
        empty.SetBox(2.1, 1);
        Assert.Contains("Widget.NoGames", empty.Describe(), StringComparison.Ordinal);

        var unavailableState = new UiState<SportsScoreboardSnapshot>(new SportsScoreboardSnapshot
        {
            Date = new DateOnly(2026, 12, 6),
            Status = SportsDataStatus.Unavailable,
            ErrorMessage = "offline",
        });
        var unavailable = UiTestHost.Render(
            HockeyScoreboardWidget.BuildRoot(unavailableState, string.Empty, surface),
            surface);
        unavailable.SetBox(2.1, 1);
        Assert.Contains("Widget.Unavailable", unavailable.Describe(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReactiveUpdate_ReplacesTheVisibleRows()
    {
        var state = new UiState<SportsScoreboardSnapshot>(Snapshot());
        var surface = WidgetSurface();
        var host = UiTestHost.Render(HockeyScoreboardWidget.BuildRoot(state, string.Empty, surface), surface);
        host.SetBox(2.1, 1);

        state.Value = new SportsScoreboardSnapshot
        {
            Date = new DateOnly(2026, 12, 6),
            Status = SportsDataStatus.Ok,
            Games =
            [
                new SportGame
                {
                    SportId = SportsIds.Nhl,
                    GameKey = "99",
                    AwayAbbreviation = "BOS",
                    HomeAbbreviation = "NYR",
                    AwayScore = 4,
                    HomeScore = 2,
                    StatusLine = "Final",
                    IsFinal = true,
                    SortRank = 2,
                },
            ],
        };

        await host.SettleAsync();

        Assert.NotEmpty(host.ByText("Final"));
        Assert.Empty(host.ByText("Live 2nd 10:00"));
    }

    [Fact]
    public async Task SamplePreview_RendersWithoutAcquiringTheNetworkService()
    {
        var api = new ScriptedNhlApiClient();
        var time = new ManualTimeProvider(new DateTimeOffset(2026, 12, 6, 20, 0, 0, TimeSpan.Zero));
        var service = new HockeyScoreboardService(
            api,
            time,
            TimeZoneInfo.Utc,
            System.Globalization.CultureInfo.InvariantCulture,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<HockeyScoreboardService>.Instance);
        var widget = new HockeyScoreboardWidget(service);
        var surface = new UiSurface
        {
            Kind = UiSurfaceKinds.Preview,
            SessionMode = UiSessionModes.Shared,
            Attributes = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
            {
                [UiWidgetSurfaceAttributes.WidgetType] = JsonSerializer.SerializeToElement(
                    "com.example.hockey-live-scores::scoreboard"),
                [UiWidgetSurfaceAttributes.Sample] = JsonSerializer.SerializeToElement(true),
            },
        };

        var session = await widget.CreateSessionAsync(
            new UiSessionRequest { Surface = surface, UiModelVersion = 1 },
            TestContext.Current.CancellationToken);

        Assert.NotNull(session);
        Assert.Equal(0, api.CallCount);
        await session!.DisposeAsync();
        await service.StopAsync();
    }

    [Fact]
    public void Configuration_OffersAllTeamsAndTheCurrentChoice()
    {
        var data = JsonSerializer.SerializeToElement(new { team = "MTL" });
        var root = HockeyScoreboardWidget.BuildConfiguration(data);
        var surface = new UiSurface
        {
            Kind = UiSurfaceKinds.Config,
            SessionMode = UiSessionModes.Exclusive,
        };
        var host = UiTestHost.Render(root, surface);

        Assert.NotEmpty(host.ByType("choice"));
        Assert.NotEmpty(host.ByType("widget-properties"));
        Assert.Equal("MTL", HockeyScoreboardWidget.ReadTeam(data));
        Assert.Equal(string.Empty, HockeyScoreboardWidget.ReadTeam(
            JsonSerializer.SerializeToElement(new { team = "ZZZ" })));
    }

    private static SportsScoreboardSnapshot Snapshot() => new()
    {
        Date = new DateOnly(2026, 12, 6),
        Status = SportsDataStatus.Ok,
        Games =
        [
            new SportGame
            {
                SportId = SportsIds.Nhl,
                GameKey = "1",
                AwayAbbreviation = "OTT",
                HomeAbbreviation = "MTL",
                AwayScore = 2,
                HomeScore = 1,
                StatusLine = "Live 2nd 10:00",
                IsLive = true,
                SortRank = 0,
            },
            new SportGame
            {
                SportId = SportsIds.Nhl,
                GameKey = "2",
                AwayAbbreviation = "BOS",
                HomeAbbreviation = "NYR",
                AwayScore = 1,
                HomeScore = 1,
                StatusLine = "2nd Intermission",
                StatusText = "2nd Intermission",
                Period = "2nd",
                IsLive = true,
                SortRank = 0,
            },
            new SportGame
            {
                SportId = SportsIds.Nhl,
                GameKey = "3",
                AwayAbbreviation = "SEA",
                HomeAbbreviation = "VGK",
                StatusLine = "Scheduled · 7:30 PM",
                IsScheduled = true,
                SortRank = 1,
            },
            new SportGame
            {
                SportId = SportsIds.Nhl,
                GameKey = "4",
                AwayAbbreviation = "CBJ",
                HomeAbbreviation = "CAR",
                AwayScore = 1,
                HomeScore = 4,
                StatusLine = "Final (OT)",
                IsFinal = true,
                SortRank = 2,
            },
            new SportGame
            {
                SportId = SportsIds.Nhl,
                GameKey = "5",
                AwayAbbreviation = "TOR",
                HomeAbbreviation = "MTL",
                AwayScore = 3,
                HomeScore = 2,
                StatusLine = "Final (SO)",
                IsFinal = true,
                SortRank = 2,
            },
            new SportGame
            {
                SportId = SportsIds.Nhl,
                GameKey = "6",
                AwayAbbreviation = "WSH",
                HomeAbbreviation = "PIT",
                StatusLine = "Unknown",
                SortRank = 3,
            },
        ],
    };

    private static UiSurface WidgetSurface() => new()
    {
        Kind = UiSurfaceKinds.Widget,
        SessionMode = UiSessionModes.Shared,
        Attributes = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
        {
            [UiWidgetSurfaceAttributes.CornerRadius] = JsonSerializer.SerializeToElement(22),
        },
    };
}
