using System.Globalization;
using HockeyLiveScores.Sports;
using MacroDeck.Localization;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Model.Events;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Widgets;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// The expanded Sports Center dialog. It owns a local copy of the originating widget's configuration
/// and reads the selected provider's shared state; temporary changes never write widget data.
/// </summary>
internal static class HockeySportsCenterView
{
    private const string Background = "#08111f";
    private const string SidebarBackground = "#0d1a2b";
    private const string RowBackground = "#111f33";
    private const string BadgeBackground = "#1b2d47";
    private const string ChipBackground = "#15263d";
    private const string SelectedChip = "#1d4ed8";
    private const string PrimaryText = "#f8fafc";
    private const string SecondaryText = "#94a3b8";
    private const string MutedText = "#64748b";
    private const string LiveAccent = "#4ade80";
    private const string ScheduledAccent = "#93c5fd";
    private const string FinalAccent = "#cbd5e1";
    private const string WarningAccent = "#fbbf24";

    internal static UiResponsive Build(
        SportsRegistry registry,
        UiState<HockeyScoreboardConfiguration> configuration,
        UiSurface surface,
        Action<string, int>? onCompetitionSelected = null,
        GameCenterController? controller = null,
        TeamScheduleController? teamSchedule = null,
        SportArtwork? artwork = null)
    {
        var visuals = artwork ?? SportArtwork.Empty;
        var sourceOpen = new UiState<bool>(false);
        return new UiResponsive
        {
            Key = "sports-center",
            Default = Narrow(
                registry,
                configuration,
                surface,
                controller,
                onCompetitionSelected,
                teamSchedule,
                visuals,
                sourceOpen),
            Fallback = Message("sports-center-fallback", Strings.SportsCenter.Title()),
            Variants =
            [
                // Only genuinely wide desktop surfaces get the sidebar and the desktop Game Center
                // split. Tablet-sized dialogs (roughly 6-11 reference cells wide) stay in the
                // full-width single-column tree, so the scoring timeline is never squeezed into a
                // side column. Two full trees are emitted, keeping the dialog payload small.
                new UiResponsiveVariant
                {
                    MinWidth = 12,
                    MaxHeight = 9,
                    Content = Wide(
                        registry,
                        configuration,
                        surface,
                        controller,
                        onCompetitionSelected,
                        teamSchedule,
                        visuals,
                        sourceOpen),
                },
            ],
        };
    }

    private static UiStack Narrow(
        SportsRegistry registry,
        UiState<HockeyScoreboardConfiguration> configuration,
        UiSurface surface,
        GameCenterController? controller,
        Action<string, int>? onCompetitionSelected,
        TeamScheduleController? teamSchedule,
        SportArtwork artwork,
        UiState<bool> sourceOpen) =>
        Shell(
            registry,
            configuration,
            surface,
            "narrow",
            artwork,
            sourceOpen,
            [
                new UiWhen
                {
                    Key = "game-center",
                    Condition = () => controller?.SelectedGameKey.Value is not null,
                    Content = () => controller is { } gameCenter ? HockeyGameCenterView.Build(gameCenter, "narrow", GameDate(registry, configuration.Value), configuration.Value.GameCenterPreset, artwork, sourceOpen) : Message("game-center-unavailable", Strings.GameCenter.Unavailable()),
                },
                new UiWhen
                {
                    Key = "sports-center-main",
                    Condition = () => controller?.SelectedGameKey.Value is null,
                    Content = () => new UiFragment
                    {
                        Key = "main-narrow",
                        Children =
                        [
                            SportRow(registry, configuration, controller, artwork),
                            CompetitionRowWhen(registry, configuration, onCompetitionSelected),
                            TeamFilterHorizontal(registry, configuration, "narrow"),
                            new UiWhen
                            {
                                Key = "team-mode",
                                Condition = () => IsTeamMode(configuration) && teamSchedule is not null,
                                Content = () => teamSchedule is { } team
                                    ? HockeyTeamScheduleView.Build(configuration, team, controller, "narrow")
                                    : Message("team-mode-unavailable", Strings.Widget.TeamScheduleUnavailable()),
                            },
                            new UiWhen
                            {
                                Key = "general-mode",
                                Condition = () => !IsTeamMode(configuration) || teamSchedule is null,
                                Content = () => new UiFragment
                                {
                                    Key = "general-narrow",
                                    Children =
                                    [
                                        StateFilterRow(configuration, "narrow"),
                                        GameList(registry, configuration, controller, "narrow", fill: true),
                                    ],
                                },
                            },
                        ],
                    },
                },
            ]);

    private static UiStack Wide(
        SportsRegistry registry,
        UiState<HockeyScoreboardConfiguration> configuration,
        UiSurface surface,
        GameCenterController? controller,
        Action<string, int>? onCompetitionSelected,
        TeamScheduleController? teamSchedule,
        SportArtwork artwork,
        UiState<bool> sourceOpen) =>
        Shell(
            registry,
            configuration,
            surface,
            "wide",
            artwork,
            sourceOpen,
            [
                new UiWhen
                {
                    Key = "game-center",
                    Condition = () => controller?.SelectedGameKey.Value is not null,
                    Content = () => controller is { } gameCenter ? HockeyGameCenterView.Build(gameCenter, "wide", GameDate(registry, configuration.Value), configuration.Value.GameCenterPreset, artwork, sourceOpen) : Message("game-center-unavailable", Strings.GameCenter.Unavailable()),
                },
                new UiWhen
                {
                    Key = "sports-center-main",
                    Condition = () => controller?.SelectedGameKey.Value is null,
                    Content = () => new UiFragment
                    {
                        Key = "main-wide",
                        Children =
                        [
                            SportRow(registry, configuration, controller, artwork),
                            CompetitionRowWhen(registry, configuration, onCompetitionSelected),
                            new UiStack
                            {
                                Key = "wide-columns",
                                Fill = true,
                                Direction = UiComponentDirections.Horizontal,
                                Gap = UiSize.FromBasis(0.012),
                                Children =
                                [
                                    new UiStack
                                    {
                                        Key = "wide-sidebar",
                                        MainSize = UiSize.FromBasis(0.28),
                                        Background = SidebarBackground,
                                        Padding = UiSize.FromBasis(0.01),
                                        Gap = UiSize.FromBasis(0.008),
                                        Children =
                                        [
                                            new UiTextRun
                                            {
                                                Key = "wide-teams-label",
                                                Text = Strings.SportsCenter.TeamsLabel(),
                                                Size = 0.032,
                                                Weight = UiComponentTextWeights.SemiBold,
                                                Color = SecondaryText,
                                            },
                                            TeamFilterVertical(registry, configuration, "wide"),
                                        ],
                                    },
                                    new UiWhen
                                    {
                                        Key = "team-mode",
                                        Condition = () => IsTeamMode(configuration) && teamSchedule is not null,
                                        Content = () => teamSchedule is { } team
                                            ? HockeyTeamScheduleView.Build(configuration, team, controller, "wide")
                                            : Message("team-mode-unavailable", Strings.Widget.TeamScheduleUnavailable()),
                                    },
                                    new UiWhen
                                    {
                                        Key = "general-mode",
                                        Condition = () => !IsTeamMode(configuration) || teamSchedule is null,
                                        Content = () => new UiFragment
                                        {
                                            Key = "general-wide",
                                            Children =
                                            [
                                                StateFilterRow(configuration, "wide"),
                                                GameList(registry, configuration, controller, "wide", fill: true),
                                            ],
                                        },
                                    },
                                ],
                            },
                        ],
                    },
                },
            ]);

    private static bool IsTeamMode(UiState<HockeyScoreboardConfiguration> configuration) =>
        IsTeamMode(configuration.Value);

    private static bool IsTeamMode(HockeyScoreboardConfiguration configuration) =>
        !configuration.IsAllTeams && configuration.Teams.Count == 1;

    private static UiStack Shell(
        SportsRegistry registry,
        UiState<HockeyScoreboardConfiguration> configuration,
        UiSurface surface,
        string key,
        SportArtwork artwork,
        UiState<bool> sourceOpen,
        IReadOnlyList<UiElement> content) =>
        new()
        {
            Key = $"sports-center-{key}",
            Background = Background,
            Padding = UiWidgetSafeArea.For(surface),
            Gap = UiSize.FromBasis(0.014),
            Children =
            [
                Header(registry, configuration, artwork, sourceOpen),
                new UiWhen
                {
                    Key = $"source-open-{key}",
                    Condition = () => sourceOpen.Value,
                    Content = () => SportSourceInfo.BuildPanel(
                        () => SnapshotFor(registry, configuration.Value),
                        configuration.Value.SportId,
                        artwork,
                        () => sourceOpen.Value = false,
                        key),
                },
                new UiWhen
                {
                    Key = $"content-{key}",
                    Condition = () => !sourceOpen.Value,
                    Content = () => new UiFragment
                    {
                        Key = $"content-fragment-{key}",
                        Children = content,
                    },
                },
                Attribution(configuration),
            ],
        };

    private static UiStack Header(
        SportsRegistry registry,
        UiState<HockeyScoreboardConfiguration> configuration,
        SportArtwork artwork,
        UiState<bool> sourceOpen)
    {
        var headerChildren = new List<UiElement>();
        if (SportSourceInfo.Icon(artwork, "multisport", 0.075) is { } sportIcon)
        {
            headerChildren.Add(sportIcon with { Key = "sport-icon" });
        }

        headerChildren.Add(new UiStack
        {
            Key = "heading",
            Gap = UiSize.FromBasis(0.004),
            Children =
            [
                new UiTextRun
                {
                    Key = "title",
                    Text = Strings.SportsCenter.Title(),
                    Size = 0.056,
                    Weight = UiComponentTextWeights.Bold,
                    Color = PrimaryText,
                },
                new UiTextRun
                {
                    Key = "subtitle",
                    Text = UiText.From(() => Subtitle(registry, configuration.Value)),
                    Size = 0.032,
                    Color = SecondaryText,
                    MaxLines = 1,
                },
            ],
        });

        headerChildren.Add(new UiStack
        {
            Key = "header-actions",
            Direction = UiComponentDirections.Horizontal,
            Align = UiComponentAlignments.Center,
            Gap = UiSize.FromBasis(0.008),
            Children =
            [
                SportSourceInfo.ToggleButton(
                    () => sourceOpen.Value = !sourceOpen.Value),
                CloseButton(),
            ],
        });

        return new UiStack
        {
            Key = "header",
            Direction = UiComponentDirections.Horizontal,
            Justify = UiComponentJustify.SpaceBetween,
            Align = UiComponentAlignments.Center,
            Children = headerChildren,
        };
    }

    private static UiButton CloseButton() =>
        new()
        {
            Key = "close",
            Answer = UiValue.Of("close"),
            Background = ChipBackground,
            Padding = UiSize.FromBasis(0.014),
            Events = [UiEventHandler.On(UiComponentEvents.Press, () => { })],
            Children =
            [
                new UiTextRun
                {
                    Key = "close-label",
                    Text = Strings.SportsCenter.Close(),
                    Size = 0.034,
                    Color = PrimaryText,
                },
            ],
        };

    private static UiStack SportRow(
        SportsRegistry registry,
        UiState<HockeyScoreboardConfiguration> configuration,
        GameCenterController? controller,
        SportArtwork artwork) =>
        new()
        {
            Key = "sport-row",
            Direction = UiComponentDirections.Horizontal,
            Align = UiComponentAlignments.Center,
            Gap = UiSize.FromBasis(0.012),
            Children =
            [
                new UiTextRun
                {
                    Key = "sport-label",
                    Text = Strings.SportsCenter.SportLabel(),
                    Size = 0.03,
                    Color = SecondaryText,
                },
                .. registry.All.Select(provider => SportChip(provider, configuration, controller, artwork)),
            ],
        };

    private static UiButton SportChip(
        ISportsScoreboardService provider,
        UiState<HockeyScoreboardConfiguration> configuration,
        GameCenterController? controller,
        SportArtwork artwork)
    {
        var children = new List<UiElement>();
        if (SportSourceInfo.Icon(artwork, provider.SportId, 0.05) is { } sportIcon)
        {
            children.Add(sportIcon with { Key = "icon" });
        }

        children.Add(new UiTextRun
        {
            Key = "label",
            Text = provider.DisplayName,
            Size = 0.034,
            Weight = UiComponentTextWeights.SemiBold,
            Color = PrimaryText,
        });

        return new UiButton
        {
            Key = $"sport-{provider.SportId}",
            Background = UiValue.From(() => string.Equals(
                configuration.Value.SportId,
                provider.SportId,
                StringComparison.Ordinal)
                ? SelectedChip
                : ChipBackground),
            Padding = UiSize.FromBasis(0.012),
            Events =
            [
                UiEventHandler.On(
                    UiComponentEvents.Press,
                    () => SwitchSport(configuration, provider, controller)),
            ],
            Children = children,
        };
    }

    private static void SwitchSport(
        UiState<HockeyScoreboardConfiguration> configuration,
        ISportsScoreboardService provider,
        GameCenterController? controller)
    {
        if (string.Equals(
            configuration.Value.SportId,
            provider.SportId,
            StringComparison.Ordinal))
        {
            return;
        }

        controller?.Clear();

        if (provider is ISoccerScoreboardService soccer)
        {
            var competition = soccer.ResolveCompetition(
                configuration.Value.CompetitionId,
                configuration.Value.Season);
            configuration.Value = configuration.Value with
            {
                SportId = provider.SportId,
                CompetitionId = competition.CompetitionId,
                Season = competition.Season,
                TeamScope = HockeyScoreboardConfiguration.TeamScopeAll,
                Teams = [],
            };
            return;
        }

        configuration.Value = configuration.Value with
        {
            SportId = provider.SportId,
            TeamScope = HockeyScoreboardConfiguration.TeamScopeAll,
            Teams = [],
        };
    }

    private static UiWhen CompetitionRowWhen(
        SportsRegistry registry,
        UiState<HockeyScoreboardConfiguration> configuration,
        Action<string, int>? onCompetitionSelected) =>
        new()
        {
            Key = "competition-row",
            Condition = () => string.Equals(
                configuration.Value.SportId,
                SportsIds.Soccer,
                StringComparison.Ordinal),
            Content = () => CompetitionRow(registry, configuration, onCompetitionSelected),
        };

    private static UiStack CompetitionRow(
        SportsRegistry registry,
        UiState<HockeyScoreboardConfiguration> configuration,
        Action<string, int>? onCompetitionSelected) =>
        new()
        {
            Key = "competition-row-content",
            Direction = UiComponentDirections.Horizontal,
            Align = UiComponentAlignments.Center,
            Gap = UiSize.FromBasis(0.008),
            Children =
            [
                new UiTextRun
                {
                    Key = "competition-label",
                    Text = Strings.SportsCenter.CompetitionLabel(),
                    Size = 0.03,
                    Color = SecondaryText,
                },
                .. Competitions(registry).Select(competition => CompetitionChip(
                    configuration,
                    competition,
                    onCompetitionSelected)),
            ],
        };

    private static UiButton CompetitionChip(
        UiState<HockeyScoreboardConfiguration> configuration,
        SportCompetition competition,
        Action<string, int>? onCompetitionSelected) =>
        new()
        {
            Key = $"competition-{competition.CompetitionId}",
            Background = UiValue.From(() => string.Equals(
                configuration.Value.CompetitionId,
                competition.CompetitionId,
                StringComparison.OrdinalIgnoreCase)
                ? SelectedChip
                : ChipBackground),
            Padding = UiSize.FromBasis(0.01),
            Events =
            [
                UiEventHandler.On(
                    UiComponentEvents.Press,
                    () => SelectCompetition(configuration, competition, onCompetitionSelected)),
            ],
            Children =
            [
                new UiTextRun
                {
                    Key = "label",
                    Text = competition.CompetitionName,
                    Size = 0.03,
                    Color = PrimaryText,
                    MaxLines = 1,
                },
            ],
        };

    private static void SelectCompetition(
        UiState<HockeyScoreboardConfiguration> configuration,
        SportCompetition competition,
        Action<string, int>? onCompetitionSelected)
    {
        onCompetitionSelected?.Invoke(competition.CompetitionId, competition.Season);
        configuration.Value = configuration.Value with
        {
            SportId = SportsIds.Soccer,
            CompetitionId = competition.CompetitionId,
            Season = competition.Season,
            TeamScope = HockeyScoreboardConfiguration.TeamScopeAll,
            Teams = [],
        };
    }

    private static IReadOnlyList<SportCompetition> Competitions(SportsRegistry registry) =>
        registry.Get(SportsIds.Soccer) is ISoccerScoreboardService soccer
            ? soccer.Competitions
            : [];

    private static UiWhen Attribution(
        UiState<HockeyScoreboardConfiguration> configuration) =>
        new()
        {
            Key = "data-source",
            Condition = () => string.Equals(
                configuration.Value.SportId,
                SportsIds.Soccer,
                StringComparison.Ordinal),
            Content = () => new UiTextRun
            {
                Key = "data-source-text",
                Text = Strings.SportsCenter.DataSource(),
                Size = 0.026,
                Color = SecondaryText,
                Wrap = true,
                MaxLines = 2,
            },
        };

    private static UiStack StateFilterRow(
        UiState<HockeyScoreboardConfiguration> configuration,
        string key) =>
        new()
        {
            Key = $"state-filter-{key}",
            Direction = UiComponentDirections.Horizontal,
            Align = UiComponentAlignments.Center,
            Gap = UiSize.FromBasis(0.008),
            Children =
            [
                StateChip(
                    configuration,
                    "live",
                    Strings.States.Live(),
                    value => value.ShowLive,
                    (value, enabled) => value with { ShowLive = enabled }),
                StateChip(
                    configuration,
                    "scheduled",
                    Strings.States.Scheduled(),
                    value => value.ShowScheduled,
                    (value, enabled) => value with { ShowScheduled = enabled }),
                StateChip(
                    configuration,
                    "final",
                    Strings.States.Final(),
                    value => value.ShowFinal,
                    (value, enabled) => value with { ShowFinal = enabled }),
            ],
        };

    private static UiButton StateChip(
        UiState<HockeyScoreboardConfiguration> configuration,
        string key,
        LocalizedText label,
        Func<HockeyScoreboardConfiguration, bool> get,
        Func<HockeyScoreboardConfiguration, bool, HockeyScoreboardConfiguration> with) =>
        new()
        {
            Key = $"state-{key}",
            Background = UiValue.From(() => get(configuration.Value) ? SelectedChip : ChipBackground),
            Padding = UiSize.FromBasis(0.012),
            Events =
            [
                UiEventHandler.On(
                    UiComponentEvents.Press,
                    () => configuration.Value = with(configuration.Value, !get(configuration.Value))),
            ],
            Children =
            [
                new UiTextRun
                {
                    Key = "label",
                    Text = label,
                    Size = 0.03,
                    Color = PrimaryText,
                },
            ],
        };

    private static UiList TeamFilterHorizontal(
        SportsRegistry registry,
        UiState<HockeyScoreboardConfiguration> configuration,
        string key) =>
        new()
        {
            Key = $"team-filter-{key}",
            Direction = UiComponentDirections.Horizontal,
            RequiredComponentVersion = 2,
            MainSize = UiSize.FromBasis(HockeyUiPrimitives.TeamFilterHorizontalHeight),
            Gap = UiSize.FromBasis(0.01),
            Padding = UiSize.FromBasis(0.008),
            Background = SidebarBackground,
            Fallback = TeamFilterVertical(registry, configuration, $"{key}-fallback"),
            Children =
            [
                new UiRepeat<TeamFilterOption>
                {
                    Key = "teams",
                    Items = UiValue.From<IReadOnlyList<TeamFilterOption>>(
                        () => TeamOptions(registry, configuration.Value)),
                    KeySelector = team => team.Value,
                    Template = (team, _) => TeamChip(registry, configuration, team),
                },
            ],
        };

    private static UiList TeamFilterVertical(
        SportsRegistry registry,
        UiState<HockeyScoreboardConfiguration> configuration,
        string key) =>
        new()
        {
            Key = $"team-filter-vertical-{key}",
            Fill = true,
            Gap = UiSize.FromBasis(0.008),
            Padding = UiSize.FromBasis(0.008),
            Background = SidebarBackground,
            Children =
            [
                new UiRepeat<TeamFilterOption>
                {
                    Key = "teams",
                    Items = UiValue.From<IReadOnlyList<TeamFilterOption>>(
                        () => TeamOptions(registry, configuration.Value)),
                    KeySelector = team => team.Value,
                    Template = (team, _) => TeamChip(registry, configuration, team),
                },
            ],
        };

    private static UiButton TeamChip(
        SportsRegistry registry,
        UiState<HockeyScoreboardConfiguration> configuration,
        TeamFilterOption team) =>
        new()
        {
            Key = $"team-{team.Value}",
            Background = UiValue.From(() => IsTeamSelected(configuration.Value, team.Value)
                ? SelectedChip
                : ChipBackground),
            Padding = UiSize.FromBasis(0.01),
            Events =
            [
                UiEventHandler.On(
                    UiComponentEvents.Press,
                    () => ToggleTeam(configuration, team.Value)),
            ],
            Children =
            [
                new UiTextRun
                {
                    Key = "label",
                    Text = team.Label,
                    Size = 0.03,
                    Color = PrimaryText,
                    MaxLines = 1,
                },
            ],
        };

    private static bool IsTeamSelected(
        HockeyScoreboardConfiguration configuration,
        string value)
    {
        if (value == HockeyScoreboardConfiguration.TeamScopeAll)
        {
            return configuration.IsAllTeams;
        }

        return !configuration.IsAllTeams
            && configuration.Teams.Contains(value, StringComparer.Ordinal);
    }

    private static void ToggleTeam(
        UiState<HockeyScoreboardConfiguration> configuration,
        string value)
    {
        var current = configuration.Value;

        if (value == HockeyScoreboardConfiguration.TeamScopeAll)
        {
            configuration.Value = current with
            {
                TeamScope = HockeyScoreboardConfiguration.TeamScopeAll,
                Teams = [],
            };
            return;
        }

        if (current.IsAllTeams)
        {
            configuration.Value = current with
            {
                TeamScope = HockeyScoreboardConfiguration.TeamScopeSelected,
                Teams = [value],
            };
            return;
        }

        var teams = current.Teams.ToList();
        if (!teams.Remove(value))
        {
            teams.Add(value);
        }

        configuration.Value = current with
        {
            TeamScope = teams.Count == 0
                ? HockeyScoreboardConfiguration.TeamScopeAll
                : HockeyScoreboardConfiguration.TeamScopeSelected,
            Teams = teams,
        };
    }

    private static UiStack GameList(
        SportsRegistry registry,
        UiState<HockeyScoreboardConfiguration> configuration,
        GameCenterController? controller,
        string key,
        bool fill) =>
        new()
        {
            Key = $"games-panel-{key}",
            Fill = fill,
            Gap = UiSize.FromBasis(0.012),
            Background = SidebarBackground,
            Padding = UiSize.FromBasis(0.012),
            Children =
            [
                new UiWhen
                {
                    Key = $"loading-{key}",
                    Condition = () => ProviderState(registry, configuration).Status
                        == SportsDataStatus.Loading
                        && !ProviderState(registry, configuration).HasGames,
                    Content = () => Message($"loading-{key}", Strings.Widget.Loading()),
                },
                new UiWhen
                {
                    Key = $"unavailable-{key}",
                    Condition = () => ProviderState(registry, configuration).Status
                        == SportsDataStatus.Unavailable
                        && !ProviderState(registry, configuration).HasGames,
                    Content = () => Message($"unavailable-{key}", Strings.Widget.Unavailable()),
                },
                new UiWhen
                {
                    Key = $"empty-{key}",
                    Condition = () => ProviderState(registry, configuration).Status
                        != SportsDataStatus.Loading
                        && ProviderState(registry, configuration).Status
                        != SportsDataStatus.Unavailable
                        && VisibleGames(registry, configuration).Count == 0,
                    Content = () => Message(
                        $"empty-{key}",
                        () => EmptyMessage(registry, configuration)),
                },
                new UiWhen
                {
                    Key = $"rows-{key}",
                    Condition = () => VisibleGames(registry, configuration).Count > 0,
                    Content = () => new UiList
                    {
                        Key = $"games-{key}",
                        Fill = true,
                        Gap = UiSize.FromBasis(0.012),
                        Children =
                        [
                            new UiRepeat<SportGame>
                            {
                                Key = "rows",
                                Items = UiValue.From<IReadOnlyList<SportGame>>(
                                    () => VisibleGames(registry, configuration)),
                                KeySelector = game => game.GameKey,
                                Template = (game, _) => GameRow(registry, configuration, controller, game),
                            },
                        ],
                    },
                },
            ],
        };

    private static SportsScoreboardSnapshot ProviderState(
        SportsRegistry registry,
        UiState<HockeyScoreboardConfiguration> configuration) =>
        SnapshotFor(registry, configuration.Value);

    private static string? GameDate(
        SportsRegistry registry,
        HockeyScoreboardConfiguration configuration)
    {
        var date = SnapshotFor(registry, configuration).Date;
        return date == default
            ? null
            : date.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
    }

    private static SportsScoreboardSnapshot SnapshotFor(
        SportsRegistry registry,
        HockeyScoreboardConfiguration configuration)
    {
        var provider = registry.Get(configuration.SportId);
        if (provider is ISoccerScoreboardService soccer)
        {
            var competition = soccer.ResolveCompetition(
                configuration.CompetitionId,
                configuration.Season);
            return soccer.StateFor(competition.CompetitionId, competition.Season).Value;
        }

        return provider.SportsState.Value;
    }

    private static IReadOnlyList<SportGame> VisibleGames(
        SportsRegistry registry,
        UiState<HockeyScoreboardConfiguration> configuration) =>
        configuration.Value.Filter(ProviderState(registry, configuration));

    private static LocalizedString EmptyMessage(
        SportsRegistry registry,
        UiState<HockeyScoreboardConfiguration> configuration)
    {
        var snapshot = ProviderState(registry, configuration);
        var value = configuration.Value;
        if (!value.HasAnyStateFilter)
        {
            return Strings.Widget.NoStates();
        }

        if (!value.IsAllTeams && value.Teams.Count == 0)
        {
            return Strings.Widget.NoTeams();
        }

        return snapshot.Games.Count > 0
            ? Strings.Widget.NoMatchingGames()
            : Strings.Widget.NoGames();
    }

    private static UiTextRun Message(string key, LocalizedText text) =>
        new()
        {
            Key = key,
            Text = text,
            Size = 0.052,
            Color = SecondaryText,
            Align = UiComponentAlignments.Center,
            Wrap = true,
        };

    /// <summary>
    /// A message whose text is re-evaluated from the current filter and provider state. The plain
    /// <see cref="Message(string, LocalizedText)"/> overload freezes the text at materialization
    /// time, which leaves the previous filter's empty message on screen after a filter change.
    /// </summary>
    private static UiTextRun Message(string key, Func<LocalizedString> text) =>
        new()
        {
            Key = key,
            Text = UiText.FromLocalized(text),
            Size = 0.052,
            Color = SecondaryText,
            Align = UiComponentAlignments.Center,
            Wrap = true,
        };

    private static UiButton GameRow(
        SportsRegistry registry,
        UiState<HockeyScoreboardConfiguration> configuration,
        GameCenterController? controller,
        SportGame game)
    {
        var children = new List<UiElement>
        {
            TeamScoreRow(
                registry,
                configuration,
                "away",
                game.AwayName,
                game.AwayAbbreviation,
                game.AwayScore),
            TeamScoreRow(
                registry,
                configuration,
                "home",
                game.HomeName,
                game.HomeAbbreviation,
                game.HomeScore),
            StatusFooter(game),
        };

        if (string.Equals(game.SportId, SportsIds.Soccer, StringComparison.Ordinal))
        {
            var meta = Join(
                game.Soccer?.CompetitionName,
                game.Soccer?.MatchdayOrGroup);
            if (meta.Length > 0)
            {
                children.Add(DetailText("meta", meta));
            }

            var stages = SoccerStageLine(game.Soccer);
            if (stages.Length > 0)
            {
                children.Add(DetailText("stages", stages));
            }

            var goals = SoccerGoalsLine(game.Soccer);
            if (goals.Length > 0)
            {
                children.Add(DetailText("goals", goals));
            }
        }

        return new UiButton
        {
            Key = $"game-{game.GameKey}",
            Background = RowBackground,
            Padding = UiSize.FromBasis(0.014),
            Gap = UiSize.FromBasis(0.006),
            Events =
            [
                UiEventHandler.On(
                    UiComponentEvents.Press,
                    () => controller?.Select(
                        game.GameKey,
                        game.AwayAbbreviation,
                        game.HomeAbbreviation,
                        game)),
            ],
            Children = children,
        };
    }

    /// <summary>
    /// Status dot, status text and a visible open affordance. The whole card is the button, so the
    /// chevron is only a hint that the row is tappable; it has no separate interaction.
    /// </summary>
    private static UiStack StatusFooter(SportGame game) =>
        new()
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
                    Text = game.StatusLine ?? string.Empty,
                    Size = 0.034,
                    Color = StatusColor(game),
                    RowWeight = 1,
                    MaxLines = 1,
                    Wrap = false,
                },
                new UiTextRun
                {
                    Key = "open",
                    Text = "›",
                    Size = 0.052,
                    Color = MutedText,
                    Align = UiComponentAlignments.End,
                    MaxLines = 1,
                },
            ],
        };

    private static UiTextRun DetailText(string key, string text) =>
        new()
        {
            Key = key,
            Text = text,
            Size = 0.028,
            Color = SecondaryText,
            Wrap = true,
            MaxLines = 2,
        };

    private static string Join(params string?[] values) =>
        string.Join(
            " · ",
            values.Where(value => !string.IsNullOrWhiteSpace(value)));

    private static string SoccerStageLine(SoccerMatchDetails? details)
    {
        if (details is null)
        {
            return string.Empty;
        }

        var parts = new List<string>(4);
        if (details.HasHalfTime
            && details.HalfTimeHome is { } halfHome
            && details.HalfTimeAway is { } halfAway)
        {
            parts.Add($"HT {halfHome}–{halfAway}");
        }

        if (details.HasFullTime
            && details.FullTimeHome is { } fullHome
            && details.FullTimeAway is { } fullAway)
        {
            parts.Add($"FT {fullHome}–{fullAway}");
        }

        if (details.HasExtraTime
            && details.ExtraTimeHome is { } extraHome
            && details.ExtraTimeAway is { } extraAway)
        {
            parts.Add($"AET {extraHome}–{extraAway}");
        }

        if (details.HasPenalties
            && details.PenaltyHome is { } penaltyHome
            && details.PenaltyAway is { } penaltyAway)
        {
            parts.Add($"Pens {penaltyHome}–{penaltyAway}");
        }

        return string.Join(" · ", parts);
    }

    private static string SoccerGoalsLine(SoccerMatchDetails? details)
    {
        if (details is null)
        {
            return string.Empty;
        }

        var goals = new List<string>(4);
        foreach (var goal in details.Goals)
        {
            if (goals.Count >= 4)
            {
                break;
            }

            if (goal.Minute is { } minute)
            {
                goals.Add(string.IsNullOrWhiteSpace(goal.Scorer)
                    ? $"{minute}'"
                    : $"{minute}' {goal.Scorer}");
            }
            else if (!string.IsNullOrWhiteSpace(goal.Scorer))
            {
                goals.Add(goal.Scorer!);
            }
        }

        return goals.Count == 0
            ? string.Empty
            : $"Goals: {string.Join(", ", goals)}";
    }

    private static UiGrid TeamScoreRow(
        SportsRegistry registry,
        UiState<HockeyScoreboardConfiguration> configuration,
        string key,
        string? fullName,
        string abbreviation,
        int? score)
    {
        var name = fullName ?? TeamName(registry, configuration.Value, abbreviation);
        var initials = HockeyUiPrimitives.Initials(abbreviation, name);
        var style = HockeyGameCenterView.ScoreStyle(configuration.Value.GameCenterPreset);
        return new UiGrid
        {
            Key = $"{key}-r",
            Columns = UiValue.Of(HockeyUiPrimitives.TeamGridColumns),
            Rows = UiValue.Of(1),
            Gap = UiSize.FromBasis(0.004),
            Padding = UiSize.None(),
            MainSize = UiSize.FromBasis(style.Height),
            Children =
            [
                new UiStack
                {
                    Key = $"{key}-bc",
                    ColumnSpan = UiValue.Of(HockeyUiPrimitives.TeamBadgeColumnSpan),
                    Direction = UiComponentDirections.Horizontal,
                    Align = UiComponentAlignments.Center,
                    Justify = UiComponentJustify.Start,
                    Children =
                    [
                        new UiStack
                        {
                            Key = $"{key}-b",
                            MainSize = UiSize.FromBasis(HockeyUiPrimitives.TeamBadgeWidth),
                            Background = BadgeBackground,
                            Padding = UiSize.FromBasis(0.008),
                            Align = UiComponentAlignments.Center,
                            Justify = UiComponentJustify.Center,
                            Children =
                            [
                                new UiTextRun
                                {
                                    Key = $"{key}-bt",
                                    Text = initials,
                                    Size = 0.028,
                                    Weight = UiComponentTextWeights.Bold,
                                    Color = PrimaryText,
                                    Align = UiComponentAlignments.Center,
                                    MaxLines = 1,
                                },
                            ],
                        },
                    ],
                },
                new UiStack
                {
                    Key = $"{key}-nc",
                    ColumnSpan = UiValue.Of(HockeyUiPrimitives.TeamNameColumnSpan),
                    Direction = UiComponentDirections.Vertical,
                    Align = UiComponentAlignments.Start,
                    Justify = UiComponentJustify.Center,
                    Children =
                    [
                        new UiTextRun
                        {
                            Key = $"{key}-name",
                            Text = name,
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
                    Key = $"{key}-sc",
                    ColumnSpan = UiValue.Of(HockeyUiPrimitives.TeamScoreColumnSpan),
                    Direction = UiComponentDirections.Vertical,
                    Align = UiComponentAlignments.End,
                    Justify = UiComponentJustify.Center,
                    Children =
                    [
                        new UiTextRun
                        {
                            Key = $"{key}-score",
                            Text = score?.ToString(CultureInfo.InvariantCulture) ?? "–",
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

    private static string Subtitle(
        SportsRegistry registry,
        HockeyScoreboardConfiguration configuration)
    {
        var provider = registry.Get(configuration.SportId);
        var snapshot = SnapshotFor(registry, configuration);
        var team = configuration.IsAllTeams
            ? "All games"
            : configuration.Teams.Count switch
            {
                0 => "No teams",
                1 => string.Equals(
                    configuration.SportId,
                    SportsIds.Soccer,
                    StringComparison.Ordinal)
                    ? "1 team"
                    : TeamName(registry, configuration, configuration.Teams[0]),
                _ => $"{configuration.Teams.Count} teams",
            };
        var parts = new List<string> { provider.DisplayName };
        if (string.Equals(configuration.SportId, SportsIds.Soccer, StringComparison.Ordinal)
            && !string.IsNullOrWhiteSpace(snapshot.CompetitionName))
        {
            parts.Add(snapshot.CompetitionName);
        }

        parts.Add(team);
        if (!IsTeamMode(configuration))
        {
            if (!configuration.HasAnyStateFilter)
            {
                parts.Add("No states");
            }
            else if (!(configuration.ShowLive && configuration.ShowScheduled && configuration.ShowFinal))
            {
                parts.Add(StateSummary(configuration));
            }
        }

        var visible = configuration.Filter(snapshot);
        var live = visible.Count(game => game.IsLive);
        var inProgress = visible.Count(game => game.IsInProgress);
        if (live > 0)
        {
            parts.Add($"{live} LIVE");
        }
        else if (inProgress > 0)
        {
            parts.Add($"{inProgress} in progress");
        }

        if (snapshot.Status == SportsDataStatus.Stale)
        {
            parts.Add("STALE");
        }

        return string.Join(" · ", parts);
    }

    private static string StateSummary(HockeyScoreboardConfiguration configuration)
    {
        var states = new List<string>(3);
        if (configuration.ShowLive)
        {
            states.Add("Live");
        }

        if (configuration.ShowScheduled)
        {
            states.Add("Scheduled");
        }

        if (configuration.ShowFinal)
        {
            states.Add("Final");
        }

        return states.Count == 0 ? "No states" : string.Join(" + ", states);
    }

    private static string StatusColor(SportGame game)
    {
        if (game.IsInProgress)
        {
            return WarningAccent;
        }

        if (game.IsLive)
        {
            return string.Equals(game.StatusText, "Halftime", StringComparison.Ordinal)
                || HockeyStatusLabels.IsIntermission(game.StatusText)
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

    private static List<TeamFilterOption> TeamOptions(
        SportsRegistry registry,
        HockeyScoreboardConfiguration configuration)
    {
        var provider = registry.Get(configuration.SportId);
        var teams = provider is ISoccerScoreboardService soccer
            ? soccer.TeamsFor(
                configuration.CompetitionId ?? string.Empty,
                configuration.Season)
            : provider.Teams;
        var options = new List<TeamFilterOption>(teams.Count + 1)
        {
            new(HockeyScoreboardConfiguration.TeamScopeAll, "All games"),
        };
        options.AddRange(teams.Select(team =>
            new TeamFilterOption(team.Abbreviation, team.Name)));
        return options;
    }

    private static string TeamName(
        SportsRegistry registry,
        HockeyScoreboardConfiguration configuration,
        string abbreviation)
    {
        var provider = registry.Get(configuration.SportId);
        var teams = provider is ISoccerScoreboardService soccer
            ? soccer.TeamsFor(
                configuration.CompetitionId ?? string.Empty,
                configuration.Season)
            : provider.Teams;
        return teams.FirstOrDefault(team => string.Equals(
            team.Abbreviation,
            abbreviation,
            StringComparison.Ordinal))?.Name
            ?? abbreviation;
    }

    private sealed record TeamFilterOption(string Value, string Label);
}
