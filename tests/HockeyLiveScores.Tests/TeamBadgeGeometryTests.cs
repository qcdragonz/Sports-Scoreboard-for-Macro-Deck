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
/// Badge-specific geometry checks. The renderer gives text zero intrinsic main-axis width, so a
/// badge must have an explicit chip width and a grid cell at least as wide as that chip. The
/// measurements below use a conservative uppercase glyph table rather than assuming every letter is
/// the same width.
/// </summary>
public sealed class TeamBadgeGeometryTests
{
    private static readonly UiSurface Surface = new()
    {
        Kind = UiSurfaceKinds.Dialog,
        SessionMode = UiSessionModes.Exclusive,
        Attributes = new Dictionary<string, JsonElement>(StringComparer.Ordinal),
    };

    private static readonly (double Width, double Height)[] Viewports =
    [
        (390, 844),
        (800, 1280),
        (1024, 768),
        (1180, 820),
        (1280, 752),
        (1280, 800),
        (1440, 900),
        (1600, 900),
        (1920, 1080),
    ];

    private static readonly string[] Presets =
    [
        HockeyScoreboardConfiguration.GameCenterPresetAuto,
        HockeyScoreboardConfiguration.GameCenterPresetCompact,
        HockeyScoreboardConfiguration.GameCenterPresetComfortable,
    ];

    [Fact]
    public void GameCenterHeader_BadgeTextFitsThreeColumnCellAtEveryViewportAndPreset()
    {
        foreach (var (width, height) in Viewports)
        {
            var basis = Math.Min(width, height);
            foreach (var preset in Presets)
            {
                var provider = new BadgeProvider();
                var registry = new SportsRegistry([provider]);
                var configuration = new UiState<HockeyScoreboardConfiguration>(
                    HockeyScoreboardConfiguration.Default with
                    {
                        SportId = SportsIds.Nba,
                        GameCenterPreset = preset,
                    });
                using var controller = new GameCenterController(registry, configuration);
                provider.StateForGame("g1").Value = Detail();
                controller.Select("g1", "UTAH", "CHA");
                var host = UiTestHost.Render(
                    HockeyGameCenterView.Build(controller, "narrow", "Dec 6, 2026", preset),
                    Surface);
                host.SetBox(width / 120d, height / 120d);
                var nodes = Flatten(host.Tree.Root)
                    .GroupBy(node => node.Id, StringComparer.Ordinal)
                    .Select(group => group.First())
                    .ToList();

                var badgeTexts = nodes
                    .Where(node => node.Type == "ui.text"
                        && node.Id.EndsWith(".badge-text", StringComparison.Ordinal))
                    .ToList();
                Assert.Equal(2, badgeTexts.Count);
                Assert.Contains(badgeTexts, node => TextOf(node) == "UTAH");
                Assert.Contains(badgeTexts, node => TextOf(node) == "CHA");

                foreach (var text in badgeTexts)
                {
                    AssertBadgeFits(
                        nodes,
                        text,
                        basis,
                        Math.Max(0, width - 2 * 0.014 * basis),
                        header: true);
                }

                AssertCellSpan(nodes, nodes.First(node => node.Id.EndsWith(".hm", StringComparison.Ordinal)), 6);
                AssertCellSpan(nodes, nodes.First(node => node.Id.EndsWith(".hsc", StringComparison.Ordinal)), 3);
            }
        }
    }

    [Fact]
    public void SportsCenterList_BadgesFromAllFourSportsFitThreeColumnCells()
    {
        foreach (var (width, height) in Viewports)
        {
            var basis = Math.Min(width, height);
            foreach (var preset in Presets)
            {
                var provider = new BadgeProvider
                {
                    SportsState = new UiState<SportsScoreboardSnapshot>(
                        new SportsScoreboardSnapshot
                        {
                            SportId = SportsIds.Nba,
                            Date = new DateOnly(2026, 12, 6),
                            Status = SportsDataStatus.Ok,
                            Games =
                            [
                                Game("nba", "UTAH", "CHA", "Utah Jazz", "Charlotte Hornets", 121, 99),
                                Game("nhl", "MTL", "VGK", "Montreal Canadiens", "Vegas Golden Knights", 5, 3),
                                Game("mlb", "CWS", "NYY", "Chicago White Sox", "New York Yankees", 7, 4),
                                Game("soccer", "19", "20", "FC Arsenal", "Team Beta", 2, 1),
                            ],
                        }),
                };
                var registry = new SportsRegistry([provider]);
                var configuration = new UiState<HockeyScoreboardConfiguration>(
                    HockeyScoreboardConfiguration.Default with
                    {
                        SportId = SportsIds.Nba,
                        GameCenterPreset = preset,
                    });
                var host = UiTestHost.Render(
                    HockeySportsCenterView.Build(registry, configuration, Surface),
                    Surface);
                host.SetBox(width / 120d, height / 120d);
                var nodes = Flatten(host.Tree.Root)
                    .GroupBy(node => node.Id, StringComparer.Ordinal)
                    .Select(group => group.First())
                    .ToList();

                // UiResponsive emits both trees; only the branch the renderer would select is
                // measured. The wide branch has a 0.28-basis sidebar, so use a conservative
                // remaining width rather than the full dialog width.
                var wide = width >= 12 * 120 && height <= 9 * 120;
                var branch = wide ? ".sports-center-wide." : ".sports-center-narrow.";
                var gridWidth = wide
                    ? Math.Max(0, width - 0.32 * basis)
                    : Math.Max(0, width - 2 * 0.014 * basis);
                var badgeTexts = nodes
                    .Where(node => node.Type == "ui.text"
                        && node.Id.Contains(branch, StringComparison.Ordinal)
                        && node.Id.EndsWith("-bt", StringComparison.Ordinal))
                    .ToList();
                Assert.Equal(8, badgeTexts.Count);
                var labels = badgeTexts.Select(node => TextOf(node)).ToList();
                Assert.Contains("UTAH", labels);
                Assert.Contains("MTL", labels);
                Assert.Contains("CWS", labels);
                Assert.Contains("FA", labels);
                Assert.Contains("TB", labels);

                foreach (var text in badgeTexts)
                {
                    AssertBadgeFits(nodes, text, basis, gridWidth, header: false);
                }

                foreach (var name in nodes.Where(node => node.Id.Contains(branch, StringComparison.Ordinal)
                    && node.Id.EndsWith("-name", StringComparison.Ordinal)))
                {
                    AssertCellSpan(nodes, name, 6);
                }

                foreach (var score in nodes.Where(node => node.Id.Contains(branch, StringComparison.Ordinal)
                    && node.Id.EndsWith("-score", StringComparison.Ordinal)))
                {
                    AssertCellSpan(nodes, score, 3);
                }
            }
        }
    }

    [Fact]
    public void EveryProviderAbbreviationFitsTheSharedBadgeWidth()
    {
        var labels = HockeyTeamCatalog.All
            .Select(team => HockeyUiPrimitives.Initials(team.Abbreviation, team.Name))
            .Concat(NbaTeamCatalog.All.Select(team => HockeyUiPrimitives.Initials(team.Abbreviation, team.Name)))
            .Concat(MlbTeamCatalog.All.Select(team => HockeyUiPrimitives.Initials(team.Abbreviation, team.Name)))
            .Concat(
            [
                HockeyUiPrimitives.Initials("19", "FC Arsenal"),
                HockeyUiPrimitives.Initials("name:Borussia Mönchengladbach", "Borussia Mönchengladbach"),
            ])
            .Distinct(StringComparer.Ordinal)
            .ToList();

        Assert.Contains("UTAH", labels);
        Assert.All(labels, label => Assert.True(label.Length <= 4, $"Unexpected badge label '{label}'."));

        var largest = labels
            .Select(label => (Label: label, Width: GlyphWidth(label)))
            .OrderByDescending(item => item.Width)
            .First();
        Assert.Equal("UTAH", largest.Label);

        // Header: 0.026 text + 0.01 padding per side. List: 0.028 text + 0.008 padding per side.
        foreach (var label in labels)
        {
            Assert.True(TextWidth(label, 0.026) + 0.02 <= HockeyUiPrimitives.TeamBadgeWidth + 1e-9,
                $"Header badge '{label}' needs {TextWidth(label, 0.026) + 0.02:0.0000} basis.");
            Assert.True(TextWidth(label, 0.028) + 0.016 <= HockeyUiPrimitives.TeamBadgeWidth + 1e-9,
                $"List badge '{label}' needs {TextWidth(label, 0.028) + 0.016:0.0000} basis.");
        }
    }

    private static void AssertBadgeFits(
        IReadOnlyList<UiNode> nodes,
        UiNode text,
        double basis,
        double gridWidth,
        bool header)
    {
        var badge = FindParentNode(nodes, text);
        Assert.NotNull(badge);
        var cell = FindParentNode(nodes, badge!);
        Assert.NotNull(cell);
        var grid = FindGrid(nodes, text);
        Assert.NotNull(grid);

        var columns = grid!.Properties["columns"].GetInt32();
        Assert.Equal(HockeyUiPrimitives.TeamGridColumns, columns);
        var gap = ResolveLength(grid.Properties["gap"], basis);
        var cellWidth = Math.Max(0, (gridWidth - (columns - 1) * gap) / columns);
        var span = cell!.Properties["columnSpan"].GetInt32();
        Assert.Equal(HockeyUiPrimitives.TeamBadgeColumnSpan, span);
        var allocated = span * cellWidth + (span - 1) * gap;

        var chipWidth = ResolveMainSize(badge!, basis);
        Assert.Equal(HockeyUiPrimitives.TeamBadgeWidth * basis, chipWidth, 6);
        Assert.Equal("#1b2d47", badge!.Properties["background"].GetString());
        Assert.True(
            chipWidth <= allocated + 0.01,
            $"Badge chip {chipWidth:0.0}px exceeds its three-column cell {allocated:0.0}px ({(header ? "header" : "list")}).");

        var padding = ResolveLength(badge!.Properties["padding"], basis);
        Assert.True(padding > 0);
        var measured = TextWidthPx(text, basis);
        Assert.True(
            chipWidth - 2 * padding + 0.01 >= measured,
            $"Badge '{TextOf(text)}' has {chipWidth - 2 * padding:0.0}px inside the chip but needs {measured:0.0}px.");
    }

    private static void AssertCellSpan(IReadOnlyList<UiNode> nodes, UiNode text, int expectedSpan)
    {
        var cell = FindParentNode(nodes, text);
        Assert.NotNull(cell);
        Assert.Equal(expectedSpan, cell!.Properties["columnSpan"].GetInt32());
    }

    private static string? TextOf(UiNode node) =>
        node.Properties.TryGetValue("text", out var value) ? value.GetString() : null;

    private static double TextWidthPx(UiNode node, double basis)
    {
        var text = TextOf(node) ?? string.Empty;
        var size = 0.04;
        if (node.Properties.TryGetValue("size", out var sizeElement))
        {
            size = sizeElement.ValueKind == JsonValueKind.Number
                ? sizeElement.GetDouble()
                : sizeElement.ValueKind == JsonValueKind.Object
                    && sizeElement.TryGetProperty("basis", out var sizeBasis)
                        ? sizeBasis.GetDouble()
                        : size;
        }

        return TextWidth(text, size) * basis;
    }

    private static double TextWidth(string text, double size) =>
        GlyphWidth(text) * size;

    /// <summary>Conservative uppercase advances in em, close to a bold sans-serif face.</summary>
    private static double GlyphWidth(string text)
    {
        var total = 0d;
        foreach (var character in text)
        {
            total += character switch
            {
                'A' => 0.722,
                'B' => 0.722,
                'C' => 0.722,
                'D' => 0.722,
                'E' => 0.667,
                'F' => 0.611,
                'G' => 0.778,
                'H' => 0.722,
                'I' => 0.278,
                'J' => 0.556,
                'K' => 0.722,
                'L' => 0.611,
                'M' => 0.833,
                'N' => 0.722,
                'O' => 0.778,
                'P' => 0.667,
                'Q' => 0.778,
                'R' => 0.722,
                'S' => 0.667,
                'T' => 0.611,
                'U' => 0.722,
                'V' => 0.667,
                'W' => 0.944,
                'X' => 0.667,
                'Y' => 0.667,
                'Z' => 0.611,
                >= '0' and <= '9' => 0.556,
                '-' => 0.333,
                '?' => 0.611,
                _ => 0.62,
            };
        }

        return total;
    }

    private static GameCenterSnapshot Detail() => new()
    {
        GameKey = "g1",
        SportId = SportsIds.Nba,
        Status = GameCenterStatus.Ok,
        AwayName = "Utah Jazz",
        HomeName = "Charlotte Hornets",
        AwayAbbreviation = "UTAH",
        HomeAbbreviation = "CHA",
        AwayScore = 121,
        HomeScore = 99,
        StatusLine = "Final",
        IsFinal = true,
    };

    private static SportGame Game(
        string id,
        string away,
        string home,
        string awayName,
        string homeName,
        int awayScore,
        int homeScore) => new()
    {
        GameKey = id,
        SportId = id == "soccer" ? SportsIds.Soccer : SportsIds.Nba,
        AwayAbbreviation = away,
        HomeAbbreviation = home,
        AwayName = awayName,
        HomeName = homeName,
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

    private static UiNode? FindGrid(IReadOnlyList<UiNode> nodes, UiNode node) =>
        nodes
            .Where(candidate => candidate.Properties.ContainsKey("columns")
                && node.Id.StartsWith(candidate.Id + ".", StringComparison.Ordinal))
            .OrderByDescending(candidate => candidate.Id.Length)
            .FirstOrDefault();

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

    private sealed class BadgeProvider : ISportsScoreboardService, IGameCenterProvider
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
