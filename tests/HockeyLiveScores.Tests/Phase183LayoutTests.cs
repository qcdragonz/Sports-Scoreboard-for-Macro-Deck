using System.Text.Json;
using HockeyLiveScores.Runtime;
using HockeyLiveScores.Sports;
using MacroDeck.Ui.Model.Nodes;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Testing;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class Phase183LayoutTests
{
    private static readonly UiSurface Surface = new()
    {
        Kind = UiSurfaceKinds.Dialog,
        SessionMode = UiSessionModes.Exclusive,
        Attributes = new Dictionary<string, JsonElement>(StringComparer.Ordinal),
    };

    [Theory]
    [InlineData(3.25, 7.03)]
    [InlineData(6.67, 10.67)]
    [InlineData(10.67, 6.67)]
    [InlineData(12.0, 7.5)]
    [InlineData(16.0, 9.0)]
    public void GameCenter_ThreeDigitHeaderAndBadgeScoresStayInsideTheirContainers(double width, double height)
    {
        var provider = new LayoutProvider();
        var registry = new SportsRegistry([provider]);
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default with { SportId = SportsIds.Nba });
        using var controller = new GameCenterController(registry, configuration);
        provider.StateForGame("g1").Value = Detail();
        controller.Select("g1", "SAC", "DEN");

        var host = UiTestHost.Render(HockeyGameCenterView.Build(controller, "narrow", "Dec 6, 2026"), Surface);
        host.SetBox(width, height);

        var texts = host.ByType("ui.text")
            .Select(node => node.Text("text"))
            .Where(text => text is not null)
            .ToList();
        foreach (var score in new[] { "9–99", "100–103", "105–121", "128–148", "148", "121" })
        {
            Assert.Contains(score, texts);
        }

        // Header scores live in the last 3 cells of a 12-column grid; the badge gets 3 cells, the
        // name gets 6 and ellipsizes, while the score cell is computed from the header's actual width.
        foreach (var score in new[] { "148", "121" })
        {
            var headers = host.ByType("ui.text")
                .Where(node => string.Equals(node.Text("text"), score, StringComparison.Ordinal))
                .ToList();
            Assert.NotEmpty(headers);
            Assert.All(headers, node =>
            {
                Assert.False(node.HasProperty("mainSize"));
                var cellId = node.Id[..node.Id.LastIndexOf('.')];
                var cell = host.FindById(cellId);
                Assert.NotNull(cell);
                Assert.Equal(3, cell!.Number("columnSpan"));
                var gridId = cellId[..cellId.LastIndexOf('.')];
                var grid = host.FindById(gridId);
                Assert.NotNull(grid);
                Assert.Equal(12, grid!.Number("columns"));
            });
        }

        // Every score-after badge is a .scb stack with explicit width: 24% of the compact row or
        // 22% of the tablet details column.
        var badges = host.ByType("ui.stack")
            .Where(node => node.Id.EndsWith(".scb", StringComparison.Ordinal))
            .ToList();
        Assert.NotEmpty(badges);
        Assert.All(badges, badge =>
        {
            var main = badge.Property("mainSize");
            Assert.NotNull(main);
            var value = main!.Value;
            var width = value.TryGetProperty("basis", out var basis)
                ? basis.GetDouble()
                : value.GetProperty("ofParent").GetDouble();
            Assert.Equal(0.18, width, 2);
        });
        foreach (var badge in badges)
        {
            var text = badge.Children.FirstOrDefault(child => child.Type == "ui.text");
            Assert.NotNull(text);
            Assert.False(string.IsNullOrWhiteSpace(text!.Text("text")));
        }

        var wide = UiTestHost.Render(HockeyGameCenterView.Build(controller, "wide", "Dec 6, 2026"), Surface);
        wide.SetBox(16, 9);
        var wideTexts = wide.ByType("ui.text").Select(node => node.Text("text")).ToList();
        Assert.Contains("148", wideTexts);
        Assert.Contains("121", wideTexts);
    }

    [Fact]
    public void Typography_IsModestlyReducedWithoutDemotingScoresOrBadges()
    {
        var provider = new LayoutProvider
        {
            SportsState = new UiState<SportsScoreboardSnapshot>(Snapshot(includeScheduled: false)),
        };
        var registry = new SportsRegistry([provider]);
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default with { SportId = SportsIds.Nba });
        using var controller = new GameCenterController(registry, configuration);
        provider.StateForGame("g1").Value = Detail();
        controller.Select("g1", "SAC", "DEN");

        var gameCenter = UiTestHost.Render(
            HockeyGameCenterView.Build(controller, "narrow", "Dec 6, 2026"),
            Surface);
        gameCenter.SetBox(16, 10);
        var gameCenterTexts = gameCenter.ByType("ui.text").ToList();

        AssertTextSize(gameCenter, "gc-narrow.h.hh.t", 0.056);
        AssertTextSize(gameCenter, "gc-narrow.mh.hs.name-cell.hm", 0.0395);
        AssertTextSize(gameCenter, "gc-narrow.mh.hs.score-cell.hsc", 0.06);
        Assert.Contains(gameCenterTexts, node => TextSize(node) is { } size && Math.Abs(size - 0.028) < 0.0001);
        Assert.Contains(gameCenterTexts, node => TextSize(node) is { } size && Math.Abs(size - 0.032) < 0.0001);

        var sportsCenter = UiTestHost.Render(
            HockeySportsCenterView.Build(registry, configuration, Surface),
            Surface);
        sportsCenter.SetBox(16, 10);
        var sportsTexts = sportsCenter.ByType("ui.text").ToList();

        AssertTextSize(sportsCenter, "sports-center.sports-center-narrow.header.heading.title", 0.056);
        Assert.Contains(sportsTexts, node => node.Id.EndsWith("-name", StringComparison.Ordinal)
            && TextSize(node) is { } nameSize && Math.Abs(nameSize - 0.0395) < 0.0001);
        Assert.Contains(sportsTexts, node => node.Id.EndsWith("-bt", StringComparison.Ordinal)
            && TextSize(node) is { } badgeSize && Math.Abs(badgeSize - 0.028) < 0.0001);
        Assert.Contains(sportsTexts, node => node.Id.EndsWith("-score", StringComparison.Ordinal)
            && TextSize(node) is { } scoreSize && Math.Abs(scoreSize - 0.06) < 0.0001);
        Assert.Contains(sportsTexts, node => node.Id.EndsWith(".status", StringComparison.Ordinal)
            && TextSize(node) is { } statusSize && Math.Abs(statusSize - 0.034) < 0.0001);
    }

    [Fact]
    public void GameCenter_TwoColumnStatsConstrainCellsAndSingleColumnKeepsNaturalWidth()
    {
        var provider = new LayoutProvider();
        var registry = new SportsRegistry([provider]);
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default with { SportId = SportsIds.Nba });
        using var controller = new GameCenterController(registry, configuration);
        provider.StateForGame("g1").Value = Detail();
        controller.Select("g1", "SAC", "DEN");

        var wide = UiTestHost.Render(HockeyGameCenterView.Build(controller, "narrow", "Dec 6, 2026"), Surface);
        wide.SetBox(10, 6.7);
        Assert.Contains("stl-two", wide.Describe(), StringComparison.Ordinal);
        var wideNodes = Flatten(wide.Tree.Root);
        var twoColumnRows = wideNodes
            .Where(node => node.Id.Contains(".stl-two.", StringComparison.Ordinal)
                && node.Id.EndsWith(".sn0", StringComparison.Ordinal))
            .ToList();
        Assert.NotEmpty(twoColumnRows);
        Assert.All(twoColumnRows, node =>
        {
            Assert.True(node.Properties.TryGetValue("fill", out var fill));
            Assert.True(fill.GetBoolean());
            Assert.False(node.Properties.ContainsKey("mainSize"));
        });
        var twoColumnText = wideNodes.First(node =>
            node.Id.Contains(".stl-two.", StringComparison.Ordinal)
            && node.Id.EndsWith(".sn0.sln", StringComparison.Ordinal));
        Assert.True(twoColumnText.Properties["wrap"].GetBoolean());

        var narrow = UiTestHost.Render(HockeyGameCenterView.Build(controller, "narrow", "Dec 6, 2026"), Surface);
        narrow.SetBox(3.25, 7.03);
        var narrowNodes = Flatten(narrow.Tree.Root);
        var singleColumnRows = narrowNodes
            .Where(node => node.Id.Contains(".stl.", StringComparison.Ordinal)
                && node.Id.EndsWith(".sn0", StringComparison.Ordinal))
            .ToList();
        Assert.NotEmpty(singleColumnRows);
        Assert.All(singleColumnRows, node =>
        {
            Assert.False(node.Properties.ContainsKey("mainSize"));
            if (node.Properties.TryGetValue("fill", out var fill))
            {
                Assert.False(fill.GetBoolean());
            }
        });
    }

    [Fact]
    public async Task SportsCenter_EmptyMessageTracksFiltersAndProviderRefresh()
    {
        var games = new UiState<SportsScoreboardSnapshot>(Snapshot(includeScheduled: false));
        var registry = new SportsRegistry([new LayoutProvider { SportsState = games }]);
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default with
            {
                ShowLive = false,
                ShowScheduled = true,
                ShowFinal = false,
            });
        var host = UiTestHost.Render(
            HockeySportsCenterView.Build(registry, configuration, Surface),
            Surface);
        host.SetBox(8, 6);

        // Scheduled only, but no scheduled game exists.
        Assert.Contains("Widget.NoMatchingGames", host.Describe(), StringComparison.Ordinal);
        Assert.DoesNotContain("Widget.NoStates", host.Describe(), StringComparison.Ordinal);

        // No state filters selected.
        configuration.Value = configuration.Value with
        {
            ShowLive = false,
            ShowScheduled = false,
            ShowFinal = false,
        };
        await host.SettleAsync();
        Assert.Contains("Widget.NoStates", host.Describe(), StringComparison.Ordinal);
        Assert.DoesNotContain("Widget.NoMatchingGames", host.Describe(), StringComparison.Ordinal);

        // Live only: the live game is visible and the empty message disappears.
        configuration.Value = configuration.Value with
        {
            ShowLive = true,
            ShowScheduled = false,
            ShowFinal = false,
        };
        await host.SettleAsync();
        Assert.Contains("Live Q4 4:58", host.Describe(), StringComparison.Ordinal);
        Assert.DoesNotContain("Widget.NoStates", host.Describe(), StringComparison.Ordinal);
        Assert.DoesNotContain("Widget.NoMatchingGames", host.Describe(), StringComparison.Ordinal);

        // Scheduled only again, then the provider adds a scheduled game.
        configuration.Value = configuration.Value with
        {
            ShowLive = false,
            ShowScheduled = true,
            ShowFinal = false,
        };
        await host.SettleAsync();
        Assert.Contains("Widget.NoMatchingGames", host.Describe(), StringComparison.Ordinal);

        games.Value = Snapshot(includeScheduled: true);
        await host.SettleAsync();
        Assert.Contains("7:30 PM", host.Describe(), StringComparison.Ordinal);
        Assert.DoesNotContain("Widget.NoMatchingGames", host.Describe(), StringComparison.Ordinal);

        // Final only: the final game is visible and no stale empty message remains.
        configuration.Value = configuration.Value with
        {
            ShowLive = false,
            ShowScheduled = false,
            ShowFinal = true,
        };
        await host.SettleAsync();
        Assert.Contains("Final", host.Describe(), StringComparison.Ordinal);
        Assert.DoesNotContain("Widget.NoStates", host.Describe(), StringComparison.Ordinal);
    }

    [Fact]
    public void SportsCenter_ScoreRowKeepsNamesFlexibleAndScoresIntrinsic()
    {
        var games = new UiState<SportsScoreboardSnapshot>(new SportsScoreboardSnapshot
        {
            SportId = SportsIds.Nba,
            Date = new DateOnly(2026, 12, 6),
            Status = SportsDataStatus.Ok,
            Games =
            [
                Game("1", "SAC", "DEN", 9, 148, "Final", isFinal: true),
                Game("2", "PHX", "HOU", 100, 105, "Final", isFinal: true),
                Game("3", "MIA", "BOS", 99, 120, "Final", isFinal: true),
            ],
        });
        var registry = new SportsRegistry([new LayoutProvider { SportsState = games }]);
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default with { SportId = SportsIds.Nba });
        var host = UiTestHost.Render(
            HockeySportsCenterView.Build(registry, configuration, Surface),
            Surface);
        host.SetBox(8, 6);

        foreach (var score in new[] { "9", "99", "100", "105", "120", "148" })
        {
            var nodes = host.ByType("ui.text")
                .Where(node => string.Equals(node.Text("text"), score, StringComparison.Ordinal))
                .ToList();
            Assert.NotEmpty(nodes);
            Assert.All(nodes, node =>
            {
                Assert.False(node.HasProperty("mainSize"));
                var cellId = node.Id[..node.Id.LastIndexOf('.')];
                var cell = host.FindById(cellId);
                Assert.NotNull(cell);
                Assert.Equal(3, cell!.Number("columnSpan"));
                var gridId = cellId[..cellId.LastIndexOf('.')];
                var grid = host.FindById(gridId);
                Assert.NotNull(grid);
                Assert.Equal(12, grid!.Number("columns"));
            });
        }

        var names = host.ByType("ui.text")
            .Where(node => node.Id.EndsWith("-name", StringComparison.Ordinal))
            .ToList();
        Assert.NotEmpty(names);
        Assert.All(names, node =>
        {
            Assert.NotEqual(true, node.Flag("fill"));
            Assert.Equal(1, node.Number("maxLines"));
            Assert.False(node.Flag("wrap"));
            var cellId = node.Id[..node.Id.LastIndexOf('.')];
            var cell = host.FindById(cellId);
            Assert.NotNull(cell);
            Assert.Equal(6, cell!.Number("columnSpan"));
        });
    }

    private static double? TextSize(UiTestNode node)
    {
        var value = node.Property("size");
        if (!value.HasValue)
        {
            return null;
        }

        var element = value.Value;
        if (element.ValueKind == JsonValueKind.Number)
        {
            return element.GetDouble();
        }

        if (element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty("basis", out var basis))
        {
            return basis.GetDouble();
        }

        return null;
    }

    private static void AssertTextSize(UiTestHost host, string id, double expected)
    {
        var node = host.ById(id);
        var size = TextSize(node);
        Assert.True(size.HasValue, $"Node '{id}' has no usable size.");
        Assert.Equal(expected, size.Value, 4);
    }

    private static List<UiNode> Flatten(UiNode root)
    {
        var nodes = new List<UiNode>();
        void Walk(UiNode node)
        {
            nodes.Add(node);
            foreach (var child in node.Children)
            {
                Walk(child);
            }

            if (node.Fallback is { } fallback)
            {
                Walk(fallback);
            }
        }

        Walk(root);
        return nodes;
    }

    private static GameCenterSnapshot Detail() => new()
    {
        GameKey = "g1",
        SportId = SportsIds.Nba,
        Status = GameCenterStatus.Ok,
        AwayName = "Sacramento Kings",
        HomeName = "Denver Nuggets",
        AwayAbbreviation = "SAC",
        HomeAbbreviation = "DEN",
        AwayScore = 148,
        HomeScore = 121,
        StatusLine = "Final",
        IsFinal = true,
        Events =
        [
            Event("e1", 1, "9–99"),
            Event("e2", 2, "100–103"),
            Event("e3", 3, "105–121"),
            Event("e4", 4, "128–148"),
        ],
        Stats =
        [
            Stat("n0", "Team: 148 PTS · 42 REB · 31 AST · 10 STL · 1 BLK"),
            Stat("n1", "Alperen Sengun (HOU): 37 MIN · 35 PTS · 12 REB · 8 AST · 1 STL · 0 BLK"),
            Stat("n2", "Collin Gillespie (PHX): 32 MIN · 12 PTS · 6 REB · 8 AST · 2 STL · 0 BLK"),
            Stat("n3", "Khaman Maluach (PHX): 25 MIN · 10 PTS · 7 REB · 2 AST · 1 STL · 0 BLK"),
        ],
        Notes = ["No licensed player or team artwork is used."],
        Attribution = "NBA data via ESPN (undocumented, unsupported)",
    };

    private static GameCenterEvent Event(string id, int order, string scoreAfter) => new()
    {
        EventId = id,
        Order = order,
        Team = "SAC",
        Player = "A Player With A Deliberately Long Name",
        PrimaryAssist = "An Assisting Player With A Long Name",
        Period = "4th Quarter",
        Clock = "4:58",
        ScoreAfter = scoreAfter,
        EventType = "3-pointer",
        IsScoring = true,
        Description = "A long play description that should wrap inside the card without pushing the score badge off the edge.",
        Details = [new GameCenterDetail("Points", "3")],
    };

    private static GameCenterStat Stat(string key, string line) => new()
    {
        Key = key,
        Line = line,
    };

    private static SportsScoreboardSnapshot Snapshot(bool includeScheduled) => new()
    {
        SportId = SportsIds.Nba,
        Date = new DateOnly(2026, 12, 6),
        Status = SportsDataStatus.Ok,
        Games =
        [
            Game("live", "SAC", "DEN", 102, 86, "Live Q4 4:58", isLive: true),
            Game("final", "PHX", "HOU", 110, 121, "Final", isFinal: true),
            .. (includeScheduled
                ? new[]
                {
                    new SportGame
                    {
                        GameKey = "scheduled",
                        SportId = SportsIds.Nba,
                        AwayAbbreviation = "NYK",
                        HomeAbbreviation = "MIA",
                        StatusLine = "7:30 PM",
                        IsScheduled = true,
                        StartTime = "7:30 PM",
                    },
                }
                : []),
        ],
    };

    private static SportGame Game(
        string id,
        string away,
        string home,
        int awayScore,
        int homeScore,
        string status,
        bool isLive = false,
        bool isFinal = false) => new()
    {
        GameKey = id,
        SportId = SportsIds.Nba,
        AwayAbbreviation = away,
        HomeAbbreviation = home,
        AwayScore = awayScore,
        HomeScore = homeScore,
        StatusLine = status,
        IsLive = isLive,
        IsFinal = isFinal,
        IsScheduled = !isLive && !isFinal,
    };

    private sealed class LayoutProvider : ISportsScoreboardService, IGameCenterProvider
    {
        private readonly Dictionary<string, UiState<GameCenterSnapshot>> _states = new(StringComparer.Ordinal);

        public string SportId => SportsIds.Nba;

        public string DisplayName => "NBA";

        public IReadOnlyList<SportTeam> Teams => [];

        public UiState<SportsScoreboardSnapshot> SportsState { get; set; } =
            new(new SportsScoreboardSnapshot { SportId = SportsIds.Nba });

        public Task StartAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task StopAsync() => Task.CompletedTask;

        public IDisposable Acquire() => new NoopLease();

        public UiState<GameCenterSnapshot> StateForGame(string gameKey)
        {
            if (!_states.TryGetValue(gameKey, out var state))
            {
                state = new UiState<GameCenterSnapshot>(new GameCenterSnapshot
                {
                    GameKey = gameKey,
                    SportId = SportsIds.Nba,
                    Status = GameCenterStatus.Loading,
                });
                _states[gameKey] = state;
            }

            return state;
        }

        public IDisposable AcquireGame(string gameKey) => new NoopLease();

        private sealed class NoopLease : IDisposable
        {
            public void Dispose()
            {
            }
        }
    }
}
