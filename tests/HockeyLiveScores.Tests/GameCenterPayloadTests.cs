using System.Globalization;
using System.Text.Json;
using HockeyLiveScores.Runtime;
using HockeyLiveScores.Sports;
using MacroDeck.Ui.Model.Serialization;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Testing;
using Xunit;

namespace HockeyLiveScores.Tests;

/// <summary>
/// The host rejects a single protocol envelope larger than 256 KiB (262,144 bytes) with
/// MALFORMED_ENVELOPE. A Game Center detail update must therefore stay below that ceiling or the
/// tablet keeps drawing the previous "Loading" frame until the dialog provider times out.
/// </summary>
public sealed class GameCenterPayloadTests
{
    private const int HostMessageLimit = 262_144;

    [Fact]
    public void NbaGameCenterDetailPatch_StaysBelowHostMessageLimit()
    {
        var provider = new PayloadProvider();
        provider.SportsState.Value = new SportsScoreboardSnapshot
        {
            SportId = SportsIds.Nba,
            Status = SportsDataStatus.Ok,
            Date = new DateOnly(2026, 12, 6),
            Games = Enumerable.Range(0, 7).Select(index => new SportGame
            {
                GameKey = index == 0 ? "401937102" : $"4019372{index:00}",
                SportId = SportsIds.Nba,
                AwayAbbreviation = "SAC",
                HomeAbbreviation = "DEN",
                AwayName = "Sacramento Kings",
                HomeName = "Denver Nuggets",
                AwayScore = 86 + index,
                HomeScore = 102 + index,
                StatusText = index == 0 ? "Live" : "Final",
                StatusLine = index == 0 ? "Live Q4 4:58" : "Final",
                Period = "4th Quarter",
                Clock = "4:58",
                IsLive = index == 0,
                IsFinal = index != 0,
            }).ToList(),
        };

        var registry = new SportsRegistry([provider]);
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default with { SportId = SportsIds.Nba });
        using var controller = new GameCenterController(registry, configuration);
        var surface = new UiSurface
        {
            Kind = UiSurfaceKinds.Dialog,
            SessionMode = UiSessionModes.Exclusive,
            Attributes = new Dictionary<string, JsonElement>(StringComparer.Ordinal),
        };

        var view = HockeySportsCenterView.Build(registry, configuration, surface, null, controller);
        Assert.NotNull(view.Fallback);

        var host = UiTestHost.Render(view, surface);
        host.SetBox(10, 6.7);
        _ = host.Tree;
        host.View.DrainPatches();

        controller.Select("401937102", "SAC", "DEN");
        host.SetBox(10, 6.7);
        host.View.DrainPatches();

        provider.StateForGame("401937102").Value = Detail();
        host.SetBox(10, 6.7);
        var patches = host.View.DrainPatches();

        Assert.NotEmpty(patches);
        var largest = patches.Max(patch => UiCanonicalJson.SerializeToUtf8Bytes(patch).Length);
        Console.WriteLine($"largest Game Center detail patch: {largest} bytes");
        Assert.True(
            largest < HostMessageLimit,
            $"Game Center detail patch was {largest.ToString(CultureInfo.InvariantCulture)} bytes; the host limit is {HostMessageLimit.ToString(CultureInfo.InvariantCulture)}.");
    }

    private static GameCenterSnapshot Detail()
    {
        var events = Enumerable.Range(1, 91).Select(order => new GameCenterEvent
        {
            EventId = $"play-{order}",
            Order = order,
            Team = order % 2 == 0 ? "DEN" : "SAC",
            Player = $"A Very Long Player Name Number {order} With Extra Words",
            PrimaryAssist = $"An Equally Long Assisting Player Name {order}",
            Period = "4th Quarter",
            Clock = "4:58",
            ScoreAfter = $"{order + 80}–{order + 70}",
            EventType = order % 3 == 0 ? "3-pointer" : "2-pointer",
            IsScoring = true,
            Description = $"A Very Long Player Name Number {order} makes a heavily contested fadeaway jump shot from the top of the key with a defender closing out and the shot clock winding down.",
            Details = [new GameCenterDetail("Points", order % 3 == 0 ? "3" : "2")],
        }).ToList();

        var stats = Enumerable.Range(0, 12).Select(index => new GameCenterStat
        {
            Key = $"n{index}",
            Team = index % 2 == 0 ? "DEN" : "SAC",
            Player = $"A Very Long Player Name Number {index + 1} With Extra Words",
            Line = "32 MIN · 30 PTS · 8 REB · 6 AST · 2 STL · 1 BLK",
        }).ToList();

        return new GameCenterSnapshot
        {
            GameKey = "401937102",
            SportId = SportsIds.Nba,
            Status = GameCenterStatus.Ok,
            AwayName = "Sacramento Kings",
            HomeName = "Denver Nuggets",
            AwayAbbreviation = "SAC",
            HomeAbbreviation = "DEN",
            AwayScore = 86,
            HomeScore = 102,
            StatusLine = "Live Q4 4:58",
            IsLive = true,
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = events,
            Stats = stats,
            NewestEventId = "play-91",
            Notes =
            [
                "No licensed player or team artwork is used.",
                "NBA play-by-play and box-score data come from ESPN's undocumented endpoint.",
            ],
            Attribution = "NBA data via ESPN (undocumented, unsupported)",
        };
    }

    private sealed class PayloadProvider : ISportsScoreboardService, IGameCenterProvider
    {
        private readonly Dictionary<string, UiState<GameCenterSnapshot>> _states = new(StringComparer.Ordinal);

        public string SportId => SportsIds.Nba;

        public string DisplayName => "NBA";

        public IReadOnlyList<SportTeam> Teams => [];

        public UiState<SportsScoreboardSnapshot> SportsState { get; } = new(new SportsScoreboardSnapshot());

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
