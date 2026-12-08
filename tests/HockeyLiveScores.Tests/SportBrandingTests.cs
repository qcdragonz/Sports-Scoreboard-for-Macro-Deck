using HockeyLiveScores.Runtime;
using HockeyLiveScores.Sports;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Testing;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class SportBrandingTests
{
    private static readonly string[] Sports =
    [
        SportsIds.Nhl,
        SportsIds.Nba,
        SportsIds.Mlb,
        SportsIds.Soccer,
    ];

    [Fact]
    public void EmbeddedSportIcons_ArePresentAndArePng()
    {
        var assembly = typeof(SportArtwork).Assembly;
        foreach (var sport in Sports.Append("multisport"))
        {
            var name = $"HockeyLiveScores.Assets.SportIcons.{sport}.png";
            using var stream = assembly.GetManifestResourceStream(name);
            Assert.NotNull(stream);
            Assert.True(stream!.Length > 0, $"{name} must not be empty.");

            var signature = new byte[8];
            Assert.Equal(8, stream.Read(signature, 0, signature.Length));
            Assert.Equal(
                new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A },
                signature);
        }
    }

    [Fact]
    public async Task Registration_RegistersOnePngForEachSport()
    {
        var registry = new StubUiResourceRegistry();
        var artwork = await SportArtwork.RegisterAsync(
            registry,
            TestContext.Current.CancellationToken);

        Assert.Empty(artwork.Errors);
        Assert.Equal(5, registry.Resources.Count);

        foreach (var sport in Sports)
        {
            var resource = artwork.For(sport);
            Assert.NotNull(resource);
            Assert.Equal("image/png", resource!.MediaType);
            Assert.True(resource.ByteLength > 0);
            Assert.True(registry.Resources.ContainsKey(SportArtwork.ResourceName(sport)));
        }

        Assert.NotNull(artwork.For("multisport"));
        Assert.True(registry.Resources.ContainsKey(SportArtwork.ResourceName("multisport")));
    }

    [Fact]
    public void MissingArtwork_KeepsTheTextOnlyHeader()
    {
        var host = Render(SportsIds.Nhl, SportArtwork.Empty, 2, 2);

        Assert.Empty(host.ByType("ui.image"));
        Assert.NotEmpty(host.ByText("NHL"));
    }

    [Fact]
    public async Task ArtworkAndTextIdentity_ArePresentForAllFourSports()
    {
        var artwork = await RegisteredArtworkAsync();

        foreach (var sport in Sports)
        {
            var host = Render(sport, artwork, 4, 3);
            Assert.NotEmpty(host.ByType("ui.image"));
            Assert.NotEmpty(host.ByText(SportLabel(sport)));
        }
    }

    [Fact]
    public async Task SourcePanel_ShowsTheVerifiedProviderAndDisclosureForEachSport()
    {
        var artwork = await RegisteredArtworkAsync();

        foreach (var sport in Sports)
        {
            var host = RenderPanel(sport, artwork, 4, 3);
            var source = SportSourceInfo.For(sport);
            Assert.Contains("Source.Title", host.Describe(), StringComparison.Ordinal);
            Assert.Contains(source.ProviderName, host.Describe(), StringComparison.Ordinal);
            Assert.Contains(source.Disclosure, host.Describe(), StringComparison.Ordinal);
            Assert.Contains(source.Endpoint, host.Describe(), StringComparison.Ordinal);
            Assert.Contains($"Endpoint: {source.Endpoint}", host.Describe(), StringComparison.Ordinal);
            Assert.Contains("Source.NoEndorsement", host.Describe(), StringComparison.Ordinal);
        }

        Assert.Contains(
            "Official NHL data source",
            SportSourceInfo.For(SportsIds.Nhl).Disclosure,
            StringComparison.Ordinal);
        Assert.Contains(
            "Official MLB data source",
            SportSourceInfo.For(SportsIds.Mlb).Disclosure,
            StringComparison.Ordinal);
        Assert.Contains(
            "Third-party ESPN data service",
            SportSourceInfo.For(SportsIds.Nba).Disclosure,
            StringComparison.Ordinal);
        Assert.Contains(
            "undocumented",
            SportSourceInfo.For(SportsIds.Nba).Disclosure,
            StringComparison.Ordinal);
        Assert.Contains(
            "not an official public developer API",
            SportSourceInfo.For(SportsIds.Nba).Disclosure,
            StringComparison.Ordinal);
    }

    [Fact]
    public void SoccerSourcePanel_IncludesRequiredOdbLAttributionAndArtworkCaveat()
    {
        var host = RenderPanel(SportsIds.Soccer, SportArtwork.Empty, 4, 3);

        Assert.Contains("OpenLigaDB", host.Describe(), StringComparison.Ordinal);
        Assert.Contains("ODbL 1.0", host.Describe(), StringComparison.Ordinal);
        Assert.Contains("artwork are not licensed under ODbL", host.Describe(), StringComparison.Ordinal);
        Assert.Contains("api.openligadb.de", host.Describe(), StringComparison.Ordinal);
    }

    [Fact]
    public void SoccerCompactSourcePanel_StillShowsTheRequiredAttribution()
    {
        var host = RenderPanel(SportsIds.Soccer, SportArtwork.Empty, 1, 1);

        Assert.Contains("OpenLigaDB", host.Describe(), StringComparison.Ordinal);
        Assert.Contains("ODbL 1.0", host.Describe(), StringComparison.Ordinal);
        Assert.Contains("OpenLigaDB data under ODbL 1.0", host.Describe(), StringComparison.Ordinal);
        Assert.Contains("Endpoint: https://api.openligadb.de/", host.Describe(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(SportsIds.Nhl)]
    [InlineData(SportsIds.Nba)]
    [InlineData(SportsIds.Mlb)]
    [InlineData(SportsIds.Soccer)]
    public void ProviderEndpoints_AreAbsoluteHttpsUris(string sportId)
    {
        var source = SportSourceInfo.For(sportId);
        Assert.True(
            Uri.TryCreate(source.Endpoint, UriKind.Absolute, out var uri),
            $"{source.Endpoint} is not an absolute URI.");
        Assert.Equal(Uri.UriSchemeHttps, uri!.Scheme);
        Assert.False(string.IsNullOrWhiteSpace(uri.Host));
    }

    [Fact]
    public void ProviderCatalog_MatchesTheProviderClients()
    {
        Assert.Equal("NHL Stats API", SportSourceInfo.For(SportsIds.Nhl).ProviderName);
        Assert.Contains("api-web.nhle.com", SportSourceInfo.For(SportsIds.Nhl).Endpoint);

        Assert.Equal("ESPN data services", SportSourceInfo.For(SportsIds.Nba).ProviderName);
        Assert.Contains("site.api.espn.com", SportSourceInfo.For(SportsIds.Nba).Endpoint);

        Assert.Equal("MLB Stats API", SportSourceInfo.For(SportsIds.Mlb).ProviderName);
        Assert.Contains("statsapi.mlb.com", SportSourceInfo.For(SportsIds.Mlb).Endpoint);

        Assert.Equal("OpenLigaDB", SportSourceInfo.For(SportsIds.Soccer).ProviderName);
        Assert.Contains("api.openligadb.de", SportSourceInfo.For(SportsIds.Soccer).Endpoint);
        Assert.Contains("www.openligadb.de", SportSourceInfo.For(SportsIds.Soccer).Attribution ?? string.Empty);
    }

    [Fact]
    public void StatusLine_UsesOnlyExistingSnapshotState()
    {
        var observed = new DateTimeOffset(2026, 12, 7, 19, 45, 0, TimeSpan.Zero);
        var live = Snapshot(SportsIds.Nhl) with
        {
            Status = SportsDataStatus.Ok,
            ObservedAtUtc = observed,
        };
        var status = SportSourceInfo.StatusLine(live);
        Assert.Contains("Live data", status, StringComparison.Ordinal);
        Assert.Contains("Last refresh", status, StringComparison.Ordinal);

        var stale = Snapshot(SportsIds.Nhl) with
        {
            Status = SportsDataStatus.Stale,
            ObservedAtUtc = null,
        };
        Assert.Equal("Cached data", SportSourceInfo.StatusLine(stale));
        Assert.DoesNotContain("Last refresh", SportSourceInfo.StatusLine(stale), StringComparison.Ordinal);

        var unavailable = Snapshot(SportsIds.Nhl) with
        {
            Status = SportsDataStatus.Unavailable,
            ObservedAtUtc = null,
        };
        Assert.Equal("Temporarily unavailable", SportSourceInfo.StatusLine(unavailable));

        var loading = Snapshot(SportsIds.Nhl) with
        {
            Status = SportsDataStatus.Loading,
            ObservedAtUtc = null,
        };
        Assert.Equal("Loading data", SportSourceInfo.StatusLine(loading));
    }

    [Fact]
    public async Task SourcePanel_CloseControlInvokesTheCloseAction()
    {
        var artwork = await RegisteredArtworkAsync();
        var closed = false;
        var surface = WidgetSurface();
        var host = UiTestHost.Render(
            SportSourceInfo.BuildPanel(
                () => Snapshot(SportsIds.Nhl),
                SportsIds.Nhl,
                artwork,
                () => closed = true,
                "test"),
            surface);
        host.SetBox(4, 3);

        Assert.Contains("Source.Title", host.Describe(), StringComparison.Ordinal);
        Assert.Contains("NHL Stats API", host.Describe(), StringComparison.Ordinal);
        var close = host.ByType("ui.button")
            .Single(node => node.Id.EndsWith(".sc", StringComparison.Ordinal));
        close.Raise("press");
        await host.SettleAsync();
        Assert.True(closed);
    }

    [Theory]
    [InlineData(1.0, 1.0)]
    [InlineData(2.0, 2.0)]
    [InlineData(4.0, 3.0)]
    public async Task Scoreboard_RendersEverySportAtEverySize(double width, double height)
    {
        var artwork = await RegisteredArtworkAsync();
        foreach (var sport in Sports)
        {
            foreach (var mode in new[]
            {
                HockeyScoreboardConfiguration.DisplayModeAuto,
                HockeyScoreboardConfiguration.DisplayModeCompact,
                HockeyScoreboardConfiguration.DisplayModeDetailed,
            })
            {
                var configuration = Configuration(sport, mode);
                var state = new UiState<SportsScoreboardSnapshot>(Snapshot(sport));
                var surface = WidgetSurface();
                var host = UiTestHost.Render(
                    HockeyScoreboardWidget.BuildRoot(state, configuration, surface, artwork),
                    surface);
                host.SetBox(width, height);
                Assert.NotEmpty(host.ByText(SportLabel(sport)));

                var panelHost = RenderPanel(sport, artwork, width, height);
                Assert.Contains("Source.Title", panelHost.Describe(), StringComparison.Ordinal);
                Assert.Contains(SportSourceInfo.For(sport).ProviderName, panelHost.Describe(), StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public async Task ActiveScoreboardConfigurations_RemainRenderable()
    {
        var artwork = await RegisteredArtworkAsync();

        var allTeams = Configuration(SportsIds.Nhl);
        var montreal = Configuration(SportsIds.Nhl) with
        {
            TeamScope = HockeyScoreboardConfiguration.TeamScopeSelected,
            Teams = ["MTL"],
        };
        var surface = WidgetSurface();

        foreach (var (configuration, width, height) in new[]
        {
            (allTeams, 4.0, 3.0),
            (montreal, 2.0, 2.0),
        })
        {
            var state = new UiState<SportsScoreboardSnapshot>(Snapshot(SportsIds.Nhl));
            var host = UiTestHost.Render(
                HockeyScoreboardWidget.BuildRoot(state, configuration, surface, artwork),
                surface);
            host.SetBox(width, height);
            Assert.NotEmpty(host.ByText("NHL"));
        }
    }

    [Fact]
    public void SourcePanel_HandlesLongTextAtASmallViewport()
    {
        var host = RenderPanel(SportsIds.Soccer, SportArtwork.Empty, 2, 1);

        Assert.Contains("OpenLigaDB", host.Describe(), StringComparison.Ordinal);
        Assert.Contains("ODbL", host.Describe(), StringComparison.Ordinal);
        Assert.Contains("www.openligadb.de", host.Describe(), StringComparison.Ordinal);
        Assert.All(
            host.ByType("ui.text").Where(node => node.Id.Contains("src", StringComparison.Ordinal)),
            node => Assert.True(
                node.Flag("wrap") == true || (node.Number("maxLines") ?? 0) > 0));
    }

    private static async Task<SportArtwork> RegisteredArtworkAsync()
    {
        var artwork = await SportArtwork.RegisterAsync(
            new StubUiResourceRegistry(),
            TestContext.Current.CancellationToken);
        Assert.Empty(artwork.Errors);
        return artwork;
    }

    private static UiTestHost Render(
        string sportId,
        SportArtwork artwork,
        double width,
        double height)
    {
        var configuration = Configuration(sportId);
        var state = new UiState<SportsScoreboardSnapshot>(Snapshot(sportId));
        var surface = WidgetSurface();
        var host = UiTestHost.Render(
            HockeyScoreboardWidget.BuildRoot(state, configuration, surface, artwork),
            surface);
        host.SetBox(width, height);
        return host;
    }

    private static UiTestHost RenderPanel(
        string sportId,
        SportArtwork artwork,
        double width,
        double height)
    {
        var surface = WidgetSurface();
        var host = UiTestHost.Render(
            SportSourceInfo.BuildPanel(
                () => Snapshot(sportId),
                sportId,
                artwork,
                () => { },
                "test"),
            surface);
        host.SetBox(width, height);
        return host;
    }

    private static HockeyScoreboardConfiguration Configuration(
        string sportId,
        string displayMode = HockeyScoreboardConfiguration.DisplayModeAuto) =>
        HockeyScoreboardConfiguration.Default with
        {
            SportId = sportId,
            DisplayMode = displayMode,
        };

    private static UiSurface WidgetSurface() => new()
    {
        Kind = UiSurfaceKinds.Widget,
        SessionMode = UiSessionModes.Shared,
        Attributes = new Dictionary<string, System.Text.Json.JsonElement>(StringComparer.Ordinal),
    };

    private static SportsScoreboardSnapshot Snapshot(string sportId) => new()
    {
        SportId = sportId,
        Date = new DateOnly(2026, 12, 7),
        Status = SportsDataStatus.Ok,
        ObservedAtUtc = new DateTimeOffset(2026, 12, 7, 19, 45, 0, TimeSpan.Zero),
        Games =
        [
            new SportGame
            {
                SportId = sportId,
                GameKey = "1",
                AwayAbbreviation = "AWY",
                HomeAbbreviation = "HME",
                AwayScore = 1,
                HomeScore = 2,
                StatusLine = "Live",
                IsLive = true,
                SortRank = 0,
            },
        ],
    };

    private static string SportLabel(string sportId) => sportId switch
    {
        SportsIds.Nba => "NBA",
        SportsIds.Mlb => "MLB",
        SportsIds.Soccer => "SOCCER",
        _ => "NHL",
    };
}
