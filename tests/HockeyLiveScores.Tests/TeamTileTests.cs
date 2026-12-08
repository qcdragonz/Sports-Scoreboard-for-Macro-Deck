using System.Text.Json;
using HockeyLiveScores.Runtime;
using HockeyLiveScores.Sports;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Testing;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class TeamTileTests
{
    private static readonly UiSurface Surface = new()
    {
        Kind = UiSurfaceKinds.Widget,
        SessionMode = UiSessionModes.Shared,
        Attributes = new Dictionary<string, JsonElement>(StringComparer.Ordinal),
    };

    [Fact]
    public void SingleTeamTile_ShowsLatestResultAndNextGameWithoutTodaysGame()
    {
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default with
            {
                SportId = SportsIds.Nhl,
                TeamScope = HockeyScoreboardConfiguration.TeamScopeSelected,
                Teams = ["MTL"],
            });
        var state = new UiState<TeamScheduleSnapshot>(new TeamScheduleSnapshot
        {
            SportId = SportsIds.Nhl,
            TeamAbbreviation = "MTL",
            TeamName = "Montréal Canadiens",
            Status = SportsDataStatus.Ok,
            RecentResults =
            [
                Game("2026-12-05", "BOS", isHome: true, teamScore: 4, opponentScore: 2, result: "W"),
                Game("2026-12-03", "FLA", isHome: true, teamScore: 3, opponentScore: 1, result: "W"),
            ],
            Upcoming =
            [
                Game("2026-12-09", "TOR", isHome: false, teamScore: null, opponentScore: null, result: null),
            ],
        });

        var host = UiTestHost.Render(
            HockeyTeamTileView.Build(configuration, state, SportArtwork.Empty),
            Surface);
        host.SetBox(2, 2);

        var text = host.Describe();
        Assert.Contains("Canadiens", text, StringComparison.Ordinal);
        Assert.Contains("LAST", text, StringComparison.Ordinal);
        Assert.Contains("vs BOS", text, StringComparison.Ordinal);
        Assert.Contains("W", text, StringComparison.Ordinal);
        Assert.Contains("NEXT", text, StringComparison.Ordinal);
        Assert.Contains("@ TOR", text, StringComparison.Ordinal);
        Assert.DoesNotContain("No games match", text, StringComparison.Ordinal);
    }

    [Fact]
    public void SingleTeamTile_ShowsLiveGameInsteadOfLatestResult()
    {
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default with
            {
                SportId = SportsIds.Nhl,
                TeamScope = HockeyScoreboardConfiguration.TeamScopeSelected,
                Teams = ["MTL"],
            });
        var live = Game("2026-12-07", "OTT", isHome: true, teamScore: 2, opponentScore: 1, result: null);
        live = live with
        {
            Game = live.Game with
            {
                IsLive = true,
                StatusText = "2nd 10:00",
                StatusLine = "2nd 10:00",
            },
        };
        var state = new UiState<TeamScheduleSnapshot>(new TeamScheduleSnapshot
        {
            SportId = SportsIds.Nhl,
            TeamAbbreviation = "MTL",
            TeamName = "Montréal Canadiens",
            Status = SportsDataStatus.Ok,
            Live = live,
            RecentResults =
            [
                Game("2026-12-05", "BOS", isHome: true, teamScore: 4, opponentScore: 2, result: "W"),
                Game("2026-12-03", "FLA", isHome: true, teamScore: 3, opponentScore: 1, result: "W"),
            ],
            Upcoming =
            [
                Game("2026-12-09", "TOR", isHome: false, teamScore: null, opponentScore: null, result: null),
            ],
        });

        var host = UiTestHost.Render(
            HockeyTeamTileView.Build(configuration, state, SportArtwork.Empty),
            Surface);
        host.SetBox(2, 2);

        var text = host.Describe();
        Assert.Contains("LIVE", text, StringComparison.Ordinal);
        Assert.Contains("vs OTT", text, StringComparison.Ordinal);
        Assert.Contains("LIVE", text, StringComparison.Ordinal);
    }


    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 2)]
    public void SingleTeamTile_RemainsReadableAtActualGridSizes(int width, int height)
    {
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default with
            {
                SportId = SportsIds.Nhl,
                TeamScope = HockeyScoreboardConfiguration.TeamScopeSelected,
                Teams = ["MTL"],
            });
        var state = new UiState<TeamScheduleSnapshot>(new TeamScheduleSnapshot
        {
            SportId = SportsIds.Nhl,
            TeamAbbreviation = "MTL",
            TeamName = "Montréal Canadiens",
            Status = SportsDataStatus.Ok,
            RecentResults =
            [
                Game("2026-12-05", "BOS", isHome: true, teamScore: 4, opponentScore: 2, result: "W"),
                Game("2026-12-03", "FLA", isHome: true, teamScore: 3, opponentScore: 1, result: "W"),
            ],
            Upcoming =
            [
                Game("2026-12-09", "TOR", isHome: false, teamScore: null, opponentScore: null, result: null),
            ],
        });

        var host = UiTestHost.Render(
            HockeyTeamTileView.Build(configuration, state, SportArtwork.Empty),
            Surface);
        host.SetBox(width, height);

        Assert.NotEmpty(host.ByText("TOR"));
        if (width == 1 && height == 2)
        {
            Assert.NotEmpty(host.ByText("NEXT"));
            Assert.NotEmpty(host.ByText("LAST"));
        }
        else if (width == 2 && height == 1)
        {
            Assert.NotEmpty(host.ByText("NEXT"));
            Assert.NotEmpty(host.ByText("LAST"));
        }
        else if (width >= 3 && height == 1)
        {
            Assert.NotEmpty(host.ByText("NEXT"));
            Assert.NotEmpty(host.ByText("LAST"));
        }
        var sizes = host.ByType("ui.text")
            .Select(TextSize)
            .Where(size => size.HasValue)
            .Select(size => size!.Value)
            .ToList();
        Assert.NotEmpty(sizes);
        Assert.All(sizes, size => Assert.True(
            size >= 0.03,
            $"Text size {size:0.###} is too small at {width}×{height}."));
    }

    private static double? TextSize(UiTestNode node)
    {
        var value = node.Property("size");
        if (value is not { } element)
        {
            return null;
        }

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

    private static TeamScheduleGame Game(
        string startUtc,
        string opponent,
        bool isHome,
        int? teamScore,
        int? opponentScore,
        string? result) =>
        new()
        {
            TeamAbbreviation = "MTL",
            IsHome = isHome,
            OpponentAbbreviation = opponent,
            OpponentName = opponent,
            TeamScore = teamScore,
            OpponentScore = opponentScore,
            Result = result,
            StartTimeLocal = "7:00 PM",
            Game = new SportGame
            {
                SportId = SportsIds.Nhl,
                GameKey = $"{startUtc}-{opponent}",
                AwayAbbreviation = isHome ? opponent : "MTL",
                HomeAbbreviation = isHome ? "MTL" : opponent,
                AwayScore = isHome ? opponentScore : teamScore,
                HomeScore = isHome ? teamScore : opponentScore,
                StatusText = result is null ? "Scheduled" : "Final",
                StatusLine = result is null ? "Scheduled" : "Final",
                StartTimeUtc = DateTimeOffset.Parse(startUtc, System.Globalization.CultureInfo.InvariantCulture),
                IsFinal = result is not null,
                IsScheduled = result is null,
                IsLive = false,
                SortRank = 0,
            },
        };
}
