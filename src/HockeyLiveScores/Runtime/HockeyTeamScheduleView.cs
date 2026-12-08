using System.Globalization;
using HockeyLiveScores.Sports;
using MacroDeck.Localization;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Model.Events;
using MacroDeck.Ui.Runtime;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// The team-focused Sports Center view: live game, latest three completed results and the next three
/// scheduled games. Rows open Game Center with the selected row as a header seed, so historical and
/// upcoming games show their own identity even when the detail payload has no events yet.
/// </summary>
internal static class HockeyTeamScheduleView
{
    private const string RowBackground = "#111f33";
    private const string SectionBackground = "#0d1a2b";
    private const string PrimaryText = "#f8fafc";
    private const string SecondaryText = "#94a3b8";
    private const string MutedText = "#64748b";
    private const string LiveAccent = "#4ade80";
    private const string WinAccent = "#86efac";
    private const string LossAccent = "#fca5a5";

    public static UiElement Build(
        UiState<HockeyScoreboardConfiguration> configuration,
        TeamScheduleController controller,
        GameCenterController? gameCenter,
        string layout)
    {
        var state = controller.State;
        return new UiStack
        {
            Key = $"team-schedule-{layout}",
            Fill = true,
            Gap = UiSize.FromBasis(0.012),
            Children =
            [
                new UiTextRun
                {
                    Key = "ts-title",
                    Text = UiText.From(() => Title(configuration, state.Value)),
                    Size = 0.047,
                    Weight = UiComponentTextWeights.Bold,
                    Color = PrimaryText,
                    MaxLines = 1,
                },
                new UiWhen
                {
                    Key = "ts-loading",
                    Condition = () => state.Value.Status == SportsDataStatus.Loading
                        && !HasData(state.Value),
                    Content = () => Message("ts-loading", Strings.Widget.TeamScheduleLoading()),
                },
                new UiWhen
                {
                    Key = "ts-unavailable",
                    Condition = () => state.Value.Status == SportsDataStatus.Unavailable,
                    Content = () => Unavailable(state.Value),
                },
                new UiWhen
                {
                    Key = "ts-content",
                    Condition = () => state.Value.Status is SportsDataStatus.Ok or SportsDataStatus.Stale,
                    Content = () => new UiList
                    {
                        Key = "ts-list",
                        Fill = true,
                        Gap = UiSize.FromBasis(0.01),
                        Children =
                        [
                            Section(
                                "ts-live",
                                Strings.Widget.LiveNow(),
                                new UiWhen
                                {
                                    Key = "ts-live-row",
                                    Condition = () => state.Value.Live is not null,
                                    Content = () => TeamGameRow(state.Value.Live!, gameCenter, live: true),
                                },
                                new UiWhen
                                {
                                    Key = "ts-no-live",
                                    Condition = () => state.Value.Live is null,
                                    Content = () => Message("ts-no-live", Strings.Widget.NoLiveGame()),
                                }),
                            Section(
                                "ts-recent",
                                Strings.Widget.RecentResults(),
                                RecentList(state, gameCenter),
                                new UiWhen
                                {
                                    Key = "ts-no-recent",
                                    Condition = () => state.Value.RecentResults.Count == 0,
                                    Content = () => Message("ts-no-recent", Strings.Widget.NoRecentResults()),
                                }),
                            Section(
                                "ts-upcoming",
                                Strings.Widget.UpcomingGames(),
                                UpcomingList(state, gameCenter),
                                new UiWhen
                                {
                                    Key = "ts-no-upcoming",
                                    Condition = () => state.Value.Upcoming.Count == 0,
                                    Content = () => Message("ts-no-upcoming", Strings.Widget.NoUpcomingGames()),
                                }),
                            new UiWhen
                            {
                                Key = "ts-stale",
                                Condition = () => state.Value.IsStale,
                                Content = () => Message("ts-stale", Strings.Widget.TeamScheduleStaleNote()),
                            },
                            new UiWhen
                            {
                                Key = "ts-coverage",
                                Condition = () => !string.IsNullOrWhiteSpace(state.Value.CoverageNote),
                                Content = () => new UiTextRun
                                {
                                    Key = "ts-coverage-text",
                                    Text = UiText.From(() => state.Value.CoverageNote ?? string.Empty),
                                    Size = 0.0235,
                                    Color = MutedText,
                                    Wrap = true,
                                },
                            },
                        ],
                    },
                },
            ],
        };
    }

    private static string Title(
        UiState<HockeyScoreboardConfiguration> configuration,
        TeamScheduleSnapshot snapshot)
    {
        var team = string.IsNullOrWhiteSpace(snapshot.TeamName)
            ? configuration.Value.Teams.Count > 0
                ? configuration.Value.Teams[0]
                : string.Empty
            : snapshot.TeamName;
        return string.Format(
            CultureInfo.CurrentCulture,
            HockeyConfigText.Resolve(Strings.Widget.TeamScheduleTitle()),
            team);
    }

    private static UiStack Section(
        string key,
        LocalizedText title,
        params UiElement[] children) =>
        new()
        {
            Key = key,
            Background = SectionBackground,
            Padding = UiSize.FromBasis(0.012),
            Gap = UiSize.FromBasis(0.006),
            Children =
            [
                new UiTextRun
                {
                    Key = $"{key}-label",
                    Text = title,
                    Size = 0.032,
                    Weight = UiComponentTextWeights.SemiBold,
                    Color = SecondaryText,
                },
                .. children,
            ],
        };

    private static UiWhen RecentList(
        UiState<TeamScheduleSnapshot> state,
        GameCenterController? gameCenter) =>
        new UiWhen
        {
            Key = "ts-recent-list",
            Condition = () => state.Value.RecentResults.Count > 0,
            Content = () => GameList(state, games => games.RecentResults, gameCenter),
        };

    private static UiWhen UpcomingList(
        UiState<TeamScheduleSnapshot> state,
        GameCenterController? gameCenter) =>
        new UiWhen
        {
            Key = "ts-upcoming-list",
            Condition = () => state.Value.Upcoming.Count > 0,
            Content = () => GameList(state, games => games.Upcoming, gameCenter),
        };

    private static UiList GameList(
        UiState<TeamScheduleSnapshot> state,
        Func<TeamScheduleSnapshot, IReadOnlyList<TeamScheduleGame>> selector,
        GameCenterController? gameCenter) =>
        new()
        {
            Key = "ts-games",
            Gap = UiSize.FromBasis(0.006),
            Children =
            [
                new UiRepeat<TeamScheduleGame>
                {
                    Key = "ts-games-repeat",
                    Items = UiValue.From(() => selector(state.Value)),
                    KeySelector = game => game.Game.GameKey,
                    Template = (game, _) => TeamGameRow(game, gameCenter, live: false),
                },
            ],
        };

    private static UiButton TeamGameRow(
        TeamScheduleGame game,
        GameCenterController? gameCenter,
        bool live) =>
        new()
        {
            Key = $"ts-game-{game.Game.GameKey}",
            Background = RowBackground,
            Padding = UiSize.FromBasis(0.012),
            Gap = UiSize.FromBasis(0.004),
            Events =
            [
                UiEventHandler.On(
                    UiComponentEvents.Press,
                    () => gameCenter?.Select(
                        game.Game.GameKey,
                        game.Game.AwayAbbreviation,
                        game.Game.HomeAbbreviation,
                        game.Game)),
            ],
            Children =
            [
                new UiStack
                {
                    Key = "row",
                    Direction = UiComponentDirections.Horizontal,
                    Align = UiComponentAlignments.Center,
                    Gap = UiSize.FromBasis(0.008),
                    Children =
                    [
                        new UiTextRun
                        {
                            Key = "opponent",
                            Text = UiText.From(() => OpponentLine(game)),
                            Size = 0.0395,
                            Weight = UiComponentTextWeights.SemiBold,
                            Color = PrimaryText,
                            Fill = true,
                            MaxLines = 1,
                            Wrap = false,
                        },
                        new UiTextRun
                        {
                            Key = "score",
                            Text = UiText.From(() => ScoreLine(game)),
                            Size = 0.045,
                            Weight = UiComponentTextWeights.Bold,
                            Color = UiValue.From(() => ScoreColor(game, live)),
                            Align = UiComponentAlignments.End,
                            MainSize = UiSize.FromBasis(HockeyUiPrimitives.TeamScheduleScoreWidth),
                            MaxLines = 1,
                        },
                    ],
                },
                new UiTextRun
                {
                    Key = "meta",
                    Text = UiText.From(() => MetaLine(game)),
                    Size = 0.028,
                    Color = SecondaryText,
                    Wrap = true,
                    MaxLines = 2,
                },
            ],
        };

    private static string OpponentLine(TeamScheduleGame game)
    {
        var opponent = string.IsNullOrWhiteSpace(game.OpponentName)
            ? game.OpponentAbbreviation ?? "Opponent"
            : game.OpponentName;
        return $"{(game.IsHome ? "vs" : "@")} {opponent}";
    }

    private static string ScoreLine(TeamScheduleGame game) =>
        game.TeamScore is { } team && game.OpponentScore is { } opponent
            ? $"{team.ToString(CultureInfo.InvariantCulture)}–{opponent.ToString(CultureInfo.InvariantCulture)}"
            : "–";

    private static string ScoreColor(TeamScheduleGame game, bool live)
    {
        if (live || game.Game.IsLive || game.Game.IsInProgress)
        {
            return LiveAccent;
        }

        return game.Result switch
        {
            "W" => WinAccent,
            "L" => LossAccent,
            _ => PrimaryText,
        };
    }

    private static string MetaLine(TeamScheduleGame game)
    {
        var parts = new List<string>(4);
        if (game.Game.StartTimeUtc is { } start)
        {
            parts.Add(start.ToLocalTime().ToString("MMM d", CultureInfo.CurrentCulture));
        }

        if (game.Game.IsFinal)
        {
            parts.Add(string.IsNullOrWhiteSpace(game.Result)
                ? game.Game.StatusLine ?? "Final"
                : $"Final · {game.Result}");
        }
        else if (game.Game.IsLive || game.Game.IsInProgress)
        {
            parts.Add(game.Game.StatusLine ?? "Live");
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(game.StartTimeLocal))
            {
                parts.Add(game.StartTimeLocal);
            }

            parts.Add(game.Game.StatusText ?? "Scheduled");
            if (!string.IsNullOrWhiteSpace(game.Venue))
            {
                parts.Add(game.Venue);
            }
        }

        return string.Join(" · ", parts.Where(part => !string.IsNullOrWhiteSpace(part)));
    }

    private static bool HasData(TeamScheduleSnapshot snapshot) =>
        snapshot.Live is not null
        || snapshot.RecentResults.Count > 0
        || snapshot.Upcoming.Count > 0;

    private static UiTextRun Message(string key, LocalizedText text) =>
        new()
        {
            Key = key,
            Text = text,
            Size = 0.036,
            Color = SecondaryText,
            Wrap = true,
        };

    private static UiStack Unavailable(TeamScheduleSnapshot snapshot) =>
        new()
        {
            Key = "ts-unavailable",
            Background = SectionBackground,
            Padding = UiSize.FromBasis(0.012),
            Gap = UiSize.FromBasis(0.006),
            Children =
            [
                new UiTextRun
                {
                    Key = "ts-unavailable-title",
                    Text = Strings.Widget.TeamScheduleUnavailable(),
                    Size = 0.038,
                    Weight = UiComponentTextWeights.SemiBold,
                    Color = SecondaryText,
                },
                new UiTextRun
                {
                    Key = "ts-unavailable-message",
                    Text = UiText.From(() => snapshot.ErrorMessage ?? string.Empty),
                    Size = 0.028,
                    Color = MutedText,
                    Wrap = true,
                },
                new UiTextRun
                {
                    Key = "ts-unavailable-coverage",
                    Text = UiText.From(() => snapshot.CoverageNote ?? string.Empty),
                    Size = 0.0235,
                    Color = MutedText,
                    Wrap = true,
                },
            ],
        };
}
