using System.Globalization;
using System.Text.Json;
using HockeyLiveScores.Runtime;
using HockeyLiveScores.Sports;
using MacroDeck.Ui.Model.Nodes;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Testing;
using Xunit;

namespace HockeyLiveScores.Tests;

/// <summary>
/// Geometry checks derived from the Macro Deck renderer's own layout rules:
/// <c>basis = min(width, height)</c>, <c>mainSize = basis * length.basis</c>, and text leaves have
/// zero intrinsic main-axis width in a horizontal stack. These tests catch the failure mode where a
/// score has no allocated width and disappears, which tree-property assertions alone missed.
/// </summary>
public sealed class RendererGeometryTests
{
    private static readonly UiSurface Surface = new()
    {
        Kind = UiSurfaceKinds.Dialog,
        SessionMode = UiSessionModes.Exclusive,
        Attributes = new Dictionary<string, JsonElement>(StringComparer.Ordinal),
    };

    [Theory]
    [InlineData(390, 844)]
    [InlineData(800, 1280)]
    [InlineData(1280, 752)]
    [InlineData(1280, 800)]
    [InlineData(1440, 900)]
    [InlineData(1920, 1080)]
    public void GameCenterHeaderAndBadgeScoresHaveEnoughAllocatedWidth(double width, double height)
    {
        var controller = BuildController(out var provider);
        provider.StateForGame("g1").Value = Detail();
        controller.Select("g1", "SAC", "DEN");
        var host = UiTestHost.Render(HockeyGameCenterView.Build(controller, "narrow", "Dec 6, 2026"), Surface);
        host.SetBox(width / 120d, height / 120d);

        var basis = Math.Min(width, height);
        var nodes = Flatten(host.Tree.Root);

        var headerScores = nodes
            .Where(node => node.Type == "ui.text"
                && (node.Id.EndsWith(".asc", StringComparison.Ordinal)
                    || node.Id.EndsWith(".hsc", StringComparison.Ordinal)))
            .ToList();
        Assert.NotEmpty(headerScores);
        foreach (var score in headerScores)
        {
            var text = score.Properties["text"].GetString() ?? string.Empty;
            var grid = FindGrid(nodes, score);
            Assert.NotNull(grid);
            var columns = grid!.Properties["columns"].GetInt32();
            var gap = ResolveLength(grid.Properties["gap"], basis);
            var headerPadding = HeaderPaddingPx(width, height, basis);
            var gridWidth = Math.Max(0, width - 2 * headerPadding);
            var cellWidth = Math.Max(0, (gridWidth - (columns - 1) * gap) / columns);
            var scoreCell = FindParentNode(nodes, score);
            Assert.NotNull(scoreCell);
            var span = scoreCell!.Properties["columnSpan"].GetInt32();
            var allocated = span * cellWidth + (span - 1) * gap;
            Assert.True(allocated > 0, "Header score cell must have a real allocated width.");
            Assert.True(
                allocated >= EstimateTextWidth(score, basis),
                $"Header score '{text}' gets {allocated:0.0}px but needs about {EstimateTextWidth(score, basis):0.0}px.");
        }

        var badges = nodes
            .Where(node => node.Id.EndsWith(".scb", StringComparison.Ordinal))
            .ToList();
        Assert.NotEmpty(badges);
        foreach (var badge in badges)
        {
            var textNode = badge.Children.First(child => child.Type == "ui.text");
            var text = textNode.Properties["text"].GetString() ?? string.Empty;
            var allocated = ResolveMainSize(badge, basis);
            Assert.True(allocated > 0, "Score-after badge must have a real allocated width.");
            Assert.True(
                allocated >= EstimateTextWidth(textNode, basis),
                $"Badge '{text}' gets {allocated:0.0}px but needs about {EstimateTextWidth(textNode, basis):0.0}px.");
        }
    }

    [Fact]
    public void GameCenterHeaderGrid_FitsLongNamesAndAllScoreRangesAtEveryViewportAndPreset()
    {
        var viewports = new (double Width, double Height)[]
        {
            (390, 844),
            (800, 1280),
            (1280, 752),
            (1280, 800),
            (1440, 900),
            (1920, 1080),
        };
        var presets = new[]
        {
            HockeyScoreboardConfiguration.GameCenterPresetAuto,
            HockeyScoreboardConfiguration.GameCenterPresetCompact,
            HockeyScoreboardConfiguration.GameCenterPresetComfortable,
        };
        var cases = new (string Away, string Home, int AwayScore, int HomeScore)[]
        {
            ("Montreal Canadiens", "Ottawa Senators", 5, 9),
            ("Phoenix Suns", "Houston Rockets", 12, 99),
            ("Montreal Canadiens", "Ottawa Senators", 100, 121),
            ("Phoenix Suns", "Houston Rockets", 128, 148),
        };

        foreach (var (width, height) in viewports)
        {
            var basis = Math.Min(width, height);
            foreach (var preset in presets)
            {
                foreach (var (away, home, awayScore, homeScore) in cases)
                {
                    var provider = new GeometryProvider();
                    var registry = new SportsRegistry([provider]);
                    var configuration = new UiState<HockeyScoreboardConfiguration>(
                        HockeyScoreboardConfiguration.Default with { SportId = SportsIds.Nba });
                    using var controller = new GameCenterController(registry, configuration);
                    provider.StateForGame("g1").Value = Detail(away, home, awayScore, homeScore);
                    controller.Select("g1", "SAC", "DEN");
                    var host = UiTestHost.Render(
                        HockeyGameCenterView.Build(controller, "narrow", "Dec 6, 2026", preset),
                        Surface);
                    host.SetBox(width / 120d, height / 120d);
                    var nodes = Flatten(host.Tree.Root);

                    foreach (var scoreText in new[] { awayScore.ToString(CultureInfo.InvariantCulture), homeScore.ToString(CultureInfo.InvariantCulture) })
                    {
                        var score = nodes.First(node =>
                        {
                            if (node.Type != "ui.text"
                                || (!node.Id.EndsWith(".asc", StringComparison.Ordinal)
                                    && !node.Id.EndsWith(".hsc", StringComparison.Ordinal)))
                            {
                                return false;
                            }

                            return node.Properties.TryGetValue("text", out var text)
                                && text.ValueKind == JsonValueKind.String
                                && string.Equals(text.GetString(), scoreText, StringComparison.Ordinal);
                        });
                        var cell = FindParentNode(nodes, score);
                        Assert.NotNull(cell);
                        Assert.Equal(3, cell!.Properties["columnSpan"].GetInt32());
                        var grid = FindGrid(nodes, score);
                        Assert.NotNull(grid);
                        var columns = grid!.Properties["columns"].GetInt32();
                        var rows = grid.Properties["rows"].GetInt32();
                        Assert.Equal(12, columns);
                        Assert.Equal(1, rows);
                        var gap = ResolveLength(grid.Properties["gap"], basis);
                        var gridWidth = Math.Max(0, width - 2 * 0.014 * basis);
                        var cellWidth = Math.Max(0, (gridWidth - (columns - 1) * gap) / columns);
                        var allocated = 3 * cellWidth + 2 * gap;
                        Assert.True(allocated > 0);
                        Assert.True(allocated >= EstimateTextWidth(score, basis));
                        var scoreRight = 9 * (cellWidth + gap) + allocated;
                        Assert.True(scoreRight <= gridWidth + 0.5);

                        var name = nodes.First(node => node.Type == "ui.text"
                            && node.Id.EndsWith(score.Id.EndsWith(".asc", StringComparison.Ordinal) ? ".a" : ".hm", StringComparison.Ordinal));
                        var nameCell = FindParentNode(nodes, name);
                        Assert.NotNull(nameCell);
                        Assert.Equal(6, nameCell!.Properties["columnSpan"].GetInt32());
                        Assert.Equal(1, name.Properties["maxLines"].GetInt32());
                        Assert.False(name.Properties["wrap"].GetBoolean());

                        var badgeText = nodes.First(node => node.Type == "ui.text"
                            && node.Id.EndsWith(".badge-text", StringComparison.Ordinal)
                            && node.Id.StartsWith(grid!.Id + ".", StringComparison.Ordinal));
                        var badge = FindParentNode(nodes, badgeText);
                        Assert.NotNull(badge);
                        var badgeCell = FindParentNode(nodes, badge!);
                        Assert.NotNull(badgeCell);
                        Assert.Equal(3, badgeCell!.Properties["columnSpan"].GetInt32());
                    }
                }
            }
        }
    }

    [Theory]
    [InlineData(390, 844)]
    [InlineData(800, 1280)]
    [InlineData(1280, 752)]
    [InlineData(1280, 800)]
    [InlineData(1440, 900)]
    [InlineData(1920, 1080)]
    public void SportsCenterScoreColumnHasEnoughAllocatedWidth(double width, double height)
    {
        var provider = new GeometryProvider
        {
            SportsState = new UiState<SportsScoreboardSnapshot>(new SportsScoreboardSnapshot
            {
                SportId = SportsIds.Nba,
                Date = new DateOnly(2026, 12, 6),
                Status = SportsDataStatus.Ok,
                Games =
                [
                    Game("1", "SAC", "DEN", 9, 148),
                    Game("2", "PHX", "HOU", 100, 105),
                    Game("3", "MIA", "BOS", 99, 120),
                ],
            }),
        };
        var registry = new SportsRegistry([provider]);
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default with { SportId = SportsIds.Nba });
        var host = UiTestHost.Render(
            HockeySportsCenterView.Build(registry, configuration, Surface),
            Surface);
        host.SetBox(width / 120d, height / 120d);

        var basis = Math.Min(width, height);
        var nodes = Flatten(host.Tree.Root);
        var scores = nodes
            .Where(node => node.Type == "ui.text" && node.Id.EndsWith("-score", StringComparison.Ordinal))
            .ToList();
        Assert.NotEmpty(scores);
        foreach (var score in scores)
        {
            var text = score.Properties["text"].GetString() ?? string.Empty;
            var cell = FindParentNode(nodes, score);
            Assert.NotNull(cell);
            Assert.Equal(3, cell!.Properties["columnSpan"].GetInt32());
            var grid = FindGrid(nodes, score);
            Assert.NotNull(grid);
            var columns = grid!.Properties["columns"].GetInt32();
            Assert.Equal(12, columns);
            var gap = ResolveLength(grid.Properties["gap"], basis);
            // The row sits inside the games panel and card padding; use a conservative inset.
            var gridWidth = Math.Max(0, width - 2 * 0.03 * basis);
            var cellWidth = Math.Max(0, (gridWidth - (columns - 1) * gap) / columns);
            var allocated = 3 * cellWidth + 2 * gap;
            Assert.True(allocated > 0, "Sports Center score must have a real allocated width.");
            Assert.True(
                allocated >= EstimateTextWidth(score, basis),
                $"Sports Center score '{text}' gets {allocated:0.0}px but needs about {EstimateTextWidth(score, basis):0.0}px.");
            var scoreRight = 9 * (cellWidth + gap) + allocated;
            Assert.True(scoreRight <= gridWidth + 0.5);
        }
    }

    [Fact]
    public void TextWithoutMainSizeOrFillHasNoIntrinsicMainWidth()
    {
        var basis = 1200d;
        var text = new UiNode
        {
            Id = "probe",
            Type = "ui.text",
            Properties = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
            {
                ["text"] = JsonSerializer.SerializeToElement("148"),
                ["size"] = JsonSerializer.SerializeToElement(0.065),
            },
        };
        Assert.Equal(0, IntrinsicMainPx(text, basis));
        Assert.Equal(0, ResolveMainSize(text, basis));
    }

    private static GameCenterController BuildController(out GeometryProvider provider)
    {
        provider = new GeometryProvider();
        var registry = new SportsRegistry([provider]);
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default with { SportId = SportsIds.Nba });
        var controller = new GameCenterController(registry, configuration);
        return controller;
    }

    private static GameCenterSnapshot Detail() =>
        Detail("Sacramento Kings", "Denver Nuggets", 148, 121);

    private static GameCenterSnapshot Detail(
        string awayName,
        string homeName,
        int awayScore,
        int homeScore) => new()
    {
        GameKey = "g1",
        SportId = SportsIds.Nba,
        Status = GameCenterStatus.Ok,
        AwayName = awayName,
        HomeName = homeName,
        AwayAbbreviation = "SAC",
        HomeAbbreviation = "DEN",
        AwayScore = awayScore,
        HomeScore = homeScore,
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
            new GameCenterStat
            {
                Key = "n0",
                Line = "Team: 148 PTS · 42 REB · 31 AST · 10 STL · 1 BLK",
            },
            new GameCenterStat
            {
                Key = "n1",
                Line = "Alperen Sengun (HOU): 37 MIN · 35 PTS · 12 REB · 8 AST · 1 STL · 0 BLK",
            },
        ],
    };

    private static GameCenterEvent Event(string id, int order, string scoreAfter) => new()
    {
        EventId = id,
        Order = order,
        Team = "SAC",
        Player = "A Player With A Deliberately Long Name",
        Period = "4th Quarter",
        Clock = "4:58",
        ScoreAfter = scoreAfter,
        EventType = "3-pointer",
        IsScoring = true,
    };

    private static SportGame Game(
        string id,
        string away,
        string home,
        int awayScore,
        int homeScore) => new()
    {
        GameKey = id,
        SportId = SportsIds.Nba,
        AwayAbbreviation = away,
        HomeAbbreviation = home,
        AwayScore = awayScore,
        HomeScore = homeScore,
        StatusLine = "Final",
        IsFinal = true,
    };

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

    private static UiNode? FindGrid(IReadOnlyList<UiNode> nodes, UiNode node) =>
        nodes
            .Where(candidate => candidate.Properties.ContainsKey("columns")
                && node.Id.StartsWith(candidate.Id + ".", StringComparison.Ordinal))
            .OrderByDescending(candidate => candidate.Id.Length)
            .FirstOrDefault();

    private static UiNode? FindParentNode(IReadOnlyList<UiNode> nodes, UiNode node)
    {
        var lastDot = node.Id.LastIndexOf('.');
        if (lastDot <= 0)
        {
            return null;
        }

        var parentId = node.Id[..lastDot];
        return nodes.FirstOrDefault(candidate => string.Equals(candidate.Id, parentId, StringComparison.Ordinal));
    }

    private static double HeaderPaddingPx(double width, double height, double basis)
    {
        // Match Header (mh): Padding = FromBasis(0.014).
        _ = width;
        _ = height;
        return 0.014 * basis;
    }

    private static double ResolveLength(JsonElement value, double basis)
    {
        if (value.ValueKind == JsonValueKind.Number)
        {
            return value.GetDouble();
        }

        if (value.ValueKind == JsonValueKind.Object
            && value.TryGetProperty("basis", out var basisElement))
        {
            return basisElement.GetDouble() * basis;
        }

        return 0;
    }

    private static double ResolveMainSize(UiNode node, double basis)
    {
        if (!node.Properties.TryGetValue("mainSize", out var value)
            || value.ValueKind != JsonValueKind.Object
            || !value.TryGetProperty("basis", out var basisElement))
        {
            return 0;
        }

        return basisElement.GetDouble() * basis;
    }

    private static double IntrinsicMainPx(UiNode node, double basis) =>
        node.Type == "ui.text" ? 0 : ResolveMainSize(node, basis);

    private static double EstimateTextWidth(UiNode node, double basis)
    {
        var text = node.Properties.TryGetValue("text", out var textElement)
            ? textElement.GetString() ?? string.Empty
            : string.Empty;
        var size = 0.04;
        if (node.Properties.TryGetValue("size", out var sizeElement))
        {
            size = sizeElement.ValueKind == JsonValueKind.Number
                ? sizeElement.GetDouble()
                : sizeElement.ValueKind == JsonValueKind.Object
                    && sizeElement.TryGetProperty("basis", out var basisElement)
                        ? basisElement.GetDouble()
                        : size;
        }
        // Conservative glyph-width estimate; the renderer itself does not allocate text width in a
        // horizontal stack, so this is only used to verify the explicit column is large enough.
        return text.Length * size * basis * 0.62;
    }

    private sealed class GeometryProvider : ISportsScoreboardService, IGameCenterProvider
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
