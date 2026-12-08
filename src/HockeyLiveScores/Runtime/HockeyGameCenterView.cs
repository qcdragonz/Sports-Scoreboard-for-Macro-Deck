using System.Globalization;
using HockeyLiveScores.Sports;
using MacroDeck.Localization;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Model.Events;
using MacroDeck.Ui.Runtime;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// The per-game Game Center panel inside the Sports Center dialog. It is a pure view over the
/// provider-owned <see cref="GameCenterSnapshot"/> state; every update, including a new scoring event,
/// arrives as a state change and is rendered without re-creating the dialog.
/// </summary>
internal static class HockeyGameCenterView
{
    private const string Background = "#08111f";
    private const string RowBackground = "#111f33";
    private const string SecondaryBackground = "#0d1a2b";
    private const string ScoreBadgeBackground = "#0e2b25";
    private const string BadgeBackground = "#1b2d47";
    private const string LatestBackground = "#12322b";
    private const string NewBackground = "#14304a";
    private const string SelectedChip = "#1d4ed8";
    private const string PrimaryText = "#f8fafc";
    private const string SecondaryText = "#94a3b8";
    private const string MutedText = "#64748b";
    private const string LiveAccent = "#4ade80";
    private const string WarningAccent = "#fbbf24";

    /// <summary>
    /// Width in reference cells at which the statistics panel switches from one to two paired
    /// columns. Kept internal so the layout contract can be unit-tested even though the actual
    /// selection is performed by the client-side responsive renderer.
    /// </summary>
    internal const double StatsTwoColumnMinWidth = 6;

    internal static bool UseTwoColumnStats(double widthCells) =>
        widthCells >= StatsTwoColumnMinWidth;

    /// <summary>
    /// Width in reference cells at which a narrow Game Center switches each event from the compact
    /// stacked row to the full-width tablet card with time, event type and detail columns.
    /// </summary>
    internal const double TabletEventCardMinWidth = 6;

    internal static bool UseTabletEventCard(double widthCells) =>
        widthCells >= TabletEventCardMinWidth;

    private const string GoalPillBackground = "#14532d";
    private const string GoalPillText = "#86efac";
    private const string PenaltyPillBackground = "#4a2f12";
    private const string PenaltyPillText = "#fbbf24";
    private const string NeutralPillBackground = "#1e293b";
    private const string NeutralPillText = "#cbd5e1";
    private const string TimelineLine = "#334155";

    public static UiElement Build(
        GameCenterController controller,
        string layout,
        string? gameDate = null,
        string? preset = null,
        SportArtwork? artwork = null,
        UiState<bool>? sourceOpen = null)
    {
        var sportId = controller.SportId;

        return new UiStack
        {
            Key = $"gc-{layout}",
            Fill = true,
            Gap = UiSize.FromBasis(Density(preset, 0.012)),
            Children =
            [
                Header(controller, artwork ?? SportArtwork.Empty, sourceOpen),
                MatchHeader(controller, gameDate, preset),
                new UiWhen
                {
                    Key = "l",
                    Condition = () => Snapshot(controller) is not { } value
                        || (value.Status == GameCenterStatus.Loading && !value.HasEvents),
                    Content = () => Message("l", Strings.GameCenter.Loading()),
                },
                new UiWhen
                {
                    Key = "u",
                    Condition = () => Snapshot(controller) is { Status: GameCenterStatus.Unavailable } value
                        && !value.HasEvents,
                    Content = () => Unavailable(controller),
                },
                new UiWhen
                {
                    Key = "content",
                    Condition = () => Snapshot(controller) is { } value
                        && (value.HasEvents
                            || value.Stats.Count > 0
                            || value.Status is GameCenterStatus.Ok or GameCenterStatus.Stale),
                    Content = () => Body(controller, layout, sportId, preset),
                },
            ],
        };
    }

    private static double Density(string? preset, double auto) =>
        preset switch
        {
            HockeyScoreboardConfiguration.GameCenterPresetCompact => auto * 0.7,
            HockeyScoreboardConfiguration.GameCenterPresetComfortable => auto * 1.3,
            _ => auto,
        };

    /// <summary>
    /// Grid row height and score font for the header/list score rows. The height must exceed the
    /// score's line box so the glyphs cannot be clipped vertically; the width comes from the grid
    /// cells, not from these values.
    /// </summary>
    internal static (double Height, double ScoreSize) ScoreStyle(string? preset) =>
        preset switch
        {
            HockeyScoreboardConfiguration.GameCenterPresetCompact => (0.065, 0.052),
            HockeyScoreboardConfiguration.GameCenterPresetComfortable => (0.095, 0.068),
            _ => (0.08, 0.06),
        };

    private static UiStack Header(
        GameCenterController controller,
        SportArtwork artwork,
        UiState<bool>? sourceOpen)
    {
        var headerChildren = new List<UiElement>();
        if (SportSourceInfo.Icon(artwork, controller.SportId, 0.06) is { } sportIcon)
        {
            headerChildren.Add(sportIcon with { Key = "sport-icon" });
        }

        headerChildren.Add(new UiStack
        {
            Key = "hh",
            Gap = UiSize.FromBasis(0.002),
            Children =
            [
                new UiTextRun
                {
                    Key = "t",
                    Text = Strings.GameCenter.Title(),
                    Size = 0.056,
                    Weight = UiComponentTextWeights.Bold,
                    Color = PrimaryText,
                },
                new UiTextRun
                {
                    Key = "sub",
                    Text = UiText.From(() => MatchStatus(controller)),
                    Size = 0.032,
                    Color = SecondaryText,
                    Wrap = true,
                    MaxLines = 2,
                },
            ],
        });

        var actions = new List<UiElement>();
        if (sourceOpen is not null)
        {
            actions.Add(SportSourceInfo.ToggleButton(
                () => sourceOpen.Value = true));
        }

        actions.Add(new UiButton
        {
            Key = "b",
            Background = SelectedChip,
            Padding = UiSize.FromBasis(0.014),
            Events =
            [
                UiEventHandler.On(UiComponentEvents.Press, controller.Back),
            ],
            Children =
            [
                new UiTextRun
                {
                    Key = "bl",
                    Text = Strings.GameCenter.Back(),
                    Size = 0.034,
                    Weight = UiComponentTextWeights.SemiBold,
                    Color = PrimaryText,
                },
            ],
        });

        headerChildren.Add(new UiStack
        {
            Key = "ha",
            Direction = UiComponentDirections.Horizontal,
            Align = UiComponentAlignments.Center,
            Gap = UiSize.FromBasis(0.006),
            Children = actions,
        });

        return new UiStack
        {
            Key = "h",
            Direction = UiComponentDirections.Horizontal,
            Justify = UiComponentJustify.SpaceBetween,
            Align = UiComponentAlignments.Center,
            Children = headerChildren,
        };
    }

    private static UiStack MatchHeader(GameCenterController controller, string? gameDate, string? preset) =>
        new()
        {
            Key = "mh",
            Background = SecondaryBackground,
            Padding = UiSize.FromBasis(0.014),
            Gap = UiSize.FromBasis(0.008),
            Children =
            [
                TeamScoreLine(controller, away: true, preset),
                TeamScoreLine(controller, away: false, preset),
                MatchMeta(controller, gameDate),
            ],
        };

    /// <summary>
    /// Two-row team header used at every width. Each row is a 12-column grid: three badge columns
    /// (wide enough for four-letter provider abbreviations), six name columns that ellipsize, and
    /// the reserved three-column score. Grid cells are computed from the actual header width, so the
    /// score can never be pushed past the card edge.
    /// </summary>
    private static UiGrid TeamScoreLine(GameCenterController controller, bool away, string? preset)
    {
        var name = TeamLabel(controller, away);
        var abbreviation = Abbreviation(controller, away);
        var style = ScoreStyle(preset);
        return new UiGrid
        {
            Key = away ? "as" : "hs",
            Columns = UiValue.Of(HockeyUiPrimitives.TeamGridColumns),
            Rows = UiValue.Of(1),
            Gap = UiSize.FromBasis(0.004),
            Padding = UiSize.None(),
            MainSize = UiSize.FromBasis(style.Height),
            Children =
            [
                new UiStack
                {
                    Key = "badge-cell",
                    ColumnSpan = UiValue.Of(HockeyUiPrimitives.TeamBadgeColumnSpan),
                    Direction = UiComponentDirections.Horizontal,
                    Align = UiComponentAlignments.Center,
                    Justify = UiComponentJustify.Start,
                    Children = [TeamBadge(abbreviation, name, 0.026)],
                },
                new UiStack
                {
                    Key = "name-cell",
                    ColumnSpan = UiValue.Of(HockeyUiPrimitives.TeamNameColumnSpan),
                    Direction = UiComponentDirections.Vertical,
                    Align = UiComponentAlignments.Start,
                    Justify = UiComponentJustify.Center,
                    Children =
                    [
                        new UiTextRun
                        {
                            Key = away ? "a" : "hm",
                            Text = UiText.From(() => TeamLabel(controller, away)),
                            Size = 0.0395,
                            Weight = UiComponentTextWeights.SemiBold,
                            Color = PrimaryText,
                            MaxLines = 1,
                            Wrap = false,
                        },
                    ],
                },
                new UiStack
                {
                    Key = "score-cell",
                    ColumnSpan = UiValue.Of(HockeyUiPrimitives.TeamScoreColumnSpan),
                    Direction = UiComponentDirections.Vertical,
                    Align = UiComponentAlignments.End,
                    Justify = UiComponentJustify.Center,
                    Children =
                    [
                        new UiTextRun
                        {
                            Key = away ? "asc" : "hsc",
                            Text = UiText.From(() => ScorePart(controller, away)),
                            Size = style.ScoreSize,
                            Weight = UiComponentTextWeights.Bold,
                            Color = PrimaryText,
                            Align = UiComponentAlignments.End,
                            MaxLines = 1,
                        },
                    ],
                },
            ],
        };
    }

    private static UiStack TeamBadge(string? abbreviation, string? name, double size) =>
        new()
        {
            Key = "badge",
            MainSize = UiSize.FromBasis(HockeyUiPrimitives.TeamBadgeWidth),
            Background = BadgeBackground,
            Padding = UiSize.FromBasis(0.01),
            Align = UiComponentAlignments.Center,
            Justify = UiComponentJustify.Center,
            Children =
            [
                new UiTextRun
                {
                    Key = "badge-text",
                    Text = HockeyUiPrimitives.Initials(abbreviation, name),
                    Size = size,
                    Weight = UiComponentTextWeights.Bold,
                    Color = PrimaryText,
                    Align = UiComponentAlignments.Center,
                    MaxLines = 1,
                },
            ],
        };

    private static UiTextRun MatchMeta(GameCenterController controller, string? gameDate) =>
        new()
        {
            Key = "stt",
            Text = UiText.From(() =>
            {
                var status = MatchStatus(controller);
                var dateText = controller.SelectedGame?.StartTimeUtc is { } start
                    ? start.ToLocalTime().ToString("MMM d, yyyy", CultureInfo.InvariantCulture)
                    : gameDate;
                return string.IsNullOrWhiteSpace(dateText)
                    ? status
                    : $"{dateText} · {status}";
            }),
            Size = 0.03,
            Color = UiValue.From(() => StatusColor(controller)),
            Wrap = true,
            MaxLines = 2,
        };

    private static UiElement Body(
        GameCenterController controller,
        string layout,
        string sportId,
        string? preset)
    {
        var stats = Stats(controller, preset);
        var notes = Notes(controller, preset);

        if (!string.Equals(layout, "wide", StringComparison.Ordinal))
        {
            // Tablet/phone: one page that scrolls from the full-width timeline down to the
            // statistics and notes. The timeline is never squeezed by a side panel or by the
            // intrinsic height of the sections below it.
            return new UiList
            {
                Key = "bd",
                Fill = true,
                Gap = UiSize.FromBasis(Density(preset, 0.012)),
                Children =
                [
                    Timeline(controller, layout, sportId, fill: false, preset),
                    stats,
                    notes,
                ],
            };
        }

        var timeline = Timeline(controller, layout, sportId, fill: true, preset);
        return new UiStack
        {
            Key = "bd",
            Fill = true,
            Direction = UiComponentDirections.Horizontal,
            Gap = UiSize.FromBasis(Density(preset, 0.014)),
            Children =
            [
                new UiStack
                {
                    Key = "mn",
                    MainSize = UiSize.FromBasis(0.64),
                    Fill = true,
                    Children = [timeline],
                },
                new UiStack
                {
                    Key = "sd",
                    MainSize = UiSize.FromBasis(0.36),
                    Fill = true,
                    Gap = UiSize.FromBasis(Density(preset, 0.012)),
                    Children = [stats, notes],
                },
            ],
        };
    }

    private static UiStack Timeline(
        GameCenterController controller,
        string layout,
        string sportId,
        bool fill,
        string? preset) =>
        new()
        {
            Key = $"tl-{layout}",
            Fill = fill,
            Gap = UiSize.FromBasis(Density(preset, 0.01)),
            Background = SecondaryBackground,
            Padding = UiSize.FromBasis(Density(preset, 0.012)),
            Children =
            [
                SectionLabel("tt", Strings.GameCenter.Timeline()),
                PageRow(controller),
                new UiWhen
                {
                    Key = "te",
                    Condition = () => Snapshot(controller) is { HasEvents: false }
                        && Snapshot(controller)!.Status is GameCenterStatus.Ok or GameCenterStatus.Stale,
                    Content = () => Message("te", Strings.GameCenter.NoEvents()),
                },
                new UiWhen
                {
                    Key = "tr",
                    Condition = () => Snapshot(controller)?.HasEvents == true,
                    Content = () => new UiList
                    {
                        Key = "tll",
                        Fill = fill,
                        Gap = UiSize.FromBasis(
                            Density(
                                preset,
                                string.Equals(layout, "narrow", StringComparison.Ordinal) ? 0.008 : 0.012)),
                        Children =
                        [
                            new UiRepeat<GameCenterEvent>
                            {
                                Key = "ev",
                                Items = UiValue.From<IReadOnlyList<GameCenterEvent>>(
                                    () => PageEvents(controller)),
                                KeySelector = item => item.Order.ToString(CultureInfo.InvariantCulture),
                                Template = (item, _) => string.Equals(layout, "narrow", StringComparison.Ordinal)
                                    ? NarrowEventRow(
                                        item,
                                        sportId,
                                        Snapshot(controller)?.NewestEventId,
                                        Snapshot(controller)?.IsLive == true,
                                        preset)
                                    : EventRow(
                                        item,
                                        sportId,
                                        Snapshot(controller)?.NewestEventId,
                                        Snapshot(controller)?.IsLive == true,
                                        preset),
                            },
                        ],
                    },
                },
            ],
        };

    private static UiStack PageRow(GameCenterController controller) =>
        new()
        {
            Key = "pg",
            Gap = UiSize.FromBasis(0.004),
            Children =
            [
                new UiTextRun
                {
                    Key = "pgt",
                    Text = UiText.From(() => PageLabel(controller)),
                    Size = 0.028,
                    Color = SecondaryText,
                },
                new UiStack
                {
                    Key = "pgb",
                    Direction = UiComponentDirections.Horizontal,
                    Align = UiComponentAlignments.Center,
                    Gap = UiSize.FromBasis(0.008),
                    Children =
                    [
                        new UiWhen
                        {
                            Key = "po",
                            Condition = () => HasOlder(controller),
                            Content = () => PageButton("ob", Strings.GameCenter.Older(), controller.Older),
                        },
                        new UiWhen
                        {
                            Key = "pn",
                            Condition = () => controller.EventPage.Value > 0,
                            Content = () => PageButton("nb", Strings.GameCenter.Newer(), controller.Newer),
                        },
                        new UiWhen
                        {
                            Key = "pl",
                            Condition = () => controller.EventPage.Value > 0,
                            Content = () => PageButton("lb", Strings.GameCenter.Latest(), controller.Latest),
                        },
                    ],
                },
            ],
        };

    private static UiButton PageButton(string key, LocalizedText text, Action action) =>
        new()
        {
            Key = key,
            Background = SecondaryBackground,
            Padding = UiSize.FromBasis(0.012),
            Events = [UiEventHandler.On(UiComponentEvents.Press, action)],
            Children =
            [
                new UiTextRun
                {
                    Key = "pl",
                    Text = text,
                    Size = 0.03,
                    Weight = UiComponentTextWeights.SemiBold,
                    Color = PrimaryText,
                },
            ],
        };

    private static IReadOnlyList<GameCenterEvent> PageEvents(GameCenterController controller)
    {
        var events = Snapshot(controller)?.Events ?? [];
        if (events.Count <= GameCenterController.PageSize)
        {
            return events;
        }

        var (start, end) = PageBounds(controller, events.Count);
        return events.Skip(start).Take(end - start).ToList();
    }

    private static string PageLabel(GameCenterController controller)
    {
        var events = Snapshot(controller)?.Events ?? [];
        if (events.Count == 0)
        {
            return string.Empty;
        }

        var (start, end) = PageBounds(controller, events.Count);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{start + 1}–{end} / {events.Count}");
    }

    private static bool HasOlder(GameCenterController controller)
    {
        var total = Snapshot(controller)?.Events.Count ?? 0;
        return controller.EventPage.Value + 1 < (total + GameCenterController.PageSize - 1) / GameCenterController.PageSize;
    }

    private static (int Start, int End) PageBounds(GameCenterController controller, int count)
    {
        var page = Math.Max(0, controller.EventPage.Value);
        var end = Math.Max(0, count - page * GameCenterController.PageSize);
        var start = Math.Max(0, end - GameCenterController.PageSize);
        return (start, end);
    }

    private static UiStack Stats(GameCenterController controller, string? preset) =>
        new()
        {
            Key = "sts",
            Background = SecondaryBackground,
            Padding = UiSize.FromBasis(Density(preset, 0.012)),
            Gap = UiSize.FromBasis(Density(preset, 0.008)),
            Children =
            [
                SectionLabel("stt", Strings.GameCenter.Stats()),
                new UiWhen
                {
                    Key = "ste",
                    Condition = () => Snapshot(controller)?.Stats.Count is null or 0,
                    Content = () => Message("ste", Strings.GameCenter.NoStats()),
                },
                new UiWhen
                {
                    Key = "str",
                    Condition = () => Snapshot(controller)?.Stats.Count > 0,
                    // This nested responsive decision is made from the statistics panel's own
                    // width: a portrait tablet's full-width panel gets two paired columns, while a
                    // phone or the 36% landscape sidebar stays single column. Only the stats list
                    // is duplicated, keeping the dialog payload within the host limit.
                    Content = () => new UiResponsive
                    {
                        Key = "stl-responsive",
                        Default = SingleColumnStats(controller, preset),
                        Variants =
                        [
                            new UiResponsiveVariant
                            {
                                MinWidth = StatsTwoColumnMinWidth,
                                Content = TwoColumnStats(controller, preset),
                            },
                        ],
                    },
                },
            ],
        };

    private static UiList SingleColumnStats(GameCenterController controller, string? preset) =>
        new()
        {
            Key = "stl",
            Gap = UiSize.FromBasis(Density(preset, 0.006)),
            Children =
            [
                new UiRepeat<GameCenterStat>
                {
                    Key = "sl",
                    Items = UiValue.From<IReadOnlyList<GameCenterStat>>(
                        () => Snapshot(controller)?.Stats ?? []),
                    KeySelector = item => item.Key,
                    Template = (item, _) => StatRow(item, preset: preset),
                },
            ],
        };

    private static UiList TwoColumnStats(GameCenterController controller, string? preset) =>
        new()
        {
            Key = "stl-two",
            Gap = UiSize.FromBasis(Density(preset, 0.006)),
            Children =
            [
                new UiRepeat<StatPair>
                {
                    Key = "sp",
                    Items = UiValue.From<IReadOnlyList<StatPair>>(
                        () => StatPairs(controller)),
                    KeySelector = pair => pair.Key,
                    Template = (pair, _) => StatPairRow(pair, preset),
                },
            ],
        };

    private static UiStack StatPairRow(StatPair pair, string? preset)
    {
        var children = new List<UiElement> { StatRow(pair.First, twoColumn: true, preset) };
        children.Add(pair.Second is null
            ? new UiStack { Key = "empty", Fill = true }
            : StatRow(pair.Second, twoColumn: true, preset));

        return new UiStack
        {
            Key = $"pair-{pair.Key}",
            Direction = UiComponentDirections.Horizontal,
            Gap = UiSize.FromBasis(Density(preset, 0.01)),
            Children = children,
        };
    }

    private static List<StatPair> StatPairs(GameCenterController controller)
    {
        var stats = Snapshot(controller)?.Stats ?? [];
        var pairs = new List<StatPair>((stats.Count + 1) / 2);
        for (var index = 0; index < stats.Count; index += 2)
        {
            pairs.Add(new StatPair(
                index.ToString(CultureInfo.InvariantCulture),
                stats[index],
                index + 1 < stats.Count ? stats[index + 1] : null));
        }

        return pairs;
    }

    private sealed record StatPair(
        string Key,
        GameCenterStat First,
        GameCenterStat? Second);

    private static UiStack Notes(GameCenterController controller, string? preset) =>
        new()
        {
            Key = "nt",
            Background = SecondaryBackground,
            Padding = UiSize.FromBasis(Density(preset, 0.012)),
            Gap = UiSize.FromBasis(Density(preset, 0.006)),
            Children =
            [
                SectionLabel("ntt", Strings.GameCenter.Notes()),
                new UiRepeat<string>
                {
                    Key = "nl",
                    Items = UiValue.From<IReadOnlyList<string>>(
                        () => Snapshot(controller)?.Notes ?? []),
                    KeySelector = item => item.GetHashCode().ToString("x", CultureInfo.InvariantCulture),
                    Template = (item, _) => new UiTextRun
                    {
                        Key = $"n{item.GetHashCode().ToString("x", CultureInfo.InvariantCulture)}",
                        Text = item,
                        Size = 0.028,
                        Color = MutedText,
                        Wrap = true,
                    },
                },
                new UiTextRun
                {
                    Key = "at",
                    Text = UiText.From(() => Snapshot(controller)?.Attribution ?? string.Empty),
                    Size = 0.026,
                    Color = MutedText,
                    Wrap = true,
                },
            ],
        };

    /// <summary>
    /// Narrow Game Center events keep the compact row on small dialogs and switch to the full-width
    /// tablet card when the event row itself is wide enough. The decision uses the event row's own
    /// width, not a device name.
    /// </summary>
    private static UiResponsive NarrowEventRow(
        GameCenterEvent item,
        string sportId,
        string? newestId,
        bool isLive,
        string? preset) =>
        new UiResponsive
        {
            Key = $"er-{item.Order.ToString(CultureInfo.InvariantCulture)}",
            Default = EventRow(item, sportId, newestId, isLive, preset),
            Variants =
            [
                new UiResponsiveVariant
                {
                    MinWidth = TabletEventCardMinWidth,
                    Content = TabletEventRow(item, sportId, newestId, isLive, preset),
                },
            ],
        };

    /// <summary>
    /// Tablet event: a timeline gutter with a connecting line and marker, then a card whose three
    /// columns are the event time, the event identity and the player/detail block.
    /// </summary>
    private static UiStack TabletEventRow(
        GameCenterEvent item,
        string sportId,
        string? newestId,
        bool isLive,
        string? preset)
    {
        var latest = isLive && string.Equals(item.EventId, newestId, StringComparison.Ordinal);
        var marker = item.IsNew ? "NEW" : latest ? "LATEST" : null;

        return new UiStack
        {
            Key = $"te{item.Order.ToString(CultureInfo.InvariantCulture)}",
            Direction = UiComponentDirections.Horizontal,
            Gap = UiSize.FromBasis(0),
            Children =
            [
                TimelineGutter(item, latest),
                new UiStack
                {
                    Key = "tc",
                    Fill = true,
                    Background = item.IsNew
                        ? NewBackground
                        : latest
                            ? LatestBackground
                            : RowBackground,
                    Padding = UiSize.FromBasis(Density(preset, 0.012)),
                    Gap = UiSize.FromBasis(Density(preset, 0.008)),
                    Direction = UiComponentDirections.Horizontal,
                    Align = UiComponentAlignments.Start,
                    Children =
                    [
                        TabletTimeColumn(item),
                        TabletTypeColumn(item, sportId, marker, latest),
                        TabletDetailsColumn(item, sportId),
                    ],
                },
            ],
        };
    }

    private static UiStack TimelineGutter(GameCenterEvent item, bool latest) =>
        new()
        {
            Key = "tg",
            MainSize = UiSize.FromParent(0.055),
            Fill = true,
            Align = UiComponentAlignments.Center,
            Gap = UiSize.FromBasis(0),
            Children =
            [
                TimelineLineSegment("glt"),
                new UiTextRun
                {
                    Key = "dot",
                    Text = "●",
                    Size = 0.028,
                    Color = RailColor(item, latest),
                    Align = UiComponentAlignments.Center,
                    MaxLines = 1,
                },
                TimelineLineSegment("glb"),
            ],
        };

    private static UiStack TimelineLineSegment(string key) =>
        new()
        {
            Key = key,
            Fill = true,
            Background = TimelineLine,
            Align = UiComponentAlignments.Center,
            Children =
            [
                new UiTextRun
                {
                    Key = "ln",
                    Text = "\u00A0",
                    Size = 0.012,
                    MaxLines = 1,
                },
            ],
        };

    private static UiStack TabletTimeColumn(GameCenterEvent item) =>
        new()
        {
            Key = "tm",
            MainSize = UiSize.FromParent(0.15),
            Gap = UiSize.FromBasis(0.002),
            Children =
            [
                new UiTextRun
                {
                    Key = "tp",
                    Text = item.Period ?? string.Empty,
                    Size = 0.024,
                    Color = SecondaryText,
                    Wrap = true,
                    MaxLines = 2,
                },
                new UiTextRun
                {
                    Key = "tcl",
                    Text = item.Clock ?? string.Empty,
                    Size = 0.034,
                    Weight = UiComponentTextWeights.Bold,
                    Color = PrimaryText,
                    MaxLines = 1,
                },
            ],
        };

    private static UiStack TabletTypeColumn(
        GameCenterEvent item,
        string sportId,
        string? marker,
        bool latest)
    {
        var children = new List<UiElement>
        {
            new UiStack
            {
                Key = "pill",
                Background = KindPillBackground(item),
                Padding = UiSize.FromBasis(0.008),
                Align = UiComponentAlignments.Center,
                Justify = UiComponentJustify.Center,
                Children =
                [
                    new UiTextRun
                    {
                        Key = "pt",
                        Text = EventKindLabel(item, sportId),
                        Size = 0.03,
                        Weight = UiComponentTextWeights.Bold,
                        Color = KindPillText(item),
                        Align = UiComponentAlignments.Center,
                        MaxLines = 1,
                    },
                ],
            },
        };

        var qualifier = EventQualifier(item);
        if (qualifier is not null)
        {
            children.Add(new UiTextRun
            {
                Key = "q",
                Text = qualifier,
                Size = 0.024,
                Color = SecondaryText,
                Wrap = true,
                MaxLines = 2,
            });
        }

        if (marker is not null)
        {
            children.Add(new UiTextRun
            {
                Key = "mk",
                Text = marker,
                Size = 0.022,
                Weight = UiComponentTextWeights.Bold,
                Color = latest ? LiveAccent : WarningAccent,
                Align = UiComponentAlignments.Center,
                MaxLines = 1,
            });
        }

        return new UiStack
        {
            Key = "ty",
            MainSize = UiSize.FromParent(0.17),
            Gap = UiSize.FromBasis(0.004),
            Children = children,
        };
    }

    private static UiStack TabletDetailsColumn(
        GameCenterEvent item,
        string sportId)
    {
        var top = new List<UiElement>
        {
            new UiTextRun
            {
                Key = "pl",
                Text = $"{PlayerLabel(item, sportId)}: {item.Player ?? "Not provided"}",
                Size = 0.032,
                Weight = UiComponentTextWeights.SemiBold,
                Color = PrimaryText,
                Fill = true,
                Wrap = true,
                MaxLines = 2,
            },
        };

        if (!string.IsNullOrWhiteSpace(item.ScoreAfter))
        {
            top.Add(ScoreBadge(item.ScoreAfter, UiSize.FromBasis(0.18)));
        }

        var children = new List<UiElement>
        {
            new UiStack
            {
                Key = "top",
                Direction = UiComponentDirections.Horizontal,
                Align = UiComponentAlignments.Center,
                Gap = UiSize.FromBasis(0.008),
                Children = top,
            },
        };

        var assists = AssistsLine(item);
        if (assists.Length > 0)
        {
            children.Add(DetailText("as", assists));
        }

        var details = DetailParts(item);
        if (details.Length > 0)
        {
            children.Add(DetailText("dd", details));
        }

        return new UiStack
        {
            Key = "dt",
            Fill = true,
            Gap = UiSize.FromBasis(0.004),
            Children = children,
        };
    }

    private static string DetailParts(GameCenterEvent item)
    {
        var parts = new List<string>(4);
        if (!string.IsNullOrWhiteSpace(item.Description))
        {
            parts.Add(item.Description);
        }

        foreach (var detail in item.Details)
        {
            parts.Add($"{detail.Label}: {detail.Value}");
        }

        return string.Join(" · ", parts);
    }

    private static string KindPillBackground(GameCenterEvent item) =>
        item.Kind switch
        {
            GameCenterEventKind.Penalty or GameCenterEventKind.Card => PenaltyPillBackground,
            GameCenterEventKind.Substitution => NeutralPillBackground,
            _ => GoalPillBackground,
        };

    private static string KindPillText(GameCenterEvent item) =>
        item.Kind switch
        {
            GameCenterEventKind.Penalty or GameCenterEventKind.Card => PenaltyPillText,
            GameCenterEventKind.Substitution => NeutralPillText,
            _ => GoalPillText,
        };

    private static string? EventQualifier(GameCenterEvent item)
    {
        var type = item.EventType?.Trim();
        if (string.IsNullOrWhiteSpace(type)
            || string.Equals(type, "Goal", StringComparison.OrdinalIgnoreCase)
            || string.Equals(type, "Penalty", StringComparison.OrdinalIgnoreCase)
            || string.Equals(type, "Score", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return type;
    }

    private static UiStack EventRow(
        GameCenterEvent item,
        string sportId,
        string? newestId,
        bool isLive,
        string? preset)
    {
        var latest = isLive && string.Equals(item.EventId, newestId, StringComparison.Ordinal);
        var meta = Join(item.Period, item.Clock, item.EventType);
        var marker = item.IsNew ? "NEW" : latest ? "LATEST" : null;

        var titleChildren = new List<UiElement>
        {
            new UiTextRun
            {
                Key = "et",
                Text = $"{EventKindLabel(item, sportId)} — {item.Team ?? "Team not provided"}",
                Size = 0.0395,
                Weight = UiComponentTextWeights.Bold,
                Color = PrimaryText,
                Fill = true,
                Wrap = true,
                MaxLines = 2,
            },
        };
        if (!string.IsNullOrWhiteSpace(item.ScoreAfter))
        {
            titleChildren.Add(ScoreBadge(item.ScoreAfter, UiSize.FromBasis(0.18)));
        }

        var contentChildren = new List<UiElement>
        {
            new UiStack
            {
                Key = "et-row",
                Direction = UiComponentDirections.Horizontal,
                Align = UiComponentAlignments.Center,
                Gap = UiSize.FromBasis(0.008),
                Children = titleChildren,
            },
        };

        if (meta.Length > 0 || marker is not null)
        {
            contentChildren.Add(MetaRow(meta, marker, latest));
        }

        contentChildren.Add(new UiTextRun
        {
            Key = "ep",
            Text = $"{PlayerLabel(item, sportId)}: {item.Player ?? "Not provided"}",
            Size = 0.034,
            Weight = UiComponentTextWeights.Medium,
            Color = PrimaryText,
            Wrap = true,
            MaxLines = 2,
        });

        var assists = AssistsLine(item);
        if (assists.Length > 0)
        {
            contentChildren.Add(DetailText("ea", assists));
        }

        var details = new List<string>();
        if (!string.IsNullOrWhiteSpace(item.Description))
        {
            details.Add(item.Description);
        }

        foreach (var detail in item.Details)
        {
            details.Add($"{detail.Label}: {detail.Value}");
        }

        if (details.Count > 0)
        {
            contentChildren.Add(DetailText("ed", string.Join(" · ", details)));
        }

        return new UiStack
        {
            Key = $"e{item.Order.ToString(CultureInfo.InvariantCulture)}",
            Background = item.IsNew
                ? NewBackground
                : latest
                    ? LatestBackground
                    : RowBackground,
            Direction = UiComponentDirections.Horizontal,
            Padding = UiSize.FromBasis(Density(preset, 0.012)),
            Gap = UiSize.FromBasis(Density(preset, 0.01)),
            Children =
            [
                new UiStack
                {
                    Key = "rail",
                    MainSize = UiSize.FromBasis(0.006),
                    Background = RailColor(item, latest),
                    Fill = true,
                },
                new UiStack
                {
                    Key = "ec",
                    Fill = true,
                    Gap = UiSize.FromBasis(0.006),
                    Children = contentChildren,
                },
            ],
        };
    }

    private static UiStack MetaRow(string meta, string? marker, bool latest)
    {
        var children = new List<UiElement>
        {
            new UiTextRun
            {
                Key = "em",
                Text = meta,
                Size = 0.028,
                Color = SecondaryText,
                RowWeight = 1,
                Wrap = true,
                MaxLines = 2,
            },
        };

        if (marker is not null)
        {
            children.Add(new UiTextRun
            {
                Key = "mk",
                Text = marker,
                Size = 0.026,
                Weight = UiComponentTextWeights.Bold,
                Color = latest ? LiveAccent : WarningAccent,
                Align = UiComponentAlignments.End,
                MaxLines = 1,
            });
        }

        return new UiStack
        {
            Key = "em-row",
            Direction = UiComponentDirections.Horizontal,
            Align = UiComponentAlignments.Center,
            Gap = UiSize.FromBasis(0.008),
            Children = children,
        };
    }

    private static UiStack ScoreBadge(string score, UiSize mainSize) =>
        new()
        {
            Key = "scb",
            MainSize = mainSize,
            Background = ScoreBadgeBackground,
            Padding = UiSize.FromBasis(0.008),
            Align = UiComponentAlignments.Center,
            Justify = UiComponentJustify.Center,
            Children =
            [
                new UiTextRun
                {
                    Key = "scb-text",
                    Text = score,
                    Size = 0.036,
                    Weight = UiComponentTextWeights.Bold,
                    Color = PrimaryText,
                    Align = UiComponentAlignments.Center,
                    MaxLines = 1,
                },
            ],
        };

    private static string AssistsLine(GameCenterEvent item)
    {
        var assists = new List<string>(2);
        if (!string.IsNullOrWhiteSpace(item.PrimaryAssist))
        {
            assists.Add($"Assist: {item.PrimaryAssist}");
        }

        if (!string.IsNullOrWhiteSpace(item.SecondaryAssist))
        {
            assists.Add($"Assist: {item.SecondaryAssist}");
        }

        return string.Join(" · ", assists);
    }

    private static string RailColor(GameCenterEvent item, bool latest)
    {
        if (latest)
        {
            return LiveAccent;
        }

        return item.Kind switch
        {
            GameCenterEventKind.Penalty or GameCenterEventKind.Card => WarningAccent,
            GameCenterEventKind.Substitution => "#475569",
            _ => "#2f6f5e",
        };
    }

    private static UiTextRun DetailText(string key, string text) =>
        new()
        {
            Key = key,
            Text = text,
            Size = 0.028,
            Color = SecondaryText,
            Wrap = true,
        };

    private static UiStack StatRow(
        GameCenterStat item,
        bool twoColumn = false,
        string? preset = null)
    {
        var text = item.Player is null
            ? item.Line
            : string.IsNullOrWhiteSpace(item.Team)
                ? $"{item.Player}: {item.Line}"
                : $"{item.Player} ({item.Team}): {item.Line}";

        return new UiStack
        {
            Key = $"s{item.Key}",
            Background = RowBackground,
            Padding = UiSize.FromBasis(Density(preset, 0.01)),
            // In two-column mode both cells fill and share the statistics panel's actual width, so
            // wrapped text stays inside the card. Single-column rows keep their natural width.
            Fill = twoColumn,
            Children =
            [
                new UiTextRun
                {
                    Key = "sln",
                    Text = text,
                    Size = 0.03,
                    Color = SecondaryText,
                    Wrap = true,
                },
            ],
        };
    }

    private static UiTextRun SectionLabel(string key, LocalizedText text) =>
        new()
        {
            Key = key,
            Text = text,
            Size = 0.032,
            Weight = UiComponentTextWeights.SemiBold,
            Color = SecondaryText,
        };

    private static UiTextRun Message(string key, LocalizedText text) =>
        new()
        {
            Key = key,
            Text = text,
            Size = 0.042,
            Color = SecondaryText,
            Align = UiComponentAlignments.Center,
            Wrap = true,
        };

    private static UiStack Unavailable(GameCenterController controller) =>
        new()
        {
            Key = "uc",
            Gap = UiSize.FromBasis(0.004),
            Children =
            [
                Message("u", Strings.GameCenter.Unavailable()),
                new UiTextRun
                {
                    Key = "ud",
                    Text = UiText.From(() => Snapshot(controller)?.ErrorMessage ?? string.Empty),
                    Size = 0.028,
                    Color = MutedText,
                    Wrap = true,
                },
            ],
        };

    private static string PlayerLabel(GameCenterEvent item, string sportId) =>
        item.Kind switch
        {
            GameCenterEventKind.Penalty => "Penalty to",
            GameCenterEventKind.Card => "Player",
            GameCenterEventKind.Substitution => "Player",
            _ when string.Equals(sportId, SportsIds.Mlb, StringComparison.Ordinal) => "Batter",
            _ => "Scorer",
        };

    private static string EventKindLabel(GameCenterEvent item, string sportId) =>
        item.Kind switch
        {
            GameCenterEventKind.Penalty => "PENALTY",
            GameCenterEventKind.Card => "CARD",
            GameCenterEventKind.Substitution => "SUBSTITUTION",
            _ => string.Equals(sportId, SportsIds.Nhl, StringComparison.Ordinal)
                || string.Equals(sportId, SportsIds.Soccer, StringComparison.Ordinal)
                    ? "GOAL"
                    : "SCORE",
        };

    private static string TeamLabel(GameCenterController controller, bool away)
    {
        var value = Snapshot(controller);
        return away
            ? value?.AwayName ?? value?.AwayAbbreviation ?? "Away"
            : value?.HomeName ?? value?.HomeAbbreviation ?? "Home";
    }

    private static string? Abbreviation(GameCenterController controller, bool away)
    {
        var selected = away
            ? controller.SelectedAwayAbbreviation
            : controller.SelectedHomeAbbreviation;
        if (!string.IsNullOrWhiteSpace(selected))
        {
            return selected;
        }

        var value = Snapshot(controller);
        return away ? value?.AwayAbbreviation : value?.HomeAbbreviation;
    }

    private static string ScorePart(GameCenterController controller, bool away)
    {
        var value = Snapshot(controller);
        var score = away ? value?.AwayScore : value?.HomeScore;
        return score?.ToString(CultureInfo.InvariantCulture) ?? "–";
    }

    private static string MatchStatus(GameCenterController controller)
    {
        var value = Snapshot(controller);
        if (value is null)
        {
            return "Loading game details…";
        }

        var status = value.StatusLine ?? (value.IsFinal ? "Final" : value.IsLive ? "Live" : "Scheduled");
        return value.Status == GameCenterStatus.Stale
            ? $"{status} · stale"
            : status;
    }

    private static string StatusColor(GameCenterController controller)
    {
        var value = Snapshot(controller);
        return value?.IsLive == true
            ? LiveAccent
            : value?.Status == GameCenterStatus.Stale
                ? WarningAccent
                : SecondaryText;
    }

    private static GameCenterSnapshot? Snapshot(GameCenterController controller)
    {
        var detail = controller.Detail?.Value;
        if (detail is null)
        {
            return null;
        }

        var game = controller.SelectedGame;
        if (game is null)
        {
            return detail;
        }

        var useGameState = !detail.HasEvents
            && (detail.Status is GameCenterStatus.Loading or GameCenterStatus.Unavailable
                || (!detail.IsLive && !detail.IsFinal && !detail.IsScheduled));

        return detail with
        {
            AwayName = string.IsNullOrWhiteSpace(detail.AwayName) ? game.AwayName : detail.AwayName,
            HomeName = string.IsNullOrWhiteSpace(detail.HomeName) ? game.HomeName : detail.HomeName,
            AwayAbbreviation = detail.AwayAbbreviation ?? game.AwayAbbreviation,
            HomeAbbreviation = detail.HomeAbbreviation ?? game.HomeAbbreviation,
            AwayScore = detail.AwayScore ?? game.AwayScore,
            HomeScore = detail.HomeScore ?? game.HomeScore,
            StatusLine = detail.StatusLine ?? game.StatusLine,
            StatusText = detail.StatusText ?? game.StatusText,
            Period = detail.Period ?? game.Period,
            Clock = detail.Clock ?? game.Clock,
            IsLive = detail.IsLive || (useGameState && game.IsLive),
            IsFinal = detail.IsFinal || (useGameState && game.IsFinal),
            IsScheduled = detail.IsScheduled || (useGameState && game.IsScheduled),
        };
    }

    private static string Join(params string?[] values)
    {
        var parts = values.Where(value => !string.IsNullOrWhiteSpace(value)).ToArray();
        return parts.Length == 0 ? string.Empty : string.Join(" · ", parts);
    }
}
