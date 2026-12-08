using System.Globalization;
using HockeyLiveScores.Sports;
using MacroDeck.Localization;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Model.Events;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// Provider names and disclosures shown by the compact source view. The catalogue is derived from the
/// actual provider clients: NHL and MLB are the leagues' own endpoints, ESPN is an undocumented
/// third-party endpoint, and Soccer uses OpenLigaDB under ODbL. Nothing here grants endorsement.
/// </summary>
internal static class SportSourceInfo
{
    private const string PrimaryText = "#f8fafc";
    private const string SecondaryText = "#94a3b8";
    private const string MutedText = "#64748b";
    private const string PanelBackground = "#0d1a2b";
    private const string ChipBackground = "#15263d";
    private const string LiveAccent = "#4ade80";
    private const string WarningAccent = "#fbbf24";

    internal sealed record SportDataSource(
        string SportId,
        string SportLabel,
        string ProviderName,
        string Disclosure,
        string Endpoint,
        string? Attribution,
        string Accent,
        string? AttributionShort = null);

    private static readonly Dictionary<string, SportDataSource> Sources =
        new(StringComparer.Ordinal)
        {
            [SportsIds.Nhl] = new(
                SportsIds.Nhl,
                "NHL",
                "NHL Stats API",
                "Official NHL data source.",
                "https://api-web.nhle.com/v1/",
                null,
                "#93c5fd"),
            [SportsIds.Nba] = new(
                SportsIds.Nba,
                "NBA",
                "ESPN data services",
                "Third-party ESPN data service; the endpoint is undocumented and is not an official public developer API.",
                "https://site.api.espn.com/apis/site/v2/sports/basketball/nba/",
                null,
                "#fbbf24"),
            [SportsIds.Mlb] = new(
                SportsIds.Mlb,
                "MLB",
                "MLB Stats API",
                "Official MLB data source.",
                "https://statsapi.mlb.com/api/v1/",
                null,
                "#f87171"),
            [SportsIds.Soccer] = new(
                SportsIds.Soccer,
                "Soccer",
                "OpenLigaDB",
                "OpenLigaDB data source.",
                "https://api.openligadb.de/",
                "Data from OpenLigaDB (www.openligadb.de), licensed under ODbL 1.0. "
                    + "ODbL covers the database data only; club names, crests, logos and other "
                    + "artwork are not licensed under ODbL and are not displayed or redistributed "
                    + "by this plugin.",
                "#4ade80",
                "OpenLigaDB data under ODbL 1.0 (data only; artwork excluded)."),
        };

    public static SportDataSource For(string sportId) =>
        Sources.TryGetValue(sportId, out var source)
            ? source
            : new SportDataSource(
                sportId,
                sportId.ToUpperInvariant(),
                "Unknown provider",
                "No approved data provider is registered for this sport.",
                string.Empty,
                null,
                SecondaryText);

    public static string StatusLine(SportsScoreboardSnapshot snapshot)
    {
        var status = snapshot.Status switch
        {
            SportsDataStatus.Loading => HockeyConfigText.Resolve(Strings.Source.StatusLoading()),
            SportsDataStatus.Unavailable => HockeyConfigText.Resolve(Strings.Source.StatusUnavailable()),
            SportsDataStatus.Stale => HockeyConfigText.Resolve(Strings.Source.StatusStale()),
            _ => snapshot.LiveCount > 0
                ? HockeyConfigText.Resolve(Strings.Source.StatusLive())
                : HockeyConfigText.Resolve(Strings.Source.StatusOk()),
        };

        return snapshot.ObservedAtUtc is { } observed
            ? string.Format(
                CultureInfo.CurrentCulture,
                HockeyConfigText.Resolve(Strings.Source.LastRefresh()),
                status,
                observed.ToLocalTime().ToString("HH:mm", CultureInfo.CurrentCulture))
            : status;
    }

    public static string StatusColor(SportsScoreboardSnapshot snapshot) =>
        snapshot.Status switch
        {
            SportsDataStatus.Unavailable or SportsDataStatus.Stale => WarningAccent,
            SportsDataStatus.Loading => SecondaryText,
            _ when snapshot.LiveCount > 0 => LiveAccent,
            _ => SecondaryText,
        };

    public static UiImage? Icon(SportArtwork artwork, string sportId, double size)
    {
        ArgumentNullException.ThrowIfNull(artwork);
        var resource = artwork.For(sportId);
        return resource is null
            ? null
            : new UiImage
            {
                Key = $"sport-icon-{sportId}",
                Source = UiValue.Of(resource),
                Size = size,
            };
    }

    public static UiButton ToggleButton(Action toggle)
    {
        ArgumentNullException.ThrowIfNull(toggle);
        return new UiButton
        {
            Key = "si-btn",
            Background = "transparent",
            Padding = 0.012,
            Events = [UiEventHandler.On(UiComponentEvents.Press, toggle)],
            Children =
            [
                new UiIcon
                {
                    Key = "si-ic",
                    Icon = UiIcons.Info,
                    Size = 0.055,
                    Color = SecondaryText,
                },
            ],
        };
    }

    /// <summary>
    /// The compact source panel. It replaces the score body while open rather than covering it with a
    /// layer, so it works on every reader that understands <c>ui-when</c>. The small variant keeps the
    /// provider, disclosure and close action; wider surfaces add the endpoint and the full ODbL note.
    /// </summary>
    public static UiResponsive BuildPanel(
        Func<SportsScoreboardSnapshot> snapshot,
        string sportId,
        SportArtwork artwork,
        Action close,
        string layoutKey)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(artwork);
        ArgumentNullException.ThrowIfNull(close);

        var source = For(sportId);
        return new UiResponsive
        {
            Key = $"s-{layoutKey}",
            Fill = true,
            Default = Panel(source, snapshot, artwork, close, layoutKey, compact: true),
            Variants =
            [
                new UiResponsiveVariant
                {
                    MinWidth = 2,
                    Content = Panel(source, snapshot, artwork, close, layoutKey, compact: false),
                },
            ],
        };
    }

    private static UiStack Panel(
        SportDataSource source,
        Func<SportsScoreboardSnapshot> snapshot,
        SportArtwork artwork,
        Action close,
        string layoutKey,
        bool compact)
    {
        var panelKey = compact ? $"{layoutKey}-compact" : $"{layoutKey}-full";
        return new()
        {
            Key = $"sp-{panelKey}",
            Background = PanelBackground,
            Padding = UiSize.FromBasis(compact ? 0.014 : 0.016),
            Gap = UiSize.FromBasis(compact ? 0.008 : 0.01),
            Overflow = UiComponentOverflows.Shrink,
            Children =
            [
                Header(source, artwork, close, panelKey, compact),
                new UiTextRun
                {
                    Key = "src-provider",
                    Text = source.ProviderName,
                    Size = 0.044,
                    Weight = UiComponentTextWeights.SemiBold,
                    Color = PrimaryText,
                    MaxLines = 2,
                },
                new UiTextRun
                {
                    Key = "src-disclosure",
                    Text = source.Disclosure,
                    Size = 0.03,
                    Color = SecondaryText,
                    Wrap = true,
                    MaxLines = 5,
                },
                .. EndpointLine(source, compact),
                .. CompactAttribution(source, compact),
                .. (compact ? Array.Empty<UiElement>() : FullAttribution(source)),
                new UiTextRun
                {
                    Key = "src-status",
                    Text = UiText.From(() => StatusLine(snapshot())),
                    Size = 0.028,
                    Color = UiValue.From(() => StatusColor(snapshot())),
                    Wrap = true,
                    MaxLines = 2,
                },
                new UiTextRun
                {
                    Key = "src-no-endorsement",
                    Text = Strings.Source.NoEndorsement(),
                    Size = 0.024,
                    Color = MutedText,
                    Wrap = true,
                    MaxLines = 2,
                },
            ],
        };
    }

    private static IEnumerable<UiElement> CompactAttribution(
        SportDataSource source,
        bool compact)
    {
        if (!compact || string.IsNullOrWhiteSpace(source.AttributionShort))
        {
            yield break;
        }

        yield return new UiTextRun
        {
            Key = "src-attr-short",
            Text = source.AttributionShort,
            Size = 0.026,
            Color = SecondaryText,
            Wrap = true,
            MaxLines = 2,
        };
    }

    private static IEnumerable<UiElement> EndpointLine(
        SportDataSource source,
        bool compact)
    {
        yield return new UiTextRun
        {
            Key = "src-endpoint",
            Text = $"{HockeyConfigText.Resolve(Strings.Source.Endpoint())}: {source.Endpoint}",
            Size = compact ? 0.026 : 0.024,
            Color = MutedText,
            Wrap = true,
            MaxLines = 2,
        };
    }

    private static IEnumerable<UiElement> FullAttribution(SportDataSource source)
    {
        if (string.IsNullOrWhiteSpace(source.Attribution))
        {
            yield break;
        }

        yield return new UiTextRun
        {
            Key = "src-attribution",
            Text = source.Attribution,
            Size = 0.024,
            Color = SecondaryText,
            Wrap = true,
            MaxLines = 4,
        };
    }

    private static UiStack Header(
        SportDataSource source,
        SportArtwork artwork,
        Action close,
        string layoutKey,
        bool compact)
    {
        var children = new List<UiElement>();
        if (Icon(artwork, source.SportId, compact ? 0.065 : 0.075) is { } icon)
        {
            children.Add(icon with { Key = "si" });
        }

        children.Add(new UiTextRun
        {
            Key = "st",
            Text = Strings.Source.Title(),
            Size = compact ? 0.04 : 0.044,
            Weight = UiComponentTextWeights.Bold,
            Color = PrimaryText,
            MaxLines = 1,
        });

        return new UiStack
        {
            Key = "sh",
            Direction = UiComponentDirections.Horizontal,
            Justify = UiComponentJustify.SpaceBetween,
            Align = UiComponentAlignments.Center,
            Gap = UiSize.FromBasis(0.008),
            Children =
            [
                new UiStack
                {
                    Key = "shl",
                    Direction = UiComponentDirections.Horizontal,
                    Align = UiComponentAlignments.Center,
                    Gap = UiSize.FromBasis(0.008),
                    Children = children,
                },
                CloseButton(close, compact),
            ],
        };
    }

    private static UiButton CloseButton(Action close, bool compact) =>
        new()
        {
            Key = "sc",
            Background = ChipBackground,
            Padding = UiSize.FromBasis(compact ? 0.012 : 0.014),
            Events = [UiEventHandler.On(UiComponentEvents.Press, close)],
            Children =
            [
                new UiTextRun
                {
                    Key = "scl",
                    Text = Strings.Source.Close(),
                    Size = 0.03,
                    Color = PrimaryText,
                    MaxLines = 1,
                },
            ],
        };
}
