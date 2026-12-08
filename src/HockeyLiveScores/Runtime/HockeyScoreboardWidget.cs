using System.Globalization;
using System.Text.Json;
using HockeyLiveScores.Nhl;
using HockeyLiveScores.Sports;
using HockeyLiveScores.Nhl.Models;
using MacroDeck.Localization;
using MacroDeck.Sdk.Ui;
using MacroDeck.Sdk.Widgets;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Config.Options;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Model.Events;
using MacroDeck.Ui.Model.Nodes;
using MacroDeck.Ui.Model.Patches;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Widgets;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// The custom Sports Scoreboard widget: one shared daily scoreboard, a per-widget team filter and
/// responsive layouts for small, medium and large tiles. The view reads only the shared cached state;
/// no UI method performs HTTP.
/// </summary>
public sealed class HockeyScoreboardWidget : IWidgetTypeProvider, IUiProvider
{
    private const string LocalWidgetId = "scoreboard";
    internal const string TeamKey = "team";
    internal const string SportsCenterViewId = "sports-center";
    internal const string ModalWidgetIdKey = "widgetId";
    private const string WidgetTypePrefix = "com.example.hockey-live-scores";

    private const string Background = "#0b1220";
    private const string RowBackground = "#111c2f";
    private const string PrimaryText = "#f8fafc";
    private const string SecondaryText = "#94a3b8";
    private const string MutedText = "#64748b";
    private const string LiveAccent = "#4ade80";
    private const string ScheduledAccent = "#93c5fd";
    private const string FinalAccent = "#cbd5e1";
    private const string WarningAccent = "#fbbf24";

    private static readonly IReadOnlyList<UiOption> TeamOptions = BuildTeamOptions();
    private static string SportName(string sportId) =>
        sportId switch
        {
            SportsIds.Nba => "NBA",
            SportsIds.Mlb => "MLB",
            SportsIds.Soccer => "SOCCER",
            _ => "NHL",
        };

    private static string TeamName(string sportId, string abbreviation) =>
        SportsCatalog.TeamsFor(sportId)
            .FirstOrDefault(team => string.Equals(
                team.Abbreviation,
                abbreviation,
                StringComparison.Ordinal))?.Name
        ?? abbreviation;

    private static readonly WidgetTypeDescriptor Descriptor = new(
        LocalWidgetId,
        Strings.Widget.Name(),
        Strings.Widget.Description(),
        DefaultData: HockeyScoreboardConfiguration.DefaultData,
        DataSchema: HockeyScoreboardConfiguration.DataSchema,
        HasConfiguration: true)
    {
        DefaultShortPressAction = new WidgetDefaultAction(SportsCenterAction.ActionId),
    };

    private readonly SportsRegistry _registry;
    private readonly TimeProvider _timeProvider;
    private readonly object _artworkLock = new();
    private IWidgetApi? _hostWidgets;
    private string? _qualifiedWidgetTypeId;
    private IUiResourceRegistry? _uiResources;
    private Task? _artworkTask;
    private SportArtwork _artwork = SportArtwork.Empty;

    public HockeyScoreboardWidget(IHockeyScoreboardService hockeyService, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(hockeyService);
        if (hockeyService is not ISportsScoreboardService sportsService)
        {
            throw new ArgumentException(
                "The scoreboard service must implement the shared sports provider contract.",
                nameof(hockeyService));
        }

        _registry = new SportsRegistry([sportsService]);
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public HockeyScoreboardWidget(SportsRegistry registry, TimeProvider? timeProvider = null)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    private ISportsScoreboardService ProviderFor(HockeyScoreboardConfiguration configuration) =>
        _registry.Get(configuration.SportId);

    public string ProviderName => "Sports Scoreboard";

    public IReadOnlyList<UiSurfaceDeclaration> Surfaces { get; } =
    [
        new() { Kind = UiSurfaceKinds.Widget, SessionMode = UiSessionModes.Shared },
        new() { Kind = UiSurfaceKinds.Preview, SessionMode = UiSessionModes.Shared },
        new() { Kind = UiSurfaceKinds.Config, SessionMode = UiSessionModes.Exclusive },
        new() { Kind = UiSurfaceKinds.Dialog, SessionMode = UiSessionModes.Exclusive },
    ];

    public Task InitializeAsync(
        IWidgetTypeProviderContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        return RegisterAsync(context, cancellationToken);
    }

    public IReadOnlyList<WidgetTypeDescriptor> GetWidgetTypes() => [Descriptor];

    private async Task RegisterAsync(
        IWidgetTypeProviderContext context,
        CancellationToken cancellationToken)
    {
        var registration = await context
            .RegisterWidgetTypeAsync(Descriptor, cancellationToken)
            .ConfigureAwait(false);
        _qualifiedWidgetTypeId = registration.WidgetTypeId;
    }

    /// <summary>
    /// Captures the host widget API during integration initialization. The default short-press action
    /// uses it to read the originating widget's own team without touching its stored configuration.
    /// </summary>
    public void AttachHostWidgets(IWidgetApi widgets)
    {
        _hostWidgets = widgets ?? throw new ArgumentNullException(nameof(widgets));
    }

    /// <summary>
    /// Gives the widget the host's UI resource registry. Registration is lazy and happens once per
    /// plugin session; a host that cannot register resources keeps the text-only layout.
    /// </summary>
    public void AttachUiResources(IUiResourceRegistry resources)
    {
        _uiResources = resources ?? throw new ArgumentNullException(nameof(resources));
    }

    public Task PrepareArtworkAsync()
    {
        if (_uiResources is null)
        {
            return Task.CompletedTask;
        }

        lock (_artworkLock)
        {
            _artworkTask ??= RegisterArtworkAsync(_uiResources);
        }

        return _artworkTask;
    }

    public IReadOnlyList<string> ArtworkErrors => _artwork.Errors;

    private async Task RegisterArtworkAsync(IUiResourceRegistry resources)
    {
        try
        {
            _artwork = await SportArtwork
                .RegisterAsync(resources, CancellationToken.None)
                .ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is UiResourceException
            or ArgumentException
            or NotSupportedException)
        {
            _artwork = SportArtwork.Empty;
        }
    }

    public async Task<string> ReadWidgetTeamAsync(
        string widgetId,
        CancellationToken cancellationToken)
    {
        var configuration = await ReadWidgetConfigurationAsync(widgetId, cancellationToken)
            .ConfigureAwait(false);
        return configuration.IsAllTeams || configuration.Teams.Count == 0
            ? string.Empty
            : configuration.Teams[0];
    }

    public async Task<HockeyScoreboardConfiguration> ReadWidgetConfigurationAsync(
        string widgetId,
        CancellationToken cancellationToken)
    {
        if (_hostWidgets is null || string.IsNullOrWhiteSpace(widgetId))
        {
            return HockeyScoreboardConfiguration.Default;
        }

        try
        {
            var widget = await _hostWidgets
                .GetWidgetDataAsync(widgetId, cancellationToken)
                .ConfigureAwait(false);
            if (widget is null)
            {
                return HockeyScoreboardConfiguration.Default;
            }

            // The host stores widget data as a JSON string in the widget row. The live widget
            // surface hands the same data over as an object, so accept both shapes here.
            if (widget.Data.ValueKind == JsonValueKind.String)
            {
                var raw = widget.Data.GetString();
                if (string.IsNullOrWhiteSpace(raw))
                {
                    return HockeyScoreboardConfiguration.Default;
                }

                using var document = JsonDocument.Parse(raw);
                return HockeyScoreboardConfiguration.Parse(document.RootElement);
            }

            return HockeyScoreboardConfiguration.Parse(widget.Data);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return HockeyScoreboardConfiguration.Default;
        }
    }

    public async Task<IUiSession?> CreateSessionAsync(
        UiSessionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        await PrepareArtworkAsync().ConfigureAwait(false);

        var surface = request.Surface;
        var qualifiedTypeId = _qualifiedWidgetTypeId
            ?? $"{WidgetTypePrefix}::{LocalWidgetId}";

        if (UiWidgetSurface.IsFor(surface, qualifiedTypeId))
        {
            var configuration = HockeyScoreboardConfiguration.Parse(UiWidgetSurface.Data(surface));
            if (UiWidgetSurface.IsSampleRequested(surface))
            {
                var sample = new UiState<SportsScoreboardSnapshot>(BuildSampleSnapshot(configuration.SportId));
                var sampleView = new UiView(
                    surface,
                    BuildRoot(sample, configuration, surface, _artwork));
                return new ScoreboardSession(sampleView, lease: null);
            }

            if (!configuration.IsAllTeams
                && configuration.Teams.Count == 1
                && ProviderFor(configuration) is ITeamScheduleProvider)
            {
                var teamConfiguration = new UiState<HockeyScoreboardConfiguration>(configuration);
                var teamSchedule = new TeamScheduleController(_registry, teamConfiguration, _timeProvider);
                try
                {
                    var view = new UiView(
                        surface,
                        HockeyTeamTileView.Build(teamConfiguration, teamSchedule.State, _artwork));
                    return new ScoreboardSession(view, teamSchedule);
                }
                catch
                {
                    teamSchedule.Dispose();
                    throw;
                }
            }

            var provider = ProviderFor(configuration);
            if (provider is ISoccerScoreboardService soccer)
            {
                var competition = soccer.ResolveCompetition(
                    configuration.CompetitionId,
                    configuration.Season);
                var resolved = configuration with
                {
                    CompetitionId = competition.CompetitionId,
                    Season = competition.Season,
                };
                var lease = soccer.Acquire(
                    competition.CompetitionId,
                    competition.Season);
                try
                {
                    var view = new UiView(
                        surface,
                        BuildRoot(
                            soccer.StateFor(
                                competition.CompetitionId,
                                competition.Season),
                            resolved,
                            surface,
                            _artwork));
                    return new ScoreboardSession(view, lease);
                }
                catch
                {
                    lease.Dispose();
                    throw;
                }
            }

            var providerLease = provider.Acquire();
            try
            {
                var view = new UiView(surface, BuildRoot(provider.SportsState, configuration, surface, _artwork));
                return new ScoreboardSession(view, providerLease);
            }
            catch
            {
                providerLease.Dispose();
                throw;
            }
        }

        if (UiWidgetSurface.IsConfigurationFor(surface, qualifiedTypeId))
        {
            var configView = new UiView(
                surface,
                BuildConfiguration(UiWidgetSurface.Data(surface), _registry));
            return new ScoreboardSession(configView, lease: null);
        }

        if (surface.Kind == UiSurfaceKinds.Dialog
            && surface.Attributes.TryGetValue(UiDialogSurfaceAttributes.ViewId, out var viewId)
            && viewId.ValueKind == JsonValueKind.String
            && string.Equals(viewId.GetString(), SportsCenterViewId, StringComparison.Ordinal))
        {
            var modalData = ReadDialogData(surface);
            var modalConfiguration = new UiState<HockeyScoreboardConfiguration>(
                HockeyScoreboardConfiguration.Parse(modalData));
            var leases = new List<IDisposable>();
            var gameCenter = new GameCenterController(_registry, modalConfiguration);
            leases.Add(gameCenter);
            var teamSchedule = new TeamScheduleController(
                _registry,
                modalConfiguration,
                _timeProvider);
            leases.Add(teamSchedule);
            SoccerLeaseSlot? soccerSlot = null;
            foreach (var provider in _registry.All)
            {
                if (provider is ISoccerScoreboardService soccer)
                {
                    var competition = soccer.ResolveCompetition(
                        modalConfiguration.Value.CompetitionId,
                        modalConfiguration.Value.Season);
                    soccerSlot = new SoccerLeaseSlot(
                        soccer,
                        competition.CompetitionId,
                        competition.Season);
                    leases.Add(soccerSlot);
                }
                else
                {
                    leases.Add(provider.Acquire());
                }
            }

            Action<string, int>? onCompetitionSelected = soccerSlot is null
                ? null
                : (competitionId, season) =>
                {
                    gameCenter.Clear();
                    soccerSlot.Acquire(competitionId, season);
                };

            try
            {
                var dialogView = new UiView(
                    surface,
                    HockeySportsCenterView.Build(
                        _registry,
                        modalConfiguration,
                        surface,
                        onCompetitionSelected,
                        gameCenter,
                        teamSchedule,
                        _artwork));
                return
                    new ScoreboardSession(dialogView, new CompositeLease(leases));
            }
            catch
            {
                foreach (var lease in leases)
                {
                    lease.Dispose();
                }

                throw;
            }
        }

        return null;
    }

    internal static UiResponsive BuildRoot(
        UiState<SportsScoreboardSnapshot> state,
        string team,
        UiSurface surface) =>
        BuildRoot(state, LegacyTeam(team), surface);

    internal static UiResponsive BuildRoot(
        UiState<SportsScoreboardSnapshot> state,
        HockeyScoreboardConfiguration configuration,
        UiSurface surface,
        SportArtwork? artwork = null)
    {
        var visuals = artwork ?? SportArtwork.Empty;
        var (small, medium, large) = configuration.DisplayMode switch
        {
            HockeyScoreboardConfiguration.DisplayModeCompact => (1, 3, 5),
            HockeyScoreboardConfiguration.DisplayModeDetailed => (1, 4, 8),
            _ => (1, 3, 6),
        };

        return new UiResponsive
        {
            Key = "scoreboard",
            Default = Layout(state, configuration, surface, small, "small", visuals),
            Variants =
            [
                new UiResponsiveVariant
                {
                    MinWidth = 4,
                    Content = Layout(state, configuration, surface, large, "large", visuals),
                },
                new UiResponsiveVariant
                {
                    MinWidth = 2,
                    MaxWidth = 4,
                    Content = Layout(state, configuration, surface, medium, "medium", visuals),
                },
                new UiResponsiveVariant
                {
                    MinHeight = 2,
                    MaxWidth = 2,
                    Content = Layout(state, configuration, surface, medium, "tall", visuals),
                },
            ],
        };
    }

    private static UiStack Layout(
        UiState<SportsScoreboardSnapshot> state,
        HockeyScoreboardConfiguration configuration,
        UiSurface surface,
        int limit,
        string key,
        SportArtwork artwork) =>
        new()
        {
            Key = $"layout-{key}",
            Background = Background,
            Padding = UiWidgetSafeArea.For(surface),
            Gap = UiSize.FromBasis(0.012),
            Children =
            [
                Header(state, configuration, artwork),
                Body(state, configuration, limit, key),
            ],
        };

    internal static UiStack Header(
        UiState<SportsScoreboardSnapshot> state,
        string team) =>
        Header(state, LegacyTeam(team));

    internal static UiStack Header(
        UiState<SportsScoreboardSnapshot> state,
        HockeyScoreboardConfiguration configuration) =>
        Header(
            state,
            configuration,
            SportArtwork.Empty);

    internal static UiStack Header(
        UiState<SportsScoreboardSnapshot> state,
        HockeyScoreboardConfiguration configuration,
        SportArtwork artwork)
    {
        var children = new List<UiElement>();
        if (SportSourceInfo.Icon(artwork, configuration.SportId, 0.085) is { } sportIcon)
        {
            children.Add(sportIcon with { Key = "title-icon" });
        }

        children.Add(new UiTextRun
        {
            Key = "title",
            Text = SportName(configuration.SportId),
            Size = 0.07,
            Weight = UiComponentTextWeights.Bold,
            Color = PrimaryText,
            MaxLines = 1,
        });
        children.Add(new UiTextRun
        {
            Key = "meta",
            Text = UiText.From(() => HeaderMeta(state.Value, configuration)),
            Size = 0.05,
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
            Gap = UiSize.FromBasis(0.006),
            Children = children,
        };
    }

    internal static UiStack Body(
        UiState<SportsScoreboardSnapshot> state,
        string team,
        int limit,
        string key) =>
        Body(state, LegacyTeam(team), limit, key);

    internal static UiStack Body(
        UiState<SportsScoreboardSnapshot> state,
        HockeyScoreboardConfiguration configuration,
        int limit,
        string key) =>
        new UiStack
        {
            Key = $"body-{key}",
            Gap = UiSize.FromBasis(0.014),
            Overflow = UiComponentOverflows.Shrink,
            Children =
            [
                new UiWhen
                {
                    Key = $"loading-{key}",
                    Condition = () => state.Value.Status == SportsDataStatus.Loading
                        && !state.Value.HasGames,
                    Content = () => Message($"loading-text-{key}", Strings.Widget.Loading()),
                },
                new UiWhen
                {
                    Key = $"unavailable-{key}",
                    Condition = () => state.Value.Status == SportsDataStatus.Unavailable
                        && !state.Value.HasGames,
                    Content = () => Message($"unavailable-text-{key}", Strings.Widget.Unavailable()),
                },
                new UiWhen
                {
                    Key = $"empty-{key}",
                    Condition = () => state.Value.Status != SportsDataStatus.Loading
                        && state.Value.Status != SportsDataStatus.Unavailable
                        && configuration.Filter(state.Value).Count == 0,
                    Content = () => Message($"empty-text-{key}", EmptyMessage(state.Value, configuration)),
                },
                new UiWhen
                {
                    Key = $"rows-{key}",
                    Condition = () => configuration.Filter(state.Value).Count > 0,
                    Content = () => new UiRepeat<SportGame>
                    {
                        Key = $"rows-{key}",
                        Items = UiValue.From<IReadOnlyList<SportGame>>(
                            () => configuration.Filter(state.Value).Take(limit).ToList()),
                        KeySelector = game => game.GameKey,
                        Template = (game, _) => GameRow(game, configuration),
                    },
                },
            ],
        };

    internal static UiTextRun Message(string key, LocalizedText text) =>
        new UiTextRun
        {
            Key = key,
            Text = text,
            Size = 0.065,
            Color = SecondaryText,
            Align = UiComponentAlignments.Center,
            Wrap = true,
        };

    internal static UiStack GameRow(SportGame game) =>
        GameRow(game, HockeyScoreboardConfiguration.Default);

    internal static UiStack GameRow(
        SportGame game,
        HockeyScoreboardConfiguration configuration)
    {
        var children = new List<UiElement>
        {
            new UiStack
            {
                Key = "score",
                Direction = UiComponentDirections.Horizontal,
                Justify = UiComponentJustify.SpaceBetween,
                Align = UiComponentAlignments.Center,
                Children = ScoreRowChildren(game, configuration),
            },
        };

        var status = StatusLine(game, configuration);
        if (!string.IsNullOrWhiteSpace(status))
        {
            children.Add(new UiStack
            {
                Key = "status-row",
                Direction = UiComponentDirections.Horizontal,
                Align = UiComponentAlignments.Center,
                Gap = UiSize.FromBasis(0.006),
                Children =
                [
                    new UiTextRun
                    {
                        Key = "status-dot",
                        Text = "●",
                        Size = 0.026,
                        Color = StatusColor(game),
                        MaxLines = 1,
                    },
                    new UiTextRun
                    {
                        Key = "status",
                        Text = status,
                        Size = 0.042,
                        Color = StatusColor(game),
                        RowWeight = 1,
                        MaxLines = 1,
                        Wrap = false,
                    },
                ],
            });
        }

        return new UiStack
        {
            Key = $"game-{game.GameKey}",
            Fill = false,
            Background = game.IsLive || game.IsInProgress ? "#122238" : RowBackground,
            Padding = UiSize.FromBasis(0.014),
            Gap = UiSize.FromBasis(0.006),
            Children = children,
        };
    }

    private static List<UiElement> ScoreRowChildren(
        SportGame game,
        HockeyScoreboardConfiguration configuration)
    {
        var children = new List<UiElement>
        {
            TeamText(
                "away",
                game.AwayAbbreviation,
                configuration,
                game.AwayName,
                game.AwayShortName),
        };

        if (configuration.ShowScores)
        {
            children.Add(ScoreText("away-score", game.AwayScore));
            children.Add(new UiTextRun
            {
                Key = "separator",
                Text = "–",
                Size = 0.06,
                Color = MutedText,
                Align = UiComponentAlignments.Center,
                RowWeight = 0.2,
                MaxLines = 1,
            });
        }

        children.Add(TeamText(
            "home",
            game.HomeAbbreviation,
            configuration,
            game.HomeName,
            game.HomeShortName));

        if (configuration.ShowScores)
        {
            children.Add(ScoreText("home-score", game.HomeScore));
        }

        return children;
    }

    internal static UiTextRun TeamText(string key, string abbreviation) =>
        TeamText(key, abbreviation, HockeyScoreboardConfiguration.Default);

    internal static UiTextRun TeamText(
        string key,
        string abbreviation,
        HockeyScoreboardConfiguration configuration,
        string? fullName = null,
        string? shortName = null)
    {
        var useName = configuration.TeamDisplay == HockeyScoreboardConfiguration.TeamDisplayName;
        var text = useName
            ? fullName ?? TeamName(configuration.SportId, abbreviation)
            : shortName ?? abbreviation;

        return new UiTextRun
        {
            Key = key,
            Text = text,
            Size = useName ? 0.05 : 0.076,
            Weight = UiComponentTextWeights.SemiBold,
            Color = PrimaryText,
            RowWeight = 1,
            MaxLines = 1,
            Wrap = false,
        };
    }

    internal static UiTextRun ScoreText(string key, int? score) =>
        new UiTextRun
        {
            Key = key,
            Text = score?.ToString(CultureInfo.InvariantCulture) ?? "–",
            Size = 0.095,
            Weight = UiComponentTextWeights.Bold,
            Color = PrimaryText,
            Align = UiComponentAlignments.Center,
            RowWeight = 0.5,
            MaxLines = 1,
        };

    internal static string StatusLine(
        SportGame game,
        HockeyScoreboardConfiguration configuration)
    {
        var compact = configuration.DisplayMode == HockeyScoreboardConfiguration.DisplayModeCompact;
        var hasStructuredStatus = !string.IsNullOrWhiteSpace(game.StatusText);
        var parts = new List<string>(4);

        if (configuration.ShowStatus)
        {
            var status = game.StatusText ?? game.StatusLine;
            if (!string.IsNullOrWhiteSpace(status))
            {
                parts.Add(status);
            }
        }

        if (hasStructuredStatus
            && !compact
            && configuration.ShowPeriodClock
            && (game.IsLive || game.IsInProgress)
            && !HockeyStatusLabels.IsIntermission(game.StatusText)
            && !string.Equals(game.StatusText, "Halftime", StringComparison.Ordinal))
        {
            if (!string.IsNullOrWhiteSpace(game.SituationLine))
            {
                parts.Add(game.SituationLine);
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(game.Period))
                {
                    parts.Add(game.Period);
                }

                if (!string.IsNullOrWhiteSpace(game.Clock))
                {
                    parts.Add(game.Clock);
                }
            }
        }

        if (hasStructuredStatus
            && !compact
            && configuration.ShowStartTime
            && game.IsScheduled
            && !string.IsNullOrWhiteSpace(game.StartTime))
        {
            parts.Add(game.StartTime);
        }

        if (hasStructuredStatus
            && configuration.ShowFinalDetail
            && game.IsFinal
            && !string.IsNullOrWhiteSpace(game.FinalDetail))
        {
            var suffix = game.FinalDetailSuffix ?? $"({game.FinalDetail})";
            parts.Add(configuration.ShowStatus ? suffix : game.FinalDetail);
        }

        return string.Join(" ", parts);
    }

    internal static string StatusColor(SportGame game)
    {
        if (game.IsInProgress)
        {
            return WarningAccent;
        }

        if (game.IsLive)
        {
            return HockeyStatusLabels.IsIntermission(game.StatusText)
                || string.Equals(game.StatusText, "Halftime", StringComparison.Ordinal)
                ? "#5eead4"
                : LiveAccent;
        }

        if (game.IsFinal)
        {
            return FinalAccent;
        }

        if (game.IsScheduled)
        {
            return ScheduledAccent;
        }

        return WarningAccent;
    }

    internal static string HeaderMeta(SportsScoreboardSnapshot snapshot, string team) =>
        HeaderMeta(snapshot, LegacyTeam(team));

    internal static string HeaderMeta(
        SportsScoreboardSnapshot snapshot,
        HockeyScoreboardConfiguration configuration)
    {
        var visible = configuration.Filter(snapshot);
        var liveCount = visible.Count(game => game.IsLive);
        var inProgressCount = visible.Count(game => game.IsInProgress);
        var parts = new List<string>(3);

        // Soccer team ids are provider ids, not display labels. The rows and the Sports Center
        // already show the clubs, so the compact header shows the state instead of a numeric id.
        if (!configuration.IsAllTeams
            && !string.Equals(configuration.SportId, SportsIds.Soccer, StringComparison.Ordinal))
        {
            parts.Add(configuration.Teams.Count switch
            {
                0 => "NO TEAMS",
                1 => configuration.Teams[0],
                _ => $"{configuration.Teams.Count} TEAMS",
            });
        }

        if (!configuration.HasAnyStateFilter)
        {
            parts.Add("NO STATES");
        }
        else if (liveCount > 0)
        {
            parts.Add($"{liveCount} LIVE");
        }
        else if (inProgressCount > 0)
        {
            parts.Add($"{inProgressCount} IN PROGRESS");
        }
        else if (snapshot.Status == SportsDataStatus.Stale)
        {
            parts.Add("STALE");
        }
        else
        {
            parts.Add(snapshot.Date.ToString("MMM d", CultureInfo.CurrentCulture));
        }

        return string.Join(" · ", parts);
    }

    internal static IReadOnlyList<SportGame> Filter(
        SportsScoreboardSnapshot snapshot,
        string team) =>
        LegacyTeam(team).Filter(snapshot);

    internal static IReadOnlyList<SportGame> Filter(
        SportsScoreboardSnapshot snapshot,
        HockeyScoreboardConfiguration configuration) =>
        configuration.Filter(snapshot);

    private static LocalizedText EmptyMessage(
        SportsScoreboardSnapshot snapshot,
        HockeyScoreboardConfiguration configuration)
    {
        if (!configuration.HasAnyStateFilter)
        {
            return Strings.Widget.NoStates();
        }

        if (!configuration.IsAllTeams && configuration.Teams.Count == 0)
        {
            return Strings.Widget.NoTeams();
        }

        return snapshot.Games.Count > 0
            ? Strings.Widget.NoMatchingGames()
            : Strings.Widget.NoGames();
    }

    internal static HockeyScoreboardConfiguration LegacyTeam(string team)
    {
        if (string.IsNullOrWhiteSpace(team)
            || string.Equals(team, HockeyScoreboardConfiguration.TeamScopeAll, StringComparison.OrdinalIgnoreCase))
        {
            return HockeyScoreboardConfiguration.Default;
        }

        return NhlIdentifiers.TryNormalizeTeamAbbreviation(team, out var normalized)
            ? new HockeyScoreboardConfiguration
            {
                TeamScope = HockeyScoreboardConfiguration.TeamScopeSelected,
                Teams = [normalized],
            }
            : HockeyScoreboardConfiguration.Default;
    }

    internal static UiWidgetConfiguration BuildConfiguration(
        JsonElement data,
        SportsRegistry? registry = null)
    {
        var configuration = HockeyScoreboardConfiguration.Parse(data);
        var soccer = registry?.Get(SportsIds.Soccer) as ISoccerScoreboardService;
        var currentSeason = soccer?.CatalogState.Peek().Season is > 0
            ? soccer.CatalogState.Peek().Season
            : SoccerCompetitionCatalog.CurrentSeason(DateTimeOffset.UtcNow, TimeZoneInfo.Utc);
        var sport = new UiState<string>(configuration.SportId);
        var competition = new UiState<string>(
            configuration.CompetitionId ?? SoccerCompetitionCatalog.DefaultCompetitionId);
        var season = new UiState<double>(configuration.Season ?? currentSeason);
        if (string.Equals(configuration.SportId, SportsIds.Soccer, StringComparison.Ordinal))
        {
            soccer?.RequestTeams(competition.Value, (int)season.Value);
        }

        var teamScope = new UiState<string>(configuration.TeamScope);
        var teams = new UiState<IReadOnlyList<string>>(configuration.Teams);
        var showLive = new UiState<bool>(configuration.ShowLive);
        var showScheduled = new UiState<bool>(configuration.ShowScheduled);
        var showFinal = new UiState<bool>(configuration.ShowFinal);
        var teamDisplay = new UiState<string>(configuration.TeamDisplay);
        var showScores = new UiState<bool>(configuration.ShowScores);
        var showStatus = new UiState<bool>(configuration.ShowStatus);
        var showPeriodClock = new UiState<bool>(configuration.ShowPeriodClock);
        var showStartTime = new UiState<bool>(configuration.ShowStartTime);
        var showFinalDetail = new UiState<bool>(configuration.ShowFinalDetail);
        var displayMode = new UiState<string>(configuration.DisplayMode);
        var gameCenterPreset = new UiState<string>(configuration.GameCenterPreset);

        return new UiWidgetConfiguration
        {
            Key = "scoreboard-config",
            Properties = new UiWidgetProperties
            {
                Key = "properties",
                Children =
                [
                    new UiHeading
                    {
                        Key = "heading",
                        Text = Strings.Widget.ConfigHeading(),
                    },
                    new UiChoiceInput
                    {
                        Key = HockeyScoreboardConfiguration.SportKey,
                        Label = Strings.Widget.Sport(),
                        Description = Strings.Widget.SportDescription(),
                        Binding = Bind.Custom(
                            () => sport.Value,
                            value =>
                            {
                                sport.Value = value;
                                teams.Value = [];
                                teamScope.Value = HockeyScoreboardConfiguration.TeamScopeAll;
                                if (string.Equals(
                                    value,
                                    SportsIds.Soccer,
                                    StringComparison.Ordinal))
                                {
                                    soccer?.RequestTeams(
                                        competition.Value,
                                        (int)season.Value);
                                }
                            }),
                        Options = UiValue.Of<IReadOnlyList<UiOption>>(
                        [
                            UiOption.Of(SportsIds.Nhl, "NHL"),
                            UiOption.Of(SportsIds.Nba, "NBA"),
                            UiOption.Of(SportsIds.Mlb, "MLB"),
                            UiOption.Of(SportsIds.Soccer, "Soccer"),
                        ]),
                        DefaultValue = UiValue.Of(SportsIds.Nhl),
                        Segmented = true,
                        SupportsReset = true,
                    },
                    new UiChoiceInput
                    {
                        Key = HockeyScoreboardConfiguration.CompetitionKey,
                        Label = Strings.Widget.Competition(),
                        Description = Strings.Widget.CompetitionDescription(),
                        Binding = Bind.Custom(
                            () => competition.Value,
                            value =>
                            {
                                competition.Value = value;
                                teams.Value = [];
                                var resolved = soccer?.ResolveCompetition(
                                    value,
                                    (int)season.Value);
                                if (resolved is not null)
                                {
                                    competition.Value = resolved.CompetitionId;
                                    season.Value = resolved.Season;
                                }

                                soccer?.RequestTeams(
                                    competition.Value,
                                    (int)season.Value);
                            }),
                        Options = UiValue.From<IReadOnlyList<UiOption>>(
                            () => CompetitionOptions(soccer)),
                        DefaultValue = UiValue.Of(SoccerCompetitionCatalog.DefaultCompetitionId),
                        VisibleWhen = UiValue.Of(new UiVisibleWhen
                        {
                            ParameterName = HockeyScoreboardConfiguration.SportKey,
                            Values = [SportsIds.Soccer],
                        }),
                        SupportsReset = true,
                    },
                    new UiNumberInput
                    {
                        Key = HockeyScoreboardConfiguration.SeasonKey,
                        Label = Strings.Widget.Season(),
                        Description = Strings.Widget.SeasonDescription(),
                        Binding = Bind.Custom(
                            () => season.Value,
                            value =>
                            {
                                var rounded = Math.Round(
                                    value,
                                    MidpointRounding.AwayFromZero);
                                if (rounded < SoccerCompetitionCatalog.MinimumSeason
                                    || rounded > DateTime.UtcNow.Year + 1)
                                {
                                    return;
                                }

                                season.Value = rounded;
                                teams.Value = [];
                                soccer?.RequestTeams(
                                    competition.Value,
                                    (int)rounded);
                            }),
                        DefaultValue = UiValue.Of((double)currentSeason),
                        Min = UiValue.Of((double)SoccerCompetitionCatalog.MinimumSeason),
                        Max = UiValue.Of((double)(DateTime.UtcNow.Year + 1)),
                        Step = UiValue.Of(1d),
                        ShowSlider = UiValue.Of(false),
                        VisibleWhen = UiValue.Of(new UiVisibleWhen
                        {
                            ParameterName = HockeyScoreboardConfiguration.SportKey,
                            Values = [SportsIds.Soccer],
                        }),
                        SupportsReset = true,
                    },
                    new UiWhen
                    {
                        Key = "competition-status",
                        Condition = () => string.Equals(
                                sport.Value,
                                SportsIds.Soccer,
                                StringComparison.Ordinal)
                            && soccer is not null
                            && soccer.CatalogState.Value.Competitions.Count == 0
                            && soccer.CatalogState.Value.Status == SportsDataStatus.Unavailable,
                        Content = () => Message(
                            "competition-status-text",
                            Strings.Widget.CompetitionUnavailable()),
                    },
                    new UiChoiceInput
                    {
                        Key = HockeyScoreboardConfiguration.TeamScopeKey,
                        Label = Strings.Widget.TeamScope(),
                        Description = Strings.Widget.TeamScopeDescription(),
                        Binding = Bind.To(teamScope),
                        Options = UiValue.Of<IReadOnlyList<UiOption>>(
                        [
                            UiOption.Of(
                                HockeyScoreboardConfiguration.TeamScopeAll,
                                Strings.Widget.AllGames()),
                            UiOption.Of(
                                HockeyScoreboardConfiguration.TeamScopeSelected,
                                Strings.Widget.SelectedTeams()),
                        ]),
                        DefaultValue = UiValue.Of(HockeyScoreboardConfiguration.TeamScopeAll),
                        Segmented = true,
                        SupportsReset = true,
                    },
                    new UiMultiSelectInput
                    {
                        Key = HockeyScoreboardConfiguration.TeamsKey,
                        Label = Strings.Widget.SelectedTeams(),
                        Description = Strings.Widget.SelectedTeamsDescription(),
                        Binding = Bind.To(teams),
                        Options = UiValue.From<IReadOnlyList<UiOption>>(
                            () => TeamOptionsForSport(
                                sport.Value,
                                soccer,
                                competition.Value,
                                (int)season.Value)),
                        Error = UiValue.From(() => string.Equals(
                                sport.Value,
                                SportsIds.Soccer,
                                StringComparison.Ordinal)
                            ? soccer?.TeamsError(competition.Value, (int)season.Value) ?? string.Empty
                            : string.Empty),
                        DefaultValue = UiValue.Of<IReadOnlyList<string>>([]),
                        VisibleWhen = UiValue.Of(new UiVisibleWhen
                        {
                            ParameterName = HockeyScoreboardConfiguration.TeamScopeKey,
                            Values = [HockeyScoreboardConfiguration.TeamScopeSelected],
                        }),
                        SupportsReset = true,
                    },
                    new UiHeading
                    {
                        Key = "states-heading",
                        Text = Strings.Widget.StatesHeading(),
                    },
                    BooleanInput(
                        HockeyScoreboardConfiguration.ShowLiveKey,
                        Strings.Widget.ShowLive(),
                        showLive),
                    BooleanInput(
                        HockeyScoreboardConfiguration.ShowScheduledKey,
                        Strings.Widget.ShowScheduled(),
                        showScheduled),
                    BooleanInput(
                        HockeyScoreboardConfiguration.ShowFinalKey,
                        Strings.Widget.ShowFinal(),
                        showFinal),
                    new UiHeading
                    {
                        Key = "information-heading",
                        Text = Strings.Widget.InformationHeading(),
                    },
                    new UiChoiceInput
                    {
                        Key = HockeyScoreboardConfiguration.TeamDisplayKey,
                        Label = Strings.Widget.TeamDisplay(),
                        Binding = Bind.To(teamDisplay),
                        Options = UiValue.Of<IReadOnlyList<UiOption>>(
                        [
                            UiOption.Of(
                                HockeyScoreboardConfiguration.TeamDisplayAbbreviation,
                                Strings.Widget.TeamAbbreviations()),
                            UiOption.Of(
                                HockeyScoreboardConfiguration.TeamDisplayName,
                                Strings.Widget.TeamNames()),
                        ]),
                        DefaultValue = UiValue.Of(HockeyScoreboardConfiguration.TeamDisplayAbbreviation),
                        Segmented = true,
                        SupportsReset = true,
                    },
                    BooleanInput(
                        HockeyScoreboardConfiguration.ShowScoresKey,
                        Strings.Widget.ShowScores(),
                        showScores),
                    BooleanInput(
                        HockeyScoreboardConfiguration.ShowStatusKey,
                        Strings.Widget.ShowStatus(),
                        showStatus),
                    BooleanInput(
                        HockeyScoreboardConfiguration.ShowPeriodClockKey,
                        Strings.Widget.ShowPeriodClock(),
                        showPeriodClock),
                    BooleanInput(
                        HockeyScoreboardConfiguration.ShowStartTimeKey,
                        Strings.Widget.ShowStartTime(),
                        showStartTime),
                    BooleanInput(
                        HockeyScoreboardConfiguration.ShowFinalDetailKey,
                        Strings.Widget.ShowFinalDetail(),
                        showFinalDetail),
                    new UiHeading
                    {
                        Key = "presentation-heading",
                        Text = Strings.Widget.PresentationHeading(),
                    },
                    new UiChoiceInput
                    {
                        Key = HockeyScoreboardConfiguration.DisplayModeKey,
                        Label = Strings.Widget.DisplayMode(),
                        Binding = Bind.To(displayMode),
                        Options = UiValue.Of<IReadOnlyList<UiOption>>(
                        [
                            UiOption.Of(
                                HockeyScoreboardConfiguration.DisplayModeAuto,
                                Strings.Widget.DisplayAuto()),
                            UiOption.Of(
                                HockeyScoreboardConfiguration.DisplayModeCompact,
                                Strings.Widget.DisplayCompact()),
                            UiOption.Of(
                                HockeyScoreboardConfiguration.DisplayModeDetailed,
                                Strings.Widget.DisplayDetailed()),
                        ]),
                        DefaultValue = UiValue.Of(HockeyScoreboardConfiguration.DisplayModeAuto),
                        Segmented = true,
                        SupportsReset = true,
                    },
                    new UiHeading
                    {
                        Key = "game-center-heading",
                        Text = Strings.Widget.GameCenterHeading(),
                    },
                    new UiChoiceInput
                    {
                        Key = HockeyScoreboardConfiguration.GameCenterPresetKey,
                        Label = Strings.Widget.GameCenterPreset(),
                        Description = Strings.Widget.GameCenterPresetDescription(),
                        Binding = Bind.To(gameCenterPreset),
                        Options = UiValue.Of<IReadOnlyList<UiOption>>(
                        [
                            UiOption.Of(
                                HockeyScoreboardConfiguration.GameCenterPresetAuto,
                                Strings.Widget.GameCenterAuto()),
                            UiOption.Of(
                                HockeyScoreboardConfiguration.GameCenterPresetCompact,
                                Strings.Widget.GameCenterCompact()),
                            UiOption.Of(
                                HockeyScoreboardConfiguration.GameCenterPresetComfortable,
                                Strings.Widget.GameCenterComfortable()),
                        ]),
                        DefaultValue = UiValue.Of(HockeyScoreboardConfiguration.GameCenterPresetAuto),
                        Segmented = true,
                        SupportsReset = true,
                    },
                ],
            },
        };
    }

    private static UiBooleanInput BooleanInput(
        string key,
        LocalizedText label,
        UiState<bool> state) =>
        new()
        {
            Key = key,
            Label = label,
            Binding = Bind.To(state),
            DefaultValue = UiValue.Of(true),
        };

    internal static List<UiOption> BuildTeamOptions()
    {
        var options = new List<UiOption>(HockeyTeamCatalog.All.Count + 1)
        {
            UiOption.Of(
                HockeyScoreboardConfiguration.TeamScopeAll,
                Strings.Widget.AllGames()),
        };

        options.AddRange(HockeyTeamCatalog.All.Select(team => UiOption.Of(team.Abbreviation, team.Name)));
        return options;
    }

    private static List<UiOption> TeamOptionsForSport(
        string sportId,
        ISoccerScoreboardService? soccer,
        string competitionId,
        int season)
    {
        var teams = string.Equals(sportId, SportsIds.Soccer, StringComparison.Ordinal)
            ? soccer?.TeamsFor(competitionId, season) ?? []
            : SportsCatalog.TeamsFor(sportId);
        return teams
            .Select(team => UiOption.Of(team.Abbreviation, team.Name))
            .ToList();
    }

    private static List<UiOption> CompetitionOptions(ISoccerScoreboardService? soccer)
    {
        var competitions = soccer?.Competitions
            ?? SoccerCompetitionCatalog.BuildFallback(
                SoccerCompetitionCatalog.CurrentSeason(
                    DateTimeOffset.UtcNow,
                    TimeZoneInfo.Utc));
        return competitions
            .GroupBy(
                competition => competition.CompetitionId,
                StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .Select(competition => UiOption.Of(
                competition.CompetitionId,
                competition.CompetitionName))
            .ToList();
    }

    internal static SportsScoreboardSnapshot BuildSampleSnapshot(string sportId)
    {
        var isNba = string.Equals(sportId, SportsIds.Nba, StringComparison.OrdinalIgnoreCase);
        var isMlb = string.Equals(sportId, SportsIds.Mlb, StringComparison.OrdinalIgnoreCase);
        var isSoccer = string.Equals(sportId, SportsIds.Soccer, StringComparison.OrdinalIgnoreCase);
        var sport = isNba
            ? SportsIds.Nba
            : isMlb
                ? SportsIds.Mlb
                : isSoccer
                    ? SportsIds.Soccer
                    : SportsIds.Nhl;
        var away = isNba ? "BOS" : isMlb ? "NYY" : isSoccer ? "LIV" : "MTL";
        var home = isSoccer ? "ARS" : "TOR";
        var period = isNba ? "Q2" : isMlb ? "Top 5th" : isSoccer ? null : "2nd";
        var clock = isNba ? "5:42" : isMlb ? null : isSoccer ? null : "10:00";
        return new SportsScoreboardSnapshot
        {
            SportId = sport,
            Date = DateOnly.FromDateTime(DateTime.Now),
            Status = SportsDataStatus.Ok,
            ObservedAtUtc = DateTimeOffset.UtcNow,
            CompetitionId = isSoccer ? "pl" : null,
            CompetitionName = isSoccer ? "Premier League" : null,
            Season = isSoccer ? 2026 : null,
            Games =
            [
                new SportGame
                {
                    GameKey = "sample-live",
                    SportId = sport,
                    AwayAbbreviation = away,
                    HomeAbbreviation = home,
                    AwayName = isSoccer ? "Liverpool" : null,
                    HomeName = isSoccer ? "Arsenal" : null,
                    AwayShortName = isSoccer ? "Liverpool" : null,
                    HomeShortName = isSoccer ? "Arsenal" : null,
                    AwayScore = isNba ? 54 : isMlb ? 2 : isSoccer ? 1 : 2,
                    HomeScore = isNba ? 58 : isMlb ? 3 : isSoccer ? 1 : 1,
                    StatusText = isSoccer ? "In progress" : "Live",
                    StatusLine = isSoccer
                        ? "In progress · HT 1–1"
                        : isMlb
                            ? "Live Top 5th · 1 out · 2-1"
                            : $"Live {period} {clock}",
                    Period = period,
                    Clock = clock,
                    SituationLine = isSoccer
                        ? "HT 1–1"
                        : isMlb
                            ? "Top 5th · 1 out · 2-1"
                            : null,
                    Baseball = isMlb
                        ? new BaseballSituation
                        {
                            Inning = 5,
                            Half = "Top",
                            Outs = 1,
                            Balls = 2,
                            Strikes = 1,
                            FirstBase = true,
                        }
                        : null,
                    Soccer = isSoccer
                        ? new SoccerMatchDetails
                        {
                            CompetitionName = "Premier League",
                            Season = 2026,
                            MatchdayOrGroup = "Matchday 14",
                            HalfTimeHome = 1,
                            HalfTimeAway = 1,
                            HasHalfTime = true,
                            Goals =
                            [
                                new SoccerGoal
                                {
                                    Minute = 22,
                                    Scorer = "Saka",
                                    HomeScore = 1,
                                    AwayScore = 0,
                                },
                                new SoccerGoal
                                {
                                    Minute = 41,
                                    Scorer = "Salah",
                                    HomeScore = 1,
                                    AwayScore = 1,
                                },
                            ],
                        }
                        : null,
                    IsLive = !isSoccer,
                    IsInProgress = isSoccer,
                    SortRank = 0,
                },
                new SportGame
                {
                    GameKey = "sample-scheduled",
                    SportId = sport,
                    AwayAbbreviation = isNba ? "NY" : isMlb ? "BAL" : isSoccer ? "MCI" : "BOS",
                    HomeAbbreviation = isNba ? "PHX" : isMlb ? "BOS" : isSoccer ? "CHE" : "NYR",
                    AwayName = isSoccer ? "Manchester City" : null,
                    HomeName = isSoccer ? "Chelsea" : null,
                    AwayShortName = isSoccer ? "Man City" : null,
                    HomeShortName = isSoccer ? "Chelsea" : null,
                    StatusText = "Scheduled",
                    StatusLine = "Scheduled · 7:30 PM",
                    StartTime = "7:30 PM",
                    IsScheduled = true,
                    SortRank = 1,
                },
                new SportGame
                {
                    GameKey = "sample-final",
                    SportId = sport,
                    AwayAbbreviation = isNba ? "LAL" : isMlb ? "STL" : isSoccer ? "TOT" : "SEA",
                    HomeAbbreviation = isNba ? "GS" : isMlb ? "CHC" : isSoccer ? "NEW" : "VGK",
                    AwayName = isSoccer ? "Tottenham Hotspur" : null,
                    HomeName = isSoccer ? "Newcastle United" : null,
                    AwayShortName = isSoccer ? "Tottenham" : null,
                    HomeShortName = isSoccer ? "Newcastle" : null,
                    AwayScore = isNba ? 112 : isMlb ? 4 : isSoccer ? 2 : 3,
                    HomeScore = isNba ? 118 : isMlb ? 5 : isSoccer ? 3 : 4,
                    StatusText = "Final",
                    StatusLine = isSoccer ? "Final (AET)" : isMlb ? "Final/10" : "Final (OT)",
                    FinalDetail = isSoccer ? "AET" : isMlb ? "10" : "OT",
                    FinalDetailSuffix = isSoccer ? "(AET)" : isMlb ? "/10" : "(OT)",
                    Soccer = isSoccer
                        ? new SoccerMatchDetails
                        {
                            CompetitionName = "Premier League",
                            Season = 2026,
                            MatchdayOrGroup = "Matchday 14",
                            HalfTimeHome = 0,
                            HalfTimeAway = 1,
                            FullTimeHome = 2,
                            FullTimeAway = 2,
                            ExtraTimeHome = 3,
                            ExtraTimeAway = 2,
                            HasHalfTime = true,
                            HasFullTime = true,
                            HasExtraTime = true,
                        }
                        : null,
                    IsFinal = true,
                    SortRank = 2,
                },
            ],
        };
    }

    /// <summary>
    /// Owns the Soccer competition lease for one modal session. A temporary competition switch swaps
    /// the lease, so only the competition that is actually displayed is polled.
    /// </summary>
    private sealed class SoccerLeaseSlot : IDisposable
    {
        private readonly ISoccerScoreboardService _soccer;
        private readonly object _gate = new();
        private IDisposable? _lease;

        public SoccerLeaseSlot(
            ISoccerScoreboardService soccer,
            string competitionId,
            int season)
        {
            _soccer = soccer ?? throw new ArgumentNullException(nameof(soccer));
            _lease = soccer.Acquire(competitionId, season);
        }

        public void Acquire(string competitionId, int season)
        {
            var next = _soccer.Acquire(competitionId, season);
            IDisposable? previous;
            lock (_gate)
            {
                previous = _lease;
                _lease = next;
            }

            previous?.Dispose();
        }

        public void Dispose()
        {
            IDisposable? lease;
            lock (_gate)
            {
                lease = _lease;
                _lease = null;
            }

            lease?.Dispose();
        }
    }

    private sealed class CompositeLease(IReadOnlyList<IDisposable> leases) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                foreach (var lease in leases)
                {
                    lease.Dispose();
                }
            }
        }
    }

    private static JsonElement ReadDialogData(UiSurface surface) =>
        surface.Attributes.TryGetValue(UiDialogSurfaceAttributes.Data, out var data)
            && data.ValueKind == JsonValueKind.Object
                ? data
                : default;

    internal static string ReadTeam(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object
            || !data.TryGetProperty(TeamKey, out var value)
            || value.ValueKind != JsonValueKind.String)
        {
            return string.Empty;
        }

        var raw = value.GetString();
        return NhlIdentifiers.TryNormalizeTeamAbbreviation(raw, out var normalized)
            ? normalized
            : string.Empty;
    }

    private sealed class ScoreboardSession : IUiSession
    {
        private readonly UiView _view;
        private readonly IDisposable? _lease;

        public ScoreboardSession(UiView view, IDisposable? lease)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _lease = lease;
            _view.Changed += OnChanged;
            _view.HandlerFaulted += OnFaulted;
        }

        public event EventHandler? Changed;

        public event EventHandler<UiSessionFaultedEventArgs>? Faulted;

        public UiTree BuildTree() => _view.Tree;

        public IReadOnlyList<UiPatch> DrainPatches() => _view.DrainPatches();

        public void Dispatch(UiEvent uiEvent) => _view.Dispatch(uiEvent);

        public ValueTask DisposeAsync()
        {
            _view.Changed -= OnChanged;
            _view.HandlerFaulted -= OnFaulted;
            _view.Dispose();
            _lease?.Dispose();
            return ValueTask.CompletedTask;
        }

        private void OnChanged(object? sender, EventArgs e) => Changed?.Invoke(this, EventArgs.Empty);

        private void OnFaulted(object? sender, MacroDeck.Ui.Runtime.UiHandlerFaultEventArgs e) =>
            Faulted?.Invoke(
                this,
                new UiSessionFaultedEventArgs(e.Exception.Message, e.Exception));
    }
}
