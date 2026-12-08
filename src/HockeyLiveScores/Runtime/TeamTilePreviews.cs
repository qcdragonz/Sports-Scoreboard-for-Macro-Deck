using HockeyLiveScores.Sports;
using MacroDeck.Ui.Previews;
using MacroDeck.Ui.Runtime;

namespace HockeyLiveScores.Runtime;

/// <summary>Developer previews for the single-team tile at several deck shapes.</summary>
public static class TeamTilePreviews
{
    [UiPreview("MTL single-team", Profile = "widget")]
    public static UiPreview Show()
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
                Game("2026-12-06", "OTT", true, 1, 2, "L"),
                Game("2026-12-05", "FLA", true, 4, 2, "W"),
            ],
            Upcoming =
            [
                Game("2026-12-08", "VGK", false, null, null, null),
            ],
        });
        return UiPreview.Of(HockeyTeamTileView.Build(configuration, state, SportArtwork.Empty));
    }

    private static TeamScheduleGame Game(
        string date,
        string opponent,
        bool home,
        int? teamScore,
        int? opponentScore,
        string? result) =>
        new()
        {
            TeamAbbreviation = "MTL",
            IsHome = home,
            OpponentAbbreviation = opponent,
            OpponentName = opponent,
            TeamScore = teamScore,
            OpponentScore = opponentScore,
            Result = result,
            StartTimeLocal = "7:00 PM",
            Game = new SportGame
            {
                SportId = SportsIds.Nhl,
                GameKey = $"{date}-{opponent}",
                AwayAbbreviation = home ? opponent : "MTL",
                HomeAbbreviation = home ? "MTL" : opponent,
                AwayScore = home ? opponentScore : teamScore,
                HomeScore = home ? teamScore : opponentScore,
                StatusText = result is null ? "Scheduled" : "Final",
                StatusLine = result is null ? "Scheduled" : "Final",
                StartTimeUtc = DateTimeOffset.Parse(
                    date,
                    System.Globalization.CultureInfo.InvariantCulture),
                IsFinal = result is not null,
                IsScheduled = result is null,
                SortRank = 0,
            },
        };
}
