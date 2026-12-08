using System.Globalization;
using HockeyLiveScores.Sports;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// Compact single-team tile: live game when present, otherwise recent results and the next scheduled
/// opponent. Layout and type scale with the actual widget box, not the monitor size.
/// </summary>
internal static class HockeyTeamTileView
{
    private const string Background = "#0b1220";
    private const string RowBackground = "#111c2f";
    private const string PrimaryText = "#f8fafc";
    private const string SecondaryText = "#94a3b8";
    private const string LiveAccent = "#4ade80";
    private const string WarningAccent = "#fbbf24";

    private sealed record TileLayout(
        string Key,
        int MaxRecent,
        bool ShowHeader,
        bool FocusOnly,
        double TitleSize,
        double MetaSize,
        double LabelSize,
        double TextSize,
        double RowPadding,
        double RowGap,
        double OuterGap);

    private sealed record PortraitEntry(
        string Key,
        string Label,
        string Main,
        string Sub,
        string Accent);

    private static readonly TileLayout Tiny = new(
        "tiny", 0, true, true, 0.100, 0.066, 0.036, 0.088, 0.026, 0.012, 0.016);

    private static readonly TileLayout Short = new(
        "short", 1, true, false, 0.085, 0.056, 0.034, 0.068, 0.020, 0.012, 0.014);

    private static readonly TileLayout Standard = new(
        "standard", 2, true, false, 0.095, 0.060, 0.040, 0.080, 0.030, 0.018, 0.020);

    private static readonly TileLayout Large = new(
        "large", 3, true, false, 0.090, 0.056, 0.036, 0.070, 0.026, 0.016, 0.018);

    public static UiResponsive Build(
        UiState<HockeyScoreboardConfiguration> configuration,
        UiState<TeamScheduleSnapshot> state,
        SportArtwork artwork)
    {
        return new UiResponsive
        {
            Key = "team-tile",
            Fill = true,
            Default = Compact(configuration, state, artwork),
            Variants =
            [
                new UiResponsiveVariant
                {
                    MinWidth = 3,
                    MinHeight = 2,
                    Content = Layout(configuration, state, artwork, Large),
                },
                new UiResponsiveVariant
                {
                    MinWidth = 2,
                    MinHeight = 2,
                    MaxWidth = 3,
                    Content = Layout(configuration, state, artwork, Standard),
                },
                new UiResponsiveVariant
                {
                    MinWidth = 3,
                    MaxHeight = 1.1,
                    Content = WideLarge(configuration, state, artwork),
                },
                new UiResponsiveVariant
                {
                    MinWidth = 2,
                    MaxHeight = 1.1,
                    Content = Wide(configuration, state, artwork),
                },
                new UiResponsiveVariant
                {
                    MaxWidth = 1.1,
                    MinHeight = 2,
                    Content = Portrait(configuration, state, artwork),
                },
            ],
        };
    }

    private static UiStack Compact(
        UiState<HockeyScoreboardConfiguration> configuration,
        UiState<TeamScheduleSnapshot> state,
        SportArtwork artwork) =>
        new()
        {
            Key = "team-tile-compact",
            Background = RowBackground,
            Padding = UiSize.FromBasis(0.045),
            Justify = UiComponentJustify.Center,
            Gap = UiSize.FromBasis(0.012),
            Children =
            [
                new UiTextRun
                {
                    Key = "label",
                    Text = UiText.From(() => TinyLabel(state.Value)),
                    Size = 0.072,
                    Weight = UiComponentTextWeights.Bold,
                    Color = SecondaryText,
                    MaxLines = 1,
                },
                new UiTextRun
                {
                    Key = "main",
                    Text = UiText.From(() => TinyMain(state.Value)),
                    Size = 0.280,
                    Weight = UiComponentTextWeights.Bold,
                    Color = PrimaryText,
                    MaxLines = 2,
                    Wrap = true,
                },
                new UiTextRun
                {
                    Key = "sub",
                    Text = UiText.From(() => TinySub(state.Value)),
                    Size = 0.092,
                    Color = SecondaryText,
                    MaxLines = 2,
                    Wrap = true,
                },
            ],
        };

    private static UiStack Portrait(
        UiState<HockeyScoreboardConfiguration> configuration,
        UiState<TeamScheduleSnapshot> state,
        SportArtwork artwork) =>
        new()
        {
            Key = "team-tile-portrait",
            Background = Background,
            Padding = UiSize.FromBasis(0.075),
            Gap = UiSize.FromBasis(0.012),
            Children =
            [
                PortraitHeader(configuration, state, artwork),
                new UiWhen
                {
                    Key = "loading",
                    Condition = () => state.Value.Status == SportsDataStatus.Loading,
                    Content = () => Message("Loading team schedule…", SecondaryText, Tiny),
                },
                new UiWhen
                {
                    Key = "unavailable",
                    Condition = () => state.Value.Status == SportsDataStatus.Unavailable,
                    Content = () => Message("Team schedule unavailable.", WarningAccent, Tiny),
                },
                new UiWhen
                {
                    Key = "content",
                    Condition = () => state.Value.Status is SportsDataStatus.Ok or SportsDataStatus.Stale,
                    Content = () => new UiStack
                    {
                        Key = "portrait-rows",
                        Fill = true,
                        Justify = UiComponentJustify.SpaceBetween,
                        Gap = UiSize.FromBasis(0.018),
                        Children =
                        [
                            new UiWhen
                            {
                                Key = "portrait-live",
                                Condition = () => state.Value.Live is not null,
                                Content = () => PortraitBlock(
                                    "LIVE",
                                    () => Score(state.Value.Live!),
                                    () => $"{Matchup(state.Value.Live!)} · {LiveSub(state.Value.Live!)}",
                                    LiveAccent),
                            },
                            new UiWhen
                            {
                                Key = "portrait-next",
                                Condition = () => state.Value.Live is null
                                    && state.Value.Upcoming.Count > 0,
                                Content = () => PortraitBlock(
                                    "NEXT",
                                    () => Matchup(state.Value.Upcoming[0]),
                                    () => WhenText(state.Value.Upcoming[0]),
                                    SecondaryText),
                            },
                            new UiWhen
                            {
                                Key = "portrait-last",
                                Condition = () => state.Value.RecentResults.Count > 0,
                                Content = () => PortraitBlock(
                                    "LAST",
                                    () => $"{state.Value.RecentResults[0].Result ?? "—"}  {Score(state.Value.RecentResults[0])}",
                                    () => $"{Matchup(state.Value.RecentResults[0])} · {DateText(state.Value.RecentResults[0])}",
                                    PrimaryText),
                            },
                        ],
                    },
                },
            ],
        };

    private static UiStack PortraitHeader(
        UiState<HockeyScoreboardConfiguration> configuration,
        UiState<TeamScheduleSnapshot> state,
        SportArtwork artwork)
    {
        var top = new List<UiElement>();
        if (SportSourceInfo.Icon(artwork, configuration.Value.SportId, 0.095) is { } icon)
        {
            top.Add(icon with { Key = "sport-icon" });
        }

        top.Add(new UiTextRun
        {
            Key = "league",
            Text = SportName(configuration.Value.SportId),
            Size = 0.075,
            Weight = UiComponentTextWeights.Bold,
            Color = SecondaryText,
            MaxLines = 1,
        });

        return new UiStack
        {
            Key = "header",
            Gap = UiSize.FromBasis(0.006),
            Children =
            [
                new UiStack
                {
                    Key = "brand",
                    Direction = UiComponentDirections.Horizontal,
                    Align = UiComponentAlignments.Center,
                    Gap = UiSize.FromBasis(0.012),
                    Children = top,
                },
                new UiTextRun
                {
                    Key = "team",
                    Text = UiText.From(() => TeamLabel(state.Value, false)),
                    Size = 0.175,
                    Weight = UiComponentTextWeights.Bold,
                    Color = PrimaryText,
                    MaxLines = 1,
                },
                new UiTextRun
                {
                    Key = "team-name",
                    Text = UiText.From(() => TeamShortName(state.Value)),
                    Size = 0.080,
                    Color = SecondaryText,
                    MaxLines = 1,
                },
            ],
        };
    }

    private static UiStack PortraitBlock(
        string label,
        Func<string> main,
        Func<string> sub,
        string labelColor,
        double mainSize = 0) =>
        new()
        {
            Key = $"portrait-{label.Replace(" ", "-").Replace("·", "").ToLowerInvariant()}",
            Fill = mainSize <= 0,
            MainSize = mainSize > 0 ? UiSize.FromBasis(mainSize) : default,
            Background = RowBackground,
            Padding = UiSize.FromBasis(0.035),
            Gap = UiSize.FromBasis(0.006),
            Justify = UiComponentJustify.Center,
            Children =
            [
                new UiTextRun
                {
                    Key = "label",
                    Text = label,
                    Size = 0.060,
                    Weight = UiComponentTextWeights.Bold,
                    Color = labelColor,
                    MaxLines = 1,
                },
                new UiTextRun
                {
                    Key = "main",
                    Text = UiText.From(main),
                    Size = 0.160,
                    Weight = UiComponentTextWeights.Bold,
                    Color = PrimaryText,
                    MaxLines = 2,
                    Wrap = true,
                },
                new UiTextRun
                {
                    Key = "sub",
                    Text = UiText.From(sub),
                    Size = 0.080,
                    Color = SecondaryText,
                    MaxLines = 2,
                    Wrap = true,
                },
            ],
        };

    private static UiStack Wide(
        UiState<HockeyScoreboardConfiguration> configuration,
        UiState<TeamScheduleSnapshot> state,
        SportArtwork artwork) =>
        WideShell(
            configuration,
            state,
            artwork,
            large: false,
            identitySpan: 2,
            lastSpan: 4,
            nextSpan: 6);

    private static UiStack WideLarge(
        UiState<HockeyScoreboardConfiguration> configuration,
        UiState<TeamScheduleSnapshot> state,
        SportArtwork artwork) =>
        WideShell(
            configuration,
            state,
            artwork,
            large: true,
            identitySpan: 2,
            lastSpan: 4,
            nextSpan: 6);

    private static UiStack WideShell(
        UiState<HockeyScoreboardConfiguration> configuration,
        UiState<TeamScheduleSnapshot> state,
        SportArtwork artwork,
        bool large,
        int identitySpan,
        int lastSpan,
        int nextSpan) =>
        new()
        {
            Key = large ? "team-tile-wide-large" : "team-tile-wide",
            Background = Background,
            Padding = UiSize.FromBasis(large ? 0.04 : 0.035),
            Children =
            [
                new UiGrid
                {
                    Key = "wide-grid",
                    Fill = true,
                    Columns = 12,
                    Rows = 1,
                    Gap = UiSize.FromBasis(large ? 0.022 : 0.018),
                    Children =
                    [
                        WideIdentity(configuration, state, artwork, large, identitySpan),
                        WideBlock(
                            state.Value.Live is not null ? "LIVE" : "LAST",
                            () => WideResultMain(state.Value),
                            state.Value.Live is not null ? LiveAccent : PrimaryText,
                            lastSpan,
                            () => WideResultSub(state.Value, large),
                            large
                                ? WideResultDetail(state.Value)
                                : state.Value.RecentResults.Count > 0
                                    ? DateText(state.Value.RecentResults[0])
                                    : null,
                            large),
                        WideBlock(
                            "NEXT",
                            () => state.Value.Upcoming.Count > 0
                                ? Matchup(state.Value.Upcoming[0])
                                : "No next game",
                            SecondaryText,
                            nextSpan,
                            () => state.Value.Upcoming.Count > 0
                                ? (large
                                    ? UpcomingWhenText(state.Value.Upcoming[0])
                                    : UpcomingCompactWhen(state.Value.Upcoming[0]))
                                : string.Empty,
                            null,
                            large),
                    ],
                },
            ],
        };

    private static UiStack WideIdentity(
        UiState<HockeyScoreboardConfiguration> configuration,
        UiState<TeamScheduleSnapshot> state,
        SportArtwork artwork,
        bool large,
        int columnSpan)
    {
        var children = new List<UiElement>();
        if (SportSourceInfo.Icon(artwork, configuration.Value.SportId, large ? 0.15 : 0.145) is { } icon)
        {
            children.Add(icon with { Key = "sport-icon" });
        }

        children.Add(new UiTextRun
        {
            Key = "title",
            Text = SportName(configuration.Value.SportId),
            Size = large ? 0.155 : 0.145,
            Weight = UiComponentTextWeights.Bold,
            Color = PrimaryText,
            MaxLines = 1,
        });
        children.Add(new UiTextRun
        {
            Key = "team",
            Text = UiText.From(() => TeamLabel(state.Value, false)),
            Size = large ? 0.110 : 0.130,
            Weight = UiComponentTextWeights.SemiBold,
            Color = SecondaryText,
            MaxLines = 1,
        });
        return new UiStack
        {
            Key = "identity",
            ColumnSpan = columnSpan,
            Gap = UiSize.FromBasis(0.006),
            Justify = UiComponentJustify.Center,
            Align = UiComponentAlignments.Center,
            Children = children,
        };
    }

    private static UiStack WideBlock(
        string label,
        Func<string> text,
        string labelColor,
        int columnSpan,
        Func<string>? sub,
        string? detail,
        bool large) =>
        new()
        {
            Key = $"wide-{label.ToLowerInvariant()}",
            ColumnSpan = columnSpan,
            Background = RowBackground,
            Padding = UiSize.FromBasis(large ? 0.022 : 0.018),
            Gap = UiSize.FromBasis(0.005),
            Justify = UiComponentJustify.Center,
            Align = UiComponentAlignments.Center,
            Children =
            [
                new UiTextRun
                {
                    Key = "label",
                    Text = label,
                    Size = large ? 0.050 : 0.045,
                    Weight = UiComponentTextWeights.Bold,
                    Color = labelColor,
                    Align = UiComponentAlignments.Center,
                    MaxLines = 1,
                },
                new UiTextRun
                {
                    Key = "text",
                    Text = UiText.From(text),
                    Size = large ? 0.300 : 0.310,
                    Weight = UiComponentTextWeights.Bold,
                    Color = PrimaryText,
                    Align = UiComponentAlignments.Center,
                    MaxLines = 1,
                    Wrap = false,
                },
                .. (sub is null
                    ? Array.Empty<UiElement>()
                    : new UiElement[]
                    {
                        new UiTextRun
                        {
                            Key = "sub",
                            Text = UiText.From(sub!),
                            Size = large ? 0.130 : 0.160,
                            Color = SecondaryText,
                            Align = UiComponentAlignments.Center,
                            MaxLines = 1,
                            Wrap = false,
                        },
                    }),
                .. (detail is null
                    ? Array.Empty<UiElement>()
                    : new UiElement[]
                    {
                        new UiTextRun
                        {
                            Key = "detail",
                            Text = detail,
                            Size = 0.100,
                            Color = SecondaryText,
                            Align = UiComponentAlignments.Center,
                            MaxLines = 1,
                            Wrap = false,
                        },
                    }),
            ],
        };

    private static string PreviousText(TeamScheduleSnapshot snapshot) =>
        snapshot.RecentResults.Count > 1
            ? $"Prev {snapshot.RecentResults[1].Result ?? "—"} {Score(snapshot.RecentResults[1])}"
            : string.Empty;

    private static string LiveSub(TeamScheduleGame game) =>
        game.Game.StatusText ?? "Live";

    private static string DateText(TeamScheduleGame game) =>
        game.Game.StartTimeUtc?.ToLocalTime()
            .ToString("MMM d", CultureInfo.CurrentCulture) ?? string.Empty;

    private static string WhenText(TeamScheduleGame game)
    {
        var date = DateText(game);
        var time = game.StartTimeLocal ?? game.Game.StartTime;
        return string.Join(
            " · ",
            new[] { date, time }.Where(value => !string.IsNullOrWhiteSpace(value)));
    }

    private static string UpcomingWhenText(TeamScheduleGame game) =>
        WhenText(game);

    private static string WideResultMain(TeamScheduleSnapshot snapshot) =>
        snapshot.Live is { } live
            ? Score(live)
            : snapshot.RecentResults.Count > 0
                ? Score(snapshot.RecentResults[0])
                : "—";

    private static string WideResultSub(TeamScheduleSnapshot snapshot, bool large) =>
        snapshot.Live is { } live
            ? $"{Matchup(live)} · {LiveSub(live)}"
            : snapshot.RecentResults.Count > 0
                ? large
                    ? $"{(snapshot.RecentResults[0].Result ?? "—")} · {Matchup(snapshot.RecentResults[0])}"
                    : $"{(snapshot.RecentResults[0].Result ?? "—")} · {snapshot.RecentResults[0].OpponentAbbreviation ?? snapshot.RecentResults[0].OpponentName ?? "—"}"
                : string.Empty;

    private static string WideResultDetail(TeamScheduleSnapshot snapshot) =>
        snapshot.RecentResults.Count > 0
            ? string.Join(
                " · ",
                new[]
                {
                    DateText(snapshot.RecentResults[0]),
                    PreviousText(snapshot),
                }.Where(value => !string.IsNullOrWhiteSpace(value)))
            : string.Empty;

    private static string UpcomingCompactWhen(TeamScheduleGame game)
    {
        var date = DateText(game);
        var time = game.StartTimeLocal ?? game.Game.StartTime;
        var compact = time?
            .Replace(":00", string.Empty, StringComparison.Ordinal)
            .Replace(" PM", "p", StringComparison.Ordinal)
            .Replace(" AM", "a", StringComparison.Ordinal);
        return string.Join(
            " · ",
            new[] { date, compact }.Where(value => !string.IsNullOrWhiteSpace(value)));
    }

    private static string TeamShortName(TeamScheduleSnapshot snapshot)
    {
        var words = (snapshot.TeamName ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length > 1 ? words[^1] : snapshot.TeamAbbreviation;
    }

    private static List<PortraitEntry> PortraitEntries(TeamScheduleSnapshot snapshot)
    {
        var entries = new List<PortraitEntry>(3);
        if (snapshot.Live is { } live)
        {
            entries.Add(new PortraitEntry(
                "live", "LIVE", LiveText(live), LiveSub(live), LiveAccent));
        }
        else
        {
            var index = 0;
            foreach (var game in snapshot.RecentResults.Take(2))
            {
                entries.Add(new PortraitEntry(
                    $"recent-{game.Game.GameKey}",
                    index == 0 ? "LAST" : "PREV",
                    ResultText(game),
                    DateText(game),
                    PrimaryText));
                index++;
            }
        }

        if (snapshot.Upcoming.Count > 0)
        {
            var next = snapshot.Upcoming[0];
            entries.Add(new PortraitEntry(
                "next", "NEXT", Matchup(next), WhenText(next), SecondaryText));
        }

        return entries;
    }

    private static string FocusLabel(TeamScheduleSnapshot snapshot) =>
        snapshot.Status switch
        {
            SportsDataStatus.Loading => "MTL · LOADING",
            SportsDataStatus.Unavailable => "MTL · UNAVAILABLE",
            _ => $"MTL · {(snapshot.Live is not null ? "LIVE" : snapshot.Upcoming.Count > 0 ? "NEXT" : "LAST")}",
        };

    private static string FocusMain(TeamScheduleSnapshot snapshot) =>
        snapshot.Status switch
        {
            SportsDataStatus.Loading => "Loading…",
            SportsDataStatus.Unavailable => "No schedule",
            _ => snapshot.Live is { } live
            ? Matchup(live)
            : snapshot.Upcoming.Count > 0
                ? Matchup(snapshot.Upcoming[0])
                : snapshot.RecentResults.Count > 0
                    ? ResultText(snapshot.RecentResults[0])
                    : "No schedule",
        };

    private static string FocusSub(TeamScheduleSnapshot snapshot) =>
        snapshot.Status is SportsDataStatus.Loading or SportsDataStatus.Unavailable
            ? string.Empty
            : snapshot.Live is { } live
            ? LiveSub(live)
            : snapshot.Upcoming.Count > 0
                ? WhenText(snapshot.Upcoming[0])
                : snapshot.RecentResults.Count > 0
                    ? DateText(snapshot.RecentResults[0])
                    : string.Empty;

    private static UiStack Layout(
        UiState<HockeyScoreboardConfiguration> configuration,
        UiState<TeamScheduleSnapshot> state,
        SportArtwork artwork,
        TileLayout layout) =>
        new()
        {
            Key = $"team-tile-{layout.Key}",
            Background = Background,
            Padding = UiSize.FromBasis(layout.RowPadding),
            Gap = UiSize.FromBasis(layout.OuterGap),
            Children =
            [
                Header(configuration, state, artwork, layout),
                new UiWhen
                {
                    Key = "loading",
                    Condition = () => state.Value.Status == SportsDataStatus.Loading,
                    Content = () => Message("Loading team schedule…", SecondaryText, layout),
                },
                new UiWhen
                {
                    Key = "unavailable",
                    Condition = () => state.Value.Status == SportsDataStatus.Unavailable,
                    Content = () => Message("Team schedule unavailable.", WarningAccent, layout),
                },
                new UiWhen
                {
                    Key = "content",
                    Condition = () => state.Value.Status is SportsDataStatus.Ok or SportsDataStatus.Stale,
                    Content = () => Rows(state, layout),
                },
            ],
        };

    private static UiStack Header(
        UiState<HockeyScoreboardConfiguration> configuration,
        UiState<TeamScheduleSnapshot> state,
        SportArtwork artwork,
        TileLayout layout)
    {
        var children = new List<UiElement>();
        if (SportSourceInfo.Icon(artwork, configuration.Value.SportId, layout.TitleSize) is { } icon)
        {
            children.Add(icon with { Key = "sport-icon" });
        }

        children.Add(new UiTextRun
        {
            Key = "title",
            Text = SportName(configuration.Value.SportId),
            Size = layout.TitleSize,
            Weight = UiComponentTextWeights.Bold,
            Color = PrimaryText,
            MaxLines = 1,
        });
        children.Add(new UiTextRun
        {
            Key = "team",
            Text = UiText.From(() => TeamLabel(state.Value, layout.Key == "large")),
            Size = layout.MetaSize,
            Color = SecondaryText,
            Align = UiComponentAlignments.End,
            MaxLines = 1,
        });

        return new UiStack
        {
            Key = "header",
            Direction = UiComponentDirections.Horizontal,
            Justify = UiComponentJustify.SpaceBetween,
            Align = UiComponentAlignments.Center,
            Gap = UiSize.FromBasis(layout.RowGap),
            Children = children,
        };
    }

    private static UiStack Rows(
        UiState<TeamScheduleSnapshot> state,
        TileLayout layout) =>
        new()
        {
            Key = "rows",
            Fill = true,
            Gap = UiSize.FromBasis(layout.RowGap),
            Overflow = UiComponentOverflows.Shrink,
            Children =
            [
                new UiWhen
                {
                    Key = "live",
                    Condition = () => state.Value.Live is not null,
                    Content = () => Row(
                        "live-row",
                        "LIVE",
                        () => LiveText(state.Value.Live!),
                        LiveAccent,
                        layout),
                },
                new UiWhen
                {
                    Key = "recent",
                    Condition = () => state.Value.Live is null
                        && state.Value.RecentResults.Count > 0,
                    Content = () => RecentRows(state, layout),
                },
                new UiWhen
                {
                    Key = "upcoming",
                    Condition = () => state.Value.Upcoming.Count > 0,
                    Content = () => Row(
                        "upcoming-row",
                        "NEXT",
                        () => UpcomingText(state.Value.Upcoming[0]),
                        SecondaryText,
                        layout),
                },
                new UiWhen
                {
                    Key = "empty",
                    Condition = () => state.Value.Live is null
                        && state.Value.RecentResults.Count == 0
                        && state.Value.Upcoming.Count == 0,
                    Content = () => Message("No team schedule data.", SecondaryText, layout),
                },
            ],
        };

    private static UiStack RecentRows(
        UiState<TeamScheduleSnapshot> state,
        TileLayout layout) =>
        new()
        {
            Key = "recent-rows",
            Gap = UiSize.FromBasis(layout.RowGap),
            Children =
            [
                new UiRepeat<TeamScheduleGame>
                {
                    Key = "recent-repeat",
                    Items = UiValue.From<IReadOnlyList<TeamScheduleGame>>(
                        () => state.Value.RecentResults.Take(layout.MaxRecent).ToList()),
                    KeySelector = game => game.Game.GameKey,
                    Template = (game, _) => Row(
                        $"recent-{game.Game.GameKey}",
                        state.Value.RecentResults.Count > 0
                            && game.Game.GameKey == state.Value.RecentResults[0].Game.GameKey
                                ? "LAST"
                                : "PREV",
                        () => ResultText(game),
                        PrimaryText,
                        layout),
                },
            ],
        };

    private static UiStack Row(
        string key,
        string label,
        Func<string> text,
        string labelColor,
        TileLayout layout) =>
        new()
        {
            Key = key,
            Fill = false,
            Background = RowBackground,
            Padding = UiSize.FromBasis(layout.RowPadding),
            Gap = UiSize.FromBasis(0.004),
            Children =
            [
                new UiTextRun
                {
                    Key = $"{key}-label",
                    Text = label,
                    Size = layout.LabelSize,
                    Weight = UiComponentTextWeights.Bold,
                    Color = labelColor,
                    MaxLines = 1,
                },
                new UiTextRun
                {
                    Key = $"{key}-text",
                    Text = UiText.From(text),
                    Size = layout.TextSize,
                    Weight = UiComponentTextWeights.SemiBold,
                    Color = PrimaryText,
                    MaxLines = 1,
                    Wrap = false,
                },
            ],
        };

    private static string TinyLabel(TeamScheduleSnapshot snapshot) =>
        snapshot.Status switch
        {
            SportsDataStatus.Loading => "MTL · LOADING",
            SportsDataStatus.Unavailable => "MTL · UNAVAILABLE",
            _ => $"MTL · {(snapshot.Live is not null ? "LIVE" : snapshot.Upcoming.Count > 0 ? "NEXT" : "LAST")}",
        };

    private static string TinyMain(TeamScheduleSnapshot snapshot) =>
        snapshot.Status switch
        {
            SportsDataStatus.Loading => "…",
            SportsDataStatus.Unavailable => "—",
            _ => snapshot.Live is { } live
                ? Score(live)
                : snapshot.Upcoming.Count > 0
                    ? Matchup(snapshot.Upcoming[0])
                    : snapshot.RecentResults.Count > 0
                        ? $"{snapshot.RecentResults[0].Result ?? "—"}  {Score(snapshot.RecentResults[0])}"
                        : "No schedule",
        };

    private static string TinySub(TeamScheduleSnapshot snapshot) =>
        snapshot.Status is SportsDataStatus.Loading or SportsDataStatus.Unavailable
            ? string.Empty
            : snapshot.Live is { } live
                ? $"{Matchup(live)} · {LiveSub(live)}"
                : snapshot.Upcoming.Count > 0
                    ? WhenText(snapshot.Upcoming[0])
                    : snapshot.RecentResults.Count > 0
                        ? $"{Matchup(snapshot.RecentResults[0])} · {DateText(snapshot.RecentResults[0])}"
                        : string.Empty;

    private static string TeamLabel(TeamScheduleSnapshot snapshot, bool fullName) =>
        fullName && !string.IsNullOrWhiteSpace(snapshot.TeamName)
            ? snapshot.TeamName
            : snapshot.TeamAbbreviation;

    private static string LiveText(TeamScheduleGame game) =>
        $"{Matchup(game)}  {Score(game)}  {game.Game.StatusText ?? "Live"}";

    private static string ResultText(TeamScheduleGame game) =>
        $"{game.Result ?? "—"}  {Score(game)}  {Matchup(game)}";

    private static string UpcomingText(TeamScheduleGame game)
    {
        var date = game.Game.StartTimeUtc?.ToLocalTime()
            .ToString("MMM d", CultureInfo.CurrentCulture);
        var time = game.StartTimeLocal ?? game.Game.StartTime;
        var when = string.Join(
            " ",
            new[] { date, time }.Where(value => !string.IsNullOrWhiteSpace(value)));
        return string.IsNullOrWhiteSpace(when)
            ? Matchup(game)
            : $"{Matchup(game)} · {when}";
    }

    private static string Matchup(TeamScheduleGame game)
    {
        var opponent = game.OpponentAbbreviation
            ?? game.OpponentName
            ?? (game.IsHome ? game.Game.AwayAbbreviation : game.Game.HomeAbbreviation);
        return $"{(game.IsHome ? "vs" : "@")} {opponent}";
    }

    private static string Score(TeamScheduleGame game) =>
        game.TeamScore is { } team && game.OpponentScore is { } opponent
            ? $"{team}–{opponent}"
            : "–";

    private static UiTextRun Message(string text, string color, TileLayout layout) =>
        new()
        {
            Key = "message",
            Text = text,
            Size = layout.TextSize,
            Color = color,
            Wrap = true,
        };

    private static string SportName(string sportId) => sportId switch
    {
        SportsIds.Nba => "NBA",
        SportsIds.Mlb => "MLB",
        SportsIds.Soccer => "SOCCER",
        _ => "NHL",
    };
}
