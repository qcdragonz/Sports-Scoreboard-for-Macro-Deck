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
/// Renderer geometry for the team-focused schedule. The old score cell was too narrow for a
/// six/seven-character score line; this checks the explicit width against a conservative glyph
/// measurement at every supported viewport.
/// </summary>
public sealed class TeamScheduleGeometryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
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

    [Fact]
    public async Task TeamScheduleScoreColumnFitsThreeDigitScoresAtEveryViewport()
    {
        var provider = new GeometryTeamProvider();
        var registry = new SportsRegistry([provider]);
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default with
            {
                SportId = SportsIds.Nba,
                TeamScope = HockeyScoreboardConfiguration.TeamScopeSelected,
                Teams = ["BOS"],
            });
        using var controller = new TeamScheduleController(
            registry,
            configuration,
            new ManualTimeProvider(Now));
        await TestWait.UntilAsync(
            () => controller.State.Value.Status == SportsDataStatus.Ok,
            "team schedule geometry");

        foreach (var (width, height) in Viewports)
        {
            var basis = Math.Min(width, height);
            var host = UiTestHost.Render(
                HockeyTeamScheduleView.Build(configuration, controller, null, "narrow"),
                Surface);
            host.SetBox(width / 120d, height / 120d);
            var nodes = Flatten(host.Tree.Root)
                .GroupBy(node => node.Id, StringComparer.Ordinal)
                .Select(group => group.First())
                .ToList();

            var score = nodes.First(node => node.Id.EndsWith(".score", StringComparison.Ordinal)
                && string.Equals(TextOf(node), "148–136", StringComparison.Ordinal));
            var allocated = ResolveMainSize(score, basis);
            Assert.Equal(HockeyUiPrimitives.TeamScheduleScoreWidth * basis, allocated, 6);
            Assert.True(
                allocated >= Measure("148–136", 0.045) * basis,
                $"Team-schedule score cell {allocated:0.0}px is too narrow for '148–136' at {width}×{height}.");

            var opponent = nodes.First(node => node.Id.EndsWith(".opponent", StringComparison.Ordinal));
            Assert.True(opponent.Properties.TryGetValue("fill", out var fill) && fill.GetBoolean());
        }
    }

    [Theory]
    [InlineData("9–9")]
    [InlineData("99–99")]
    [InlineData("100–103")]
    [InlineData("109–114")]
    [InlineData("121–136")]
    [InlineData("148–148")]
    public void TeamScheduleScoreWidthFitsRepresentativeScoreRanges(string score)
    {
        Assert.True(
            Measure(score, 0.045) <= HockeyUiPrimitives.TeamScheduleScoreWidth,
            $"Score '{score}' needs more than the configured team-schedule width.");
    }

    [Fact]
    public void HorizontalTeamFilterUsesCompactContentHeight()
    {
        var provider = new GeometryTeamProvider();
        var registry = new SportsRegistry([provider]);
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default with { SportId = SportsIds.Nba });
        var host = UiTestHost.Render(
            HockeySportsCenterView.Build(registry, configuration, Surface),
            Surface);
        host.SetBox(16, 10);
        var nodes = Flatten(host.Tree.Root)
            .GroupBy(node => node.Id, StringComparer.Ordinal)
            .Select(group => group.First())
            .ToList();
        var filter = nodes.First(node => node.Id.Contains("team-filter-narrow", StringComparison.Ordinal));
        var main = filter.Properties["mainSize"];
        Assert.Equal(HockeyUiPrimitives.TeamFilterHorizontalHeight, main.GetProperty("basis").GetDouble(), 6);
        Assert.True(HockeyUiPrimitives.TeamFilterHorizontalHeight < 0.14);
    }

    private static string? TextOf(UiNode node) =>
        node.Properties.TryGetValue("text", out var value) ? value.GetString() : null;

    private static double ResolveMainSize(UiNode node, double basis)
    {
        var value = node.Properties["mainSize"];
        return value.GetProperty("basis").GetDouble() * basis;
    }

    private static double Measure(string text, double size)
    {
        var total = 0d;
        foreach (var character in text)
        {
            total += character switch
            {
                >= '0' and <= '9' => 0.556,
                '–' => 0.556,
                '-' => 0.333,
                _ => 0.62,
            };
        }

        return total * size;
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

    private sealed class GeometryTeamProvider : ISportsScoreboardService, IGameCenterProvider, ITeamScheduleProvider
    {
        private readonly Dictionary<string, UiState<GameCenterSnapshot>> _states = new(StringComparer.Ordinal);

        public string SportId => SportsIds.Nba;
        public string DisplayName => "NBA";
        public IReadOnlyList<SportTeam> Teams => [];
        public UiState<SportsScoreboardSnapshot> SportsState { get; } =
            new(new SportsScoreboardSnapshot { SportId = SportsIds.Nba });
        public Task StartAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task StopAsync() => Task.CompletedTask;
        public IDisposable Acquire() => new NoopLease();

        public Task<TeamScheduleSnapshot> GetTeamScheduleAsync(
            string teamAbbreviation,
            string? competitionId = null,
            int? season = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new TeamScheduleSnapshot
            {
                SportId = SportsIds.Nba,
                TeamAbbreviation = "BOS",
                TeamName = "Boston Celtics",
                RecentResults =
                [
                    new TeamScheduleGame
                    {
                        Game = new SportGame
                        {
                            GameKey = "recent-1",
                            SportId = SportsIds.Nba,
                            AwayAbbreviation = "BOS",
                            HomeAbbreviation = "NYK",
                            AwayScore = 148,
                            HomeScore = 136,
                            StatusText = "Final",
                            StatusLine = "Final",
                            IsFinal = true,
                            StartTimeUtc = Now.AddDays(-1),
                        },
                        TeamAbbreviation = "BOS",
                        IsHome = false,
                        OpponentAbbreviation = "NYK",
                        OpponentName = "New York Knicks",
                        TeamScore = 148,
                        OpponentScore = 136,
                        Result = "W",
                    },
                ],
                Upcoming =
                [
                    new TeamScheduleGame
                    {
                        Game = new SportGame
                        {
                            GameKey = "upcoming-1",
                            SportId = SportsIds.Nba,
                            AwayAbbreviation = "MIA",
                            HomeAbbreviation = "BOS",
                            StatusText = "Scheduled",
                            StatusLine = "Scheduled · 7:30 PM",
                            IsScheduled = true,
                            StartTimeUtc = Now.AddDays(2),
                        },
                        TeamAbbreviation = "BOS",
                        IsHome = true,
                        OpponentAbbreviation = "MIA",
                        OpponentName = "Miami Heat",
                        StartTimeLocal = "7:30 PM",
                    },
                ],
                Status = SportsDataStatus.Ok,
            });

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
