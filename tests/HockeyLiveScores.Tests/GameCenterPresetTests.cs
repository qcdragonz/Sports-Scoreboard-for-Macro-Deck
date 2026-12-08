using System.Text.Json;
using HockeyLiveScores.Runtime;
using HockeyLiveScores.Sports;
using MacroDeck.Ui.Model.Nodes;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Testing;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class GameCenterPresetTests
{
    private static readonly UiSurface Surface = new()
    {
        Kind = UiSurfaceKinds.Dialog,
        SessionMode = UiSessionModes.Exclusive,
        Attributes = new Dictionary<string, JsonElement>(StringComparer.Ordinal),
    };

    [Fact]
    public void Configuration_ParsesGameCenterPresetWithSafeDefault()
    {
        Assert.Equal(
            HockeyScoreboardConfiguration.GameCenterPresetAuto,
            HockeyScoreboardConfiguration.Parse(JsonSerializer.SerializeToElement(new { team = "MTL" })).GameCenterPreset);
        Assert.Equal(
            HockeyScoreboardConfiguration.GameCenterPresetCompact,
            HockeyScoreboardConfiguration.Parse(JsonSerializer.SerializeToElement(new { gameCenterPreset = "compact" })).GameCenterPreset);
        Assert.Equal(
            HockeyScoreboardConfiguration.GameCenterPresetComfortable,
            HockeyScoreboardConfiguration.Parse(JsonSerializer.SerializeToElement(new { gameCenterPreset = "comfortable" })).GameCenterPreset);
        Assert.Equal(
            HockeyScoreboardConfiguration.GameCenterPresetAuto,
            HockeyScoreboardConfiguration.Parse(JsonSerializer.SerializeToElement(new { gameCenterPreset = "nonsense" })).GameCenterPreset);
    }

    [Fact]
    public void ConfigurationUi_OffersGameCenterPresetControl()
    {
        var root = HockeyScoreboardWidget.BuildConfiguration(
            JsonSerializer.SerializeToElement(new { team = "MTL" }));
        var host = UiTestHost.Render(root);

        var control = host.ByType("choice")
            .FirstOrDefault(node => node.Id.Contains("gameCenterPreset", StringComparison.Ordinal));
        Assert.NotNull(control);
    }

    [Theory]
    [InlineData(HockeyScoreboardConfiguration.GameCenterPresetCompact)]
    [InlineData(HockeyScoreboardConfiguration.GameCenterPresetAuto)]
    [InlineData(HockeyScoreboardConfiguration.GameCenterPresetComfortable)]
    public void GameCenter_PresetChangesInternalDensity(string preset)
    {
        var provider = new PresetProvider();
        var registry = new SportsRegistry([provider]);
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default with { SportId = SportsIds.Nba });
        using var controller = new GameCenterController(registry, configuration);
        provider.StateForGame("g1").Value = Detail();
        controller.Select("g1", "SAC", "DEN");

        var host = UiTestHost.Render(
            HockeyGameCenterView.Build(controller, "narrow", "Dec 6, 2026", preset),
            Surface);
        host.SetBox(8, 10);

        var root = host.Tree.Root;
        Assert.Equal($"gc-narrow", root.Id);
        var gap = root.Properties["gap"];
        var basis = gap.GetProperty("basis").GetDouble();
        var expected = preset switch
        {
            HockeyScoreboardConfiguration.GameCenterPresetCompact => 0.012 * 0.7,
            HockeyScoreboardConfiguration.GameCenterPresetComfortable => 0.012 * 1.3,
            _ => 0.012,
        };
        Assert.Equal(expected, basis, 4);

        var nodes = Flatten(root);
        var header = nodes.First(node => node.Id.EndsWith(".mh.as", StringComparison.Ordinal));
        var headerHeight = header.Properties["mainSize"].GetProperty("basis").GetDouble();
        var expectedHeight = preset switch
        {
            HockeyScoreboardConfiguration.GameCenterPresetCompact => 0.065,
            HockeyScoreboardConfiguration.GameCenterPresetComfortable => 0.095,
            _ => 0.08,
        };
        Assert.Equal(expectedHeight, headerHeight, 3);

        var headerScore = nodes.First(node => node.Id.EndsWith(".asc", StringComparison.Ordinal));
        var scoreSize = headerScore.Properties["size"].GetProperty("basis").GetDouble();
        var expectedScoreSize = preset switch
        {
            HockeyScoreboardConfiguration.GameCenterPresetCompact => 0.052,
            HockeyScoreboardConfiguration.GameCenterPresetComfortable => 0.068,
            _ => 0.06,
        };
        Assert.Equal(expectedScoreSize, scoreSize, 3);
        Assert.True(headerHeight > scoreSize * 1.2, "Score line box must fit inside the header cell.");
    }

    [Fact]
    public void TwoWidgetConfigurations_KeepIndependentPresets()
    {
        var first = HockeyScoreboardConfiguration.Parse(
            JsonSerializer.SerializeToElement(new { team = "MTL", gameCenterPreset = "compact" }));
        var second = HockeyScoreboardConfiguration.Parse(
            JsonSerializer.SerializeToElement(new { team = "BOS", gameCenterPreset = "comfortable" }));

        Assert.Equal(HockeyScoreboardConfiguration.GameCenterPresetCompact, first.GameCenterPreset);
        Assert.Equal(HockeyScoreboardConfiguration.GameCenterPresetComfortable, second.GameCenterPreset);
        Assert.Equal(["MTL"], first.Teams);
        Assert.Equal(["BOS"], second.Teams);
    }

    [Theory]
    [InlineData(HockeyScoreboardConfiguration.GameCenterPresetCompact, 0.065, 0.052)]
    [InlineData(HockeyScoreboardConfiguration.GameCenterPresetAuto, 0.08, 0.06)]
    [InlineData(HockeyScoreboardConfiguration.GameCenterPresetComfortable, 0.095, 0.068)]
    public void SportsCenterList_UsesPresetScoreRowStyle(string preset, double expectedHeight, double expectedScoreSize)
    {
        var provider = new ListProvider
        {
            SportsState = new UiState<SportsScoreboardSnapshot>(new SportsScoreboardSnapshot
            {
                SportId = SportsIds.Nba,
                Date = new DateOnly(2026, 12, 6),
                Status = SportsDataStatus.Ok,
                Games =
                [
                    new SportGame
                    {
                        GameKey = "1",
                        SportId = SportsIds.Nba,
                        AwayAbbreviation = "SAC",
                        HomeAbbreviation = "DEN",
                        AwayScore = 148,
                        HomeScore = 121,
                        StatusLine = "Final",
                        IsFinal = true,
                    },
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
        host.SetBox(8, 10);
        var nodes = Flatten(host.Tree.Root);
        var row = nodes.First(node => node.Properties.ContainsKey("columns")
            && node.Id.EndsWith("-r", StringComparison.Ordinal));
        Assert.Equal(12, row.Properties["columns"].GetInt32());
        var height = row.Properties["mainSize"].GetProperty("basis").GetDouble();
        Assert.Equal(expectedHeight, height, 3);
        var score = nodes.First(node => node.Type == "ui.text"
            && node.Id.EndsWith("-score", StringComparison.Ordinal));
        var size = score.Properties["size"].GetProperty("basis").GetDouble();
        Assert.Equal(expectedScoreSize, size, 3);
        Assert.True(height > size * 1.2);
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
        AwayScore = 100,
        HomeScore = 105,
        StatusLine = "Final",
        IsFinal = true,
        Events =
        [
            new GameCenterEvent
            {
                EventId = "e1",
                Order = 1,
                Team = "SAC",
                Player = "A Player",
                Period = "4th Quarter",
                Clock = "4:58",
                ScoreAfter = "100–105",
                EventType = "3-pointer",
                IsScoring = true,
            },
        ],
        Stats =
        [
            new GameCenterStat { Key = "n0", Line = "Team: 100 PTS · 40 REB · 20 AST" },
            new GameCenterStat { Key = "n1", Line = "Player: 30 PTS · 8 REB · 6 AST" },
        ],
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

    private sealed class ListProvider : ISportsScoreboardService
    {
        public string SportId => SportsIds.Nba;
        public string DisplayName => "NBA";
        public IReadOnlyList<SportTeam> Teams => [];
        public UiState<SportsScoreboardSnapshot> SportsState { get; set; } = new(new SportsScoreboardSnapshot { SportId = SportsIds.Nba });
        public Task StartAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task StopAsync() => Task.CompletedTask;
        public IDisposable Acquire() => new NoopLease();

        private sealed class NoopLease : IDisposable
        {
            public void Dispose()
            {
            }
        }
    }

    private sealed class PresetProvider : ISportsScoreboardService, IGameCenterProvider
    {
        private readonly Dictionary<string, UiState<GameCenterSnapshot>> _states = new(StringComparer.Ordinal);

        public string SportId => SportsIds.Nba;
        public string DisplayName => "NBA";
        public IReadOnlyList<SportTeam> Teams => [];
        public UiState<SportsScoreboardSnapshot> SportsState { get; } = new(new SportsScoreboardSnapshot { SportId = SportsIds.Nba });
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
