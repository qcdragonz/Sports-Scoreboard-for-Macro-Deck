using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using HockeyLiveScores.Nhl;
using HockeyLiveScores.Runtime;
using HockeyLiveScores.Sports;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Ui;
using MacroDeck.Sdk.Widgets;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class SportsCenterTests
{
    private const string WidgetType = "com.example.hockey-live-scores::scoreboard";
    private static readonly string[] NbaWidgetTeams = ["GS"];
    private static readonly string[] SoccerTeams = ["1", "2"];
    private static readonly string[] SoccerProviderTeamIds = ["2617"];
    private static readonly IReadOnlyList<SportTeam> PremierLeagueTeams =
    [
        new SportTeam("1", "FC Arsenal") { ShortName = "Arsenal" },
        new SportTeam("2", "Liverpool") { ShortName = "Liverpool" },
    ];
    private static readonly IReadOnlyList<SportTeam> BundesligaTeams =
    [
        new SportTeam("10", "FC Bayern") { ShortName = "Bayern" },
        new SportTeam("20", "Dortmund") { ShortName = "Dortmund" },
    ];

    [Fact]
    public async Task DefaultShortPress_OpensTheNativeModalWithTheWidgetTeam()
    {
        var api = new StubWidgetApi();
        api.SetData("widget-1", WidgetType, JsonSerializer.SerializeToElement(new { team = "MTL" }));
        var service = new StubScoreboardService();
        var widget = new HockeyScoreboardWidget(service);
        widget.AttachHostWidgets(api);
        var ui = new CapturingUiInteractions();

        var result = await ExecuteAsync(
            new SportsCenterAction(widget),
            new ActionExecutionContext
            {
                Parameters = new Dictionary<string, object>(),
                OwnerWidgetId = "widget-1",
                OriginClientId = "client-1",
                Ui = ui,
                CancellationToken = TestContext.Current.CancellationToken,
            });

        Assert.Equal(ActionResultStatus.Succeeded, result.Status);
        Assert.Equal("client-1", ui.OriginClientId);
        Assert.NotNull(ui.Modal);
        Assert.Equal(HockeyScoreboardWidget.SportsCenterViewId, ui.Modal!.ViewId);
        Assert.Equal(
            HockeyScoreboardConfiguration.TeamScopeSelected,
            ui.Modal.Data![HockeyScoreboardConfiguration.TeamScopeKey].GetString());
        Assert.Equal(
            ["MTL"],
            ui.Modal.Data![HockeyScoreboardConfiguration.TeamsKey]
                .EnumerateArray()
                .Select(item => item.GetString()));
        Assert.Equal("widget-1", ui.Modal.Data![HockeyScoreboardWidget.ModalWidgetIdKey].GetString());
    }

    [Fact]
    public async Task DefaultShortPress_AllWidgetPassesAllAndDoesNotWriteConfiguration()
    {
        var api = new StubWidgetApi();
        var original = JsonSerializer.SerializeToElement(new { team = "all" });
        api.SetData("widget-1", WidgetType, original);
        var widget = new HockeyScoreboardWidget(new StubScoreboardService());
        widget.AttachHostWidgets(api);
        var ui = new CapturingUiInteractions();

        var result = await ExecuteAsync(
            new SportsCenterAction(widget),
            new ActionExecutionContext
            {
                Parameters = new Dictionary<string, object>(),
                OwnerWidgetId = "widget-1",
                OriginClientId = "client-1",
                Ui = ui,
                CancellationToken = TestContext.Current.CancellationToken,
            });

        Assert.Equal(ActionResultStatus.Succeeded, result.Status);
        Assert.Equal(
            HockeyScoreboardConfiguration.TeamScopeAll,
            ui.Modal!.Data![HockeyScoreboardConfiguration.TeamScopeKey].GetString());
        Assert.Equal("all", api.GetData("widget-1")!.Data.GetProperty("team").GetString());
    }

    [Fact]
    public async Task DefaultShortPress_NbaWidgetPassesSportAndNbaTeams()
    {
        var api = new StubWidgetApi();
        api.SetData("widget-1", WidgetType, JsonSerializer.SerializeToElement(new
        {
            sport = "nba",
            teamScope = "selected",
            teams = NbaWidgetTeams,
        }));
        var widget = new HockeyScoreboardWidget(new StubScoreboardService());
        widget.AttachHostWidgets(api);
        var ui = new CapturingUiInteractions();

        var result = await ExecuteAsync(
            new SportsCenterAction(widget),
            new ActionExecutionContext
            {
                Parameters = new Dictionary<string, object>(),
                OwnerWidgetId = "widget-1",
                OriginClientId = "client-1",
                Ui = ui,
                CancellationToken = TestContext.Current.CancellationToken,
            });

        Assert.Equal(ActionResultStatus.Succeeded, result.Status);
        Assert.Equal("nba", ui.Modal!.Data![HockeyScoreboardConfiguration.SportKey].GetString());
        Assert.Equal(
            ["GS"],
            ui.Modal.Data![HockeyScoreboardConfiguration.TeamsKey]
                .EnumerateArray()
                .Select(item => item.GetString()));
    }

    [Fact]
    public async Task DefaultShortPress_WithoutAClientIsANoOp()
    {
        var widget = new HockeyScoreboardWidget(new StubScoreboardService());
        var result = await ExecuteAsync(
            new SportsCenterAction(widget),
            new ActionExecutionContext
            {
                Parameters = new Dictionary<string, object>(),
                OwnerWidgetId = "widget-1",
                Ui = null,
                CancellationToken = TestContext.Current.CancellationToken,
            });

        Assert.Equal(ActionResultStatus.Succeeded, result.Status);
    }

    [Fact]
    public async Task DefaultShortPress_WithoutAWidgetFailsWithLocalizedError()
    {
        var widget = new HockeyScoreboardWidget(new StubScoreboardService());
        var result = await ExecuteAsync(
            new SportsCenterAction(widget),
            new ActionExecutionContext
            {
                Parameters = new Dictionary<string, object>(),
                Ui = new CapturingUiInteractions(),
                CancellationToken = TestContext.Current.CancellationToken,
            });

        Assert.Equal(ActionResultStatus.Failed, result.Status);
        Assert.Equal(ActionErrorCodes.InvalidParameter, result.ErrorCode);
    }

    [Fact]
    public void WidgetDeclaresTheNativeModalDefaultAndDialogSurface()
    {
        var widget = new HockeyScoreboardWidget(new StubScoreboardService());
        var descriptor = Assert.Single(widget.GetWidgetTypes());

        Assert.Equal(SportsCenterAction.ActionId, descriptor.DefaultShortPressAction?.ActionId);
        Assert.Contains(
            widget.Surfaces,
            surface => surface.Kind == UiSurfaceKinds.Dialog
                && surface.SessionMode == UiSessionModes.Exclusive);
    }

    [Fact]
    public void Modal_CloseButtonUsesTheNativeAnswerCompletion()
    {
        var surface = DialogSurface();
        var host = UiTestHost.Render(
            HockeySportsCenterView.Build(
                Registry(),
                new UiState<HockeyScoreboardConfiguration>(HockeyScoreboardConfiguration.Default),
                surface),
            surface);
        host.SetBox(8, 6);

        var close = Assert.Single(
            host.ByType("ui.button"),
            button => string.Equals(
                button.Property("answer")?.GetString(),
                "close",
                StringComparison.Ordinal));

        Assert.Equal("close", close.Property("answer")?.GetString());
    }

    [Fact]
    public void Modal_IntermissionShowsNumberedPeriodLabel()
    {
        var snapshot = new SportsScoreboardSnapshot
        {
            Date = new DateOnly(2026, 12, 6),
            Status = SportsDataStatus.Ok,
            Games =
            [
                Game("1", "BOS", "NYR", 1, 1, "2nd Intermission", NhlGameState.Live, isLive: true),
            ],
        };
        var registry = Registry(new UiState<SportsScoreboardSnapshot>(snapshot));
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default);
        var surface = DialogSurface();
        var host = UiTestHost.Render(
            HockeySportsCenterView.Build(registry, configuration, surface),
            surface);
        host.SetBox(8, 6);

        Assert.NotEmpty(host.ByText("2nd Intermission"));
    }

    [Fact]
    public void Modal_ResponsiveBreakpointUsesWidthAndHeight()
    {
        var surface = DialogSurface();
        var registry = Registry();
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default);
        using var controller = new GameCenterController(registry, configuration);
        controller.Select("1");
        var host = UiTestHost.Render(
            HockeySportsCenterView.Build(registry, configuration, surface, null, controller),
            surface);

        // The wide body adds the side statistics panel (`sd`). The header itself is the same
        // two-row grid at every width, so separate team scores are always present.
        host.SetBox(3, 6);
        Assert.DoesNotContain(host.ByType("ui.stack"), node => node.Id.EndsWith(".sd", StringComparison.Ordinal));
        Assert.True(host.ByText("2").Count > 0);

        // Tablet portrait: still the single-column tree even though it is wide in reference cells.
        host.SetBox(6.7, 10);
        Assert.DoesNotContain(host.ByType("ui.stack"), node => node.Id.EndsWith(".sd", StringComparison.Ordinal));
        Assert.True(host.ByText("2").Count > 0);

        // Tablet landscape: still the full-width single-column tree.
        host.SetBox(10, 6.7);
        Assert.DoesNotContain(host.ByType("ui.stack"), node => node.Id.EndsWith(".sd", StringComparison.Ordinal));
        Assert.True(host.ByText("2").Count > 0);

        // Standard desktop modal-sized surface: still single-column.
        host.SetBox(8, 6);
        Assert.DoesNotContain(host.ByType("ui.stack"), node => node.Id.EndsWith(".sd", StringComparison.Ordinal));

        // A genuinely wide desktop surface keeps the two-column body.
        host.SetBox(14, 8);
        Assert.Contains(host.ByType("ui.stack"), node => node.Id.EndsWith(".sd", StringComparison.Ordinal));
        Assert.True(host.ByText("2").Count > 0);
    }

    [Fact]
    public void Modal_GameCardShowsIdentityStatusAndSelectionAffordance()
    {
        var snapshot = new SportsScoreboardSnapshot
        {
            Date = new DateOnly(2026, 12, 6),
            Status = SportsDataStatus.Ok,
            Games =
            [
                new SportGame
                {
                    SportId = SportsIds.Nhl,
                    GameKey = "1",
                    AwayAbbreviation = "TBL",
                    HomeAbbreviation = "MTL",
                    AwayName = "Tampa Bay Lightning",
                    HomeName = "Montreal Canadiens",
                    AwayScore = 12,
                    HomeScore = 10,
                    StatusLine = "2nd Intermission",
                    StatusText = "2nd Intermission",
                    IsLive = true,
                    SortRank = 0,
                },
            ],
        };
        var surface = DialogSurface();
        var host = UiTestHost.Render(
            HockeySportsCenterView.Build(
                Registry(new UiState<SportsScoreboardSnapshot>(snapshot)),
                new UiState<HockeyScoreboardConfiguration>(HockeyScoreboardConfiguration.Default),
                surface),
            surface);
        host.SetBox(3.2, 6);

        Assert.NotEmpty(host.ByText("TBL"));
        Assert.NotEmpty(host.ByText("MTL"));
        Assert.NotEmpty(host.ByText("12"));
        Assert.NotEmpty(host.ByText("10"));
        Assert.NotEmpty(host.ByText("2nd Intermission"));
        Assert.NotEmpty(host.ByText("●"));
        Assert.NotEmpty(host.ByText("›"));
    }

    [Fact]
    public void Modal_InitialTeamConfigurationFiltersTheDisplayedGames()
    {
        var snapshot = new UiState<SportsScoreboardSnapshot>(Snapshot());
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            new HockeyScoreboardConfiguration
            {
                TeamScope = HockeyScoreboardConfiguration.TeamScopeSelected,
                Teams = ["MTL"],
            });
        var surface = DialogSurface();
        var host = UiTestHost.Render(
            HockeySportsCenterView.Build(Registry(snapshot), configuration, surface),
            surface);
        host.SetBox(8, 6);

        Assert.NotEmpty(host.ByText("Live 2nd 10:00"));
        Assert.Empty(host.ByText("Final (OT)"));
    }

    [Fact]
    public void Modal_NbaInitialSportAndTeamAreReflected()
    {
        var nba = new UiState<SportsScoreboardSnapshot>(new SportsScoreboardSnapshot
        {
            SportId = SportsIds.Nba,
            Date = new DateOnly(2026, 12, 6),
            Status = SportsDataStatus.Ok,
            Games =
            [
                Game("nba-1", "BOS", "TOR", 54, 58, "Live Q2 5:42", NhlGameState.Live, isLive: true, sportId: SportsIds.Nba),
            ],
        });
        var registry = new SportsRegistry(
        [
            new StaticSportsProvider(new UiState<SportsScoreboardSnapshot>(Snapshot())),
            new StaticSportsProvider(nba, SportsIds.Nba, "NBA", SportsCatalog.TeamsFor(SportsIds.Nba)),
        ]);
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            new HockeyScoreboardConfiguration
            {
                SportId = SportsIds.Nba,
                TeamScope = HockeyScoreboardConfiguration.TeamScopeSelected,
                Teams = ["TOR"],
            });
        var surface = DialogSurface();
        var host = UiTestHost.Render(
            HockeySportsCenterView.Build(registry, configuration, surface),
            surface);
        host.SetBox(8, 6);

        Assert.NotEmpty(host.ByText("Q2"));
        Assert.NotEmpty(host.ByText("5:42"));
        Assert.NotEmpty(host.ByText("Toronto Raptors"));
        Assert.Contains("NBA", host.Describe(), StringComparison.Ordinal);
    }

    [Fact]
    public void Modal_MlbInitialSportTeamAndSituationAreReflected()
    {
        var mlb = new UiState<SportsScoreboardSnapshot>(new SportsScoreboardSnapshot
        {
            SportId = SportsIds.Mlb,
            Date = new DateOnly(2026, 7, 1),
            Status = SportsDataStatus.Ok,
            Games =
            [
                new SportGame
                {
                    SportId = SportsIds.Mlb,
                    GameKey = "mlb-1",
                    AwayAbbreviation = "NYY",
                    HomeAbbreviation = "TOR",
                    AwayScore = 2,
                    HomeScore = 3,
                    StatusText = "Live",
                    StatusLine = "Live Bottom 5th · 1 out · 2-1 · Runners 1st & 2nd",
                    SituationLine = "Bottom 5th · 1 out · 2-1 · Runners 1st & 2nd",
                    IsLive = true,
                    SortRank = 0,
                    Baseball = new BaseballSituation { Inning = 5, Half = "Bottom", Outs = 1, Balls = 2, Strikes = 1, FirstBase = true, SecondBase = true },
                },
            ],
        });
        var registry = new SportsRegistry(
        [
            new StaticSportsProvider(new UiState<SportsScoreboardSnapshot>(Snapshot())),
            new StaticSportsProvider(
                new UiState<SportsScoreboardSnapshot>(new SportsScoreboardSnapshot
                {
                    SportId = SportsIds.Nba,
                    Date = new DateOnly(2026, 12, 6),
                    Status = SportsDataStatus.Ok,
                }),
                SportsIds.Nba,
                "NBA",
                SportsCatalog.TeamsFor(SportsIds.Nba)),
            new StaticSportsProvider(mlb, SportsIds.Mlb, "MLB", SportsCatalog.TeamsFor(SportsIds.Mlb)),
        ]);
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            new HockeyScoreboardConfiguration
            {
                SportId = SportsIds.Mlb,
                TeamScope = HockeyScoreboardConfiguration.TeamScopeSelected,
                Teams = ["TOR"],
            });
        var surface = DialogSurface();
        var host = UiTestHost.Render(
            HockeySportsCenterView.Build(registry, configuration, surface),
            surface);
        host.SetBox(8, 6);

        Assert.NotEmpty(host.ByText("Bottom 5th"));
        Assert.NotEmpty(host.ByText("1 out"));
        Assert.NotEmpty(host.ByText("Toronto Blue Jays"));
        Assert.Contains("MLB", host.Describe(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Modal_TemporarySportSwitchUsesTheNewProviderWithoutChangingConfig()
    {
        var nba = new UiState<SportsScoreboardSnapshot>(new SportsScoreboardSnapshot
        {
            SportId = SportsIds.Nba,
            Date = new DateOnly(2026, 12, 6),
            Status = SportsDataStatus.Ok,
            Games =
            [
                Game("nba-1", "BOS", "TOR", 54, 58, "Live Q2 5:42", NhlGameState.Live, isLive: true, sportId: SportsIds.Nba),
            ],
        });
        var registry = new SportsRegistry(
        [
            new StaticSportsProvider(new UiState<SportsScoreboardSnapshot>(Snapshot())),
            new StaticSportsProvider(nba, SportsIds.Nba, "NBA", SportsCatalog.TeamsFor(SportsIds.Nba)),
        ]);
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default);
        var surface = DialogSurface();
        var host = UiTestHost.Render(
            HockeySportsCenterView.Build(registry, configuration, surface),
            surface);
        host.SetBox(8, 6);

        await PressButtonWithTextAsync(host, "NBA");

        Assert.Equal(SportsIds.Nba, configuration.Value.SportId);
        Assert.True(configuration.Value.IsAllTeams);
        Assert.NotEmpty(host.ByText("Q2"));
        Assert.NotEmpty(host.ByText("5:42"));
    }

    [Fact]
    public void Modal_MultipleTeamInitialConfigurationFiltersCorrectly()
    {
        var snapshot = new UiState<SportsScoreboardSnapshot>(Snapshot());
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            new HockeyScoreboardConfiguration
            {
                TeamScope = HockeyScoreboardConfiguration.TeamScopeSelected,
                Teams = ["MTL", "BOS"],
            });
        var surface = DialogSurface();
        var host = UiTestHost.Render(
            HockeySportsCenterView.Build(Registry(snapshot), configuration, surface),
            surface);
        host.SetBox(8, 6);

        Assert.NotEmpty(host.ByText("Live 2nd 10:00"));
        Assert.NotEmpty(host.ByText("Final (OT)"));
        Assert.Contains("2 teams", host.Describe(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Modal_TeamFilterChangesTheVisibleRowsWithoutTouchingWidgetData()
    {
        var snapshot = new UiState<SportsScoreboardSnapshot>(Snapshot());
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            HockeyScoreboardConfiguration.Default);
        var surface = DialogSurface();
        var host = UiTestHost.Render(
            HockeySportsCenterView.Build(Registry(snapshot), configuration, surface),
            surface);
        host.SetBox(8, 6);

        Assert.NotEmpty(host.ByText("Final (OT)"));
        await PressButtonWithTextAsync(host, "Montreal Canadiens");

        Assert.Equal(
            HockeyScoreboardConfiguration.TeamScopeSelected,
            configuration.Value.TeamScope);
        Assert.Equal(["MTL"], configuration.Value.Teams);
        Assert.NotEmpty(host.ByText("Live 2nd 10:00"));
        Assert.Empty(host.ByText("Final (OT)"));
    }

    [Fact]
    public async Task Modal_ReactsToSharedScoreboardUpdates()
    {
        var snapshot = new UiState<SportsScoreboardSnapshot>(Snapshot());
        var selectedTeam = new UiState<string>("all");
        var surface = DialogSurface();
        var host = UiTestHost.Render(
            HockeySportsCenterView.Build(Registry(snapshot), new UiState<HockeyScoreboardConfiguration>(HockeyScoreboardConfiguration.Default), surface),
            surface);
        host.SetBox(8, 6);

        Assert.NotEmpty(host.ByText("Final (OT)"));

        snapshot.Value = Snapshot() with
        {
            Games =
            [
                Game("7", "VAN", "SEA", 3, 2, "Final", NhlGameState.Final, isFinal: true),
            ],
        };
        await host.SettleAsync();

        Assert.Empty(host.ByText("Final (OT)"));
    }

    [Fact]
    public async Task TwoModalSessions_KeepIndependentTeamSelections()
    {
        var snapshot = new UiState<SportsScoreboardSnapshot>(Snapshot());
        var firstConfiguration = new UiState<HockeyScoreboardConfiguration>(
            new HockeyScoreboardConfiguration
            {
                TeamScope = HockeyScoreboardConfiguration.TeamScopeSelected,
                Teams = ["MTL"],
            });
        var secondConfiguration = new UiState<HockeyScoreboardConfiguration>(
            new HockeyScoreboardConfiguration
            {
                TeamScope = HockeyScoreboardConfiguration.TeamScopeSelected,
                Teams = ["BOS"],
            });
        var surface = DialogSurface();
        var first = UiTestHost.Render(
            HockeySportsCenterView.Build(Registry(snapshot), firstConfiguration, surface),
            surface);
        var second = UiTestHost.Render(
            HockeySportsCenterView.Build(Registry(snapshot), secondConfiguration, surface),
            surface);
        first.SetBox(8, 6);
        second.SetBox(8, 6);

        Assert.NotEmpty(first.ByText("Live 2nd 10:00"));
        Assert.Empty(first.ByText("Final (OT)"));
        Assert.NotEmpty(second.ByText("Final (OT)"));
        Assert.Empty(second.ByText("Live 2nd 10:00"));

        await PressButtonWithTextAsync(first, "All games");
        Assert.True(firstConfiguration.Value.IsAllTeams);
        Assert.Equal(["BOS"], secondConfiguration.Value.Teams);
    }

    [Fact]
    public void Modal_StatesRenderSafely()
    {
        var surface = DialogSurface();

        var loading = new UiState<SportsScoreboardSnapshot>(new SportsScoreboardSnapshot
        {
            Date = new DateOnly(2026, 12, 6),
            Status = SportsDataStatus.Loading,
        });
        var loadingHost = UiTestHost.Render(
            HockeySportsCenterView.Build(Registry(loading), new UiState<HockeyScoreboardConfiguration>(HockeyScoreboardConfiguration.Default), surface),
            surface);
        loadingHost.SetBox(8, 6);
        Assert.Contains("Widget.Loading", loadingHost.Describe(), StringComparison.Ordinal);

        var empty = new UiState<SportsScoreboardSnapshot>(new SportsScoreboardSnapshot
        {
            Date = new DateOnly(2026, 12, 6),
            Status = SportsDataStatus.Ok,
        });
        var emptyHost = UiTestHost.Render(
            HockeySportsCenterView.Build(Registry(empty), new UiState<HockeyScoreboardConfiguration>(HockeyScoreboardConfiguration.Default), surface),
            surface);
        emptyHost.SetBox(8, 6);
        Assert.Contains("Widget.NoGames", emptyHost.Describe(), StringComparison.Ordinal);

        var stale = new UiState<SportsScoreboardSnapshot>(Snapshot() with
        {
            Status = SportsDataStatus.Stale,
            ErrorMessage = "offline",
        });
        var staleHost = UiTestHost.Render(
            HockeySportsCenterView.Build(Registry(stale), new UiState<HockeyScoreboardConfiguration>(HockeyScoreboardConfiguration.Default), surface),
            surface);
        staleHost.SetBox(8, 6);
        Assert.NotEmpty(staleHost.ByText("STALE"));

        var unavailable = new UiState<SportsScoreboardSnapshot>(new SportsScoreboardSnapshot
        {
            Date = new DateOnly(2026, 12, 6),
            Status = SportsDataStatus.Unavailable,
            ErrorMessage = "offline",
        });
        var unavailableHost = UiTestHost.Render(
            HockeySportsCenterView.Build(Registry(unavailable), new UiState<HockeyScoreboardConfiguration>(HockeyScoreboardConfiguration.Default), surface),
            surface);
        unavailableHost.SetBox(8, 6);
        Assert.Contains("Widget.Unavailable", unavailableHost.Describe(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ModalSession_AcquiresAndReleasesTheSharedScoreboardLease()
    {
        var service = new StubScoreboardService();
        var widget = new HockeyScoreboardWidget(service);
        var surface = new UiSurface
        {
            Kind = UiSurfaceKinds.Dialog,
            SessionMode = UiSessionModes.Exclusive,
            Attributes = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
            {
                [UiDialogSurfaceAttributes.ViewId] = JsonSerializer.SerializeToElement(
                    HockeyScoreboardWidget.SportsCenterViewId),
                [UiDialogSurfaceAttributes.Data] = JsonSerializer.SerializeToElement(
                    new { widgetId = "widget-1", team = "MTL" }),
            },
        };

        var session = await widget.CreateSessionAsync(
            new UiSessionRequest { Surface = surface, UiModelVersion = 1 },
            TestContext.Current.CancellationToken);

        Assert.NotNull(session);
        Assert.Equal(1, service.AcquireCount);
        await session!.DisposeAsync();
        Assert.Equal(1, service.ReleaseCount);
    }

    [Fact]
    public async Task DefaultShortPress_SoccerWidgetPassesCompetitionSeasonAndTeams()
    {
        var api = new StubWidgetApi();
        api.SetData("widget-1", WidgetType, JsonSerializer.SerializeToElement(new
        {
            sport = "soccer",
            competition = "pl",
            season = 2026,
            teamScope = "selected",
            teams = SoccerTeams,
        }));
        var widget = new HockeyScoreboardWidget(new StubScoreboardService());
        widget.AttachHostWidgets(api);
        var ui = new CapturingUiInteractions();

        var result = await ExecuteAsync(
            new SportsCenterAction(widget),
            new ActionExecutionContext
            {
                Parameters = new Dictionary<string, object>(),
                OwnerWidgetId = "widget-1",
                OriginClientId = "client-1",
                Ui = ui,
                CancellationToken = TestContext.Current.CancellationToken,
            });

        Assert.Equal(ActionResultStatus.Succeeded, result.Status);
        Assert.Equal("soccer", ui.Modal!.Data![HockeyScoreboardConfiguration.SportKey].GetString());
        Assert.Equal("pl", ui.Modal.Data![HockeyScoreboardConfiguration.CompetitionKey].GetString());
        Assert.Equal(2026, ui.Modal.Data![HockeyScoreboardConfiguration.SeasonKey].GetInt32());
        Assert.Equal(
            SoccerTeams,
            ui.Modal.Data![HockeyScoreboardConfiguration.TeamsKey]
                .EnumerateArray()
                .Select(item => item.GetString()));
    }

    [Fact]
    public async Task DefaultShortPress_StringEncodedHostDataPreservesSportCompetitionAndTeam()
    {
        var api = new StubWidgetApi();
        var payload = JsonSerializer.Serialize(new
        {
            sport = "soccer",
            competition = "pl",
            season = 2026,
            teamScope = "selected",
            teams = SoccerProviderTeamIds,
        });
        api.SetData(
            "widget-1",
            WidgetType,
            JsonSerializer.SerializeToElement(payload));
        var widget = new HockeyScoreboardWidget(new StubScoreboardService());
        widget.AttachHostWidgets(api);
        var ui = new CapturingUiInteractions();

        var result = await ExecuteAsync(
            new SportsCenterAction(widget),
            new ActionExecutionContext
            {
                Parameters = new Dictionary<string, object>(),
                OwnerWidgetId = "widget-1",
                OriginClientId = "client-1",
                Ui = ui,
                CancellationToken = TestContext.Current.CancellationToken,
            });

        Assert.Equal(ActionResultStatus.Succeeded, result.Status);
        Assert.Equal("soccer", ui.Modal!.Data![HockeyScoreboardConfiguration.SportKey].GetString());
        Assert.Equal("pl", ui.Modal.Data![HockeyScoreboardConfiguration.CompetitionKey].GetString());
        Assert.Equal(2026, ui.Modal.Data![HockeyScoreboardConfiguration.SeasonKey].GetInt32());
        Assert.Equal(
            HockeyScoreboardConfiguration.TeamScopeSelected,
            ui.Modal.Data![HockeyScoreboardConfiguration.TeamScopeKey].GetString());
        Assert.Equal(
            SoccerProviderTeamIds,
            ui.Modal.Data![HockeyScoreboardConfiguration.TeamsKey]
                .EnumerateArray()
                .Select(item => item.GetString()));
    }

    [Fact]
    public void Modal_SoccerInitialCompetitionTeamAndDetailsAreReflected()
    {
        var soccer = CreateSoccerProvider(out _, out _);
        var registry = new SportsRegistry([soccer]);
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            new HockeyScoreboardConfiguration
            {
                SportId = SportsIds.Soccer,
                CompetitionId = "pl",
                Season = 2026,
                TeamScope = HockeyScoreboardConfiguration.TeamScopeSelected,
                Teams = ["1"],
            });
        var surface = DialogSurface();
        var host = UiTestHost.Render(
            HockeySportsCenterView.Build(registry, configuration, surface),
            surface);
        host.SetBox(8, 8);

        Assert.Contains("Premier League", host.Describe(), StringComparison.Ordinal);
        Assert.NotEmpty(host.ByText("FC Arsenal"));
        Assert.NotEmpty(host.ByText("Liverpool"));
        Assert.NotEmpty(host.ByText("In progress"));
        Assert.NotEmpty(host.ByText("HT 0–1"));
        Assert.NotEmpty(host.ByText("Bundesliga"));
    }

    [Fact]
    public void Modal_SoccerShowsOdblAttribution()
    {
        var soccer = CreateSoccerProvider(out _, out _);
        var registry = new SportsRegistry([soccer]);
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            new HockeyScoreboardConfiguration
            {
                SportId = SportsIds.Soccer,
                CompetitionId = "pl",
                Season = 2026,
            });
        var surface = DialogSurface();
        var host = UiTestHost.Render(
            HockeySportsCenterView.Build(registry, configuration, surface),
            surface);
        host.SetBox(8, 8);

        Assert.Contains(
            "SportsCenter.DataSource",
            host.Describe(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Modal_SoccerCompetitionSwitchUsesScopedTeamsAndState()
    {
        var soccer = CreateSoccerProvider(out _, out _);
        var registry = new SportsRegistry([soccer]);
        var configuration = new UiState<HockeyScoreboardConfiguration>(
            new HockeyScoreboardConfiguration
            {
                SportId = SportsIds.Soccer,
                CompetitionId = "pl",
                Season = 2026,
                TeamScope = HockeyScoreboardConfiguration.TeamScopeSelected,
                Teams = ["1"],
            });
        string? selectedCompetition = null;
        var surface = DialogSurface();
        var host = UiTestHost.Render(
            HockeySportsCenterView.Build(
                registry,
                configuration,
                surface,
                (competitionId, season) => selectedCompetition = competitionId),
            surface);
        host.SetBox(8, 8);

        Assert.NotEmpty(host.ByText("FC Arsenal"));
        await PressButtonWithTextAsync(host, "Bundesliga");

        Assert.Equal("bl1", configuration.Value.CompetitionId);
        Assert.Equal(2026, configuration.Value.Season);
        Assert.True(configuration.Value.IsAllTeams);
        Assert.Equal("bl1", selectedCompetition);
        Assert.NotEmpty(host.ByText("FC Bayern"));
        Assert.Empty(host.ByText("FC Arsenal"));
    }

    [Fact]
    public async Task ModalSession_SoccerAcquiresAndReleasesTheCompetitionLease()
    {
        var soccer = CreateSoccerProvider(out _, out _);
        var widget = new HockeyScoreboardWidget(new SportsRegistry([soccer]));
        var surface = new UiSurface
        {
            Kind = UiSurfaceKinds.Dialog,
            SessionMode = UiSessionModes.Exclusive,
            Attributes = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
            {
                [UiDialogSurfaceAttributes.ViewId] = JsonSerializer.SerializeToElement(
                    HockeyScoreboardWidget.SportsCenterViewId),
                [UiDialogSurfaceAttributes.Data] = JsonSerializer.SerializeToElement(new
                {
                    sport = "soccer",
                    competition = "bl1",
                    season = 2026,
                    teamScope = "all",
                }),
            },
        };

        var session = await widget.CreateSessionAsync(
            new UiSessionRequest { Surface = surface, UiModelVersion = 1 },
            TestContext.Current.CancellationToken);

        Assert.NotNull(session);
        Assert.Equal(1, soccer.AcquireCount);
        Assert.Equal("bl1", Assert.Single(soccer.Acquired));
        await session!.DisposeAsync();
        Assert.Equal(1, soccer.ReleaseCount);
    }

    private static StaticSoccerProvider CreateSoccerProvider(
        out UiState<SportsScoreboardSnapshot> premierLeague,
        out UiState<SportsScoreboardSnapshot> bundesliga)
    {
        var pl = Competition("pl", "Premier League", "England");
        var bl1 = Competition("bl1", "Bundesliga", "Germany");
        premierLeague = new UiState<SportsScoreboardSnapshot>(new SportsScoreboardSnapshot
        {
            SportId = SportsIds.Soccer,
            Date = new DateOnly(2026, 12, 6),
            Status = SportsDataStatus.Ok,
            CompetitionId = "pl",
            CompetitionName = "Premier League",
            Season = 2026,
            Games =
            [
                SoccerGame(
                    "soccer-pl",
                    "2",
                    "Liverpool",
                    "1",
                    "FC Arsenal",
                    inProgress: true,
                    "Premier League"),
            ],
        });
        bundesliga = new UiState<SportsScoreboardSnapshot>(new SportsScoreboardSnapshot
        {
            SportId = SportsIds.Soccer,
            Date = new DateOnly(2026, 12, 6),
            Status = SportsDataStatus.Ok,
            CompetitionId = "bl1",
            CompetitionName = "Bundesliga",
            Season = 2026,
            Games =
            [
                SoccerGame(
                    "soccer-bl1",
                    "20",
                    "Dortmund",
                    "10",
                    "FC Bayern",
                    inProgress: false,
                    "Bundesliga"),
            ],
        });
        return new StaticSoccerProvider(
            [pl, bl1],
            new Dictionary<string, SoccerData>(StringComparer.OrdinalIgnoreCase)
            {
                ["pl"] = new(premierLeague, PremierLeagueTeams),
                ["bl1"] = new(bundesliga, BundesligaTeams),
            });
    }

    private static SportCompetition Competition(
        string id,
        string name,
        string region) =>
        new()
        {
            CompetitionId = id,
            CompetitionName = name,
            CountryOrRegion = region,
            Provider = "OpenLigaDB",
            ProviderShortcut = id,
            Season = 2026,
        };

    private static SportGame SoccerGame(
        string id,
        string awayId,
        string awayName,
        string homeId,
        string homeName,
        bool inProgress,
        string competitionName) =>
        new()
        {
            SportId = SportsIds.Soccer,
            GameKey = id,
            AwayAbbreviation = awayId,
            HomeAbbreviation = homeId,
            AwayName = awayName,
            HomeName = homeName,
            AwayShortName = awayName,
            HomeShortName = homeName,
            StatusText = inProgress ? "In progress" : "Scheduled",
            StatusLine = inProgress
                ? "In progress · HT 0–1"
                : "Scheduled · 7:30 PM",
            SituationLine = inProgress ? "HT 0–1" : null,
            StartTime = inProgress ? null : "7:30 PM",
            IsInProgress = inProgress,
            IsScheduled = !inProgress,
            SortRank = inProgress ? 0 : 1,
            Soccer = new SoccerMatchDetails
            {
                CompetitionName = competitionName,
                Season = 2026,
                MatchdayOrGroup = "14. Spieltag",
                HalfTimeHome = inProgress ? 0 : null,
                HalfTimeAway = inProgress ? 1 : null,
                HasHalfTime = inProgress,
            },
        };

    private static Task<ActionResult> ExecuteAsync(
        SportsCenterAction action,
        ActionExecutionContext context) =>
        action.CreateExecutor().ExecuteAsync(context);

    private static async Task PressButtonWithTextAsync(UiTestHost host, string text)
    {
        var button = host.ByType("ui.button").FirstOrDefault(candidate =>
            candidate.Children.Any(child => child.Type == "ui.text"
                && string.Equals(child.Text("text"), text, StringComparison.Ordinal)));

        Assert.NotNull(button);
        button!.Raise(UiComponentEvents.Press);
        await host.SettleAsync();
    }

    [Fact]
    public void SportsCenter_ThreeDigitScoresUseTheFullIntrinsicWidthAtEveryViewport()
    {
        var snapshot = Snapshot() with
        {
            Games =
            [
                Game("1", "SAC", "DEN", 9, 148, "Live", NhlGameState.Live, isLive: true),
                Game("2", "PHX", "HOU", 100, 105, "Final", NhlGameState.Final, isFinal: true),
                Game("3", "MIA", "BOS", 99, 120, "Final", NhlGameState.Final, isFinal: true),
            ],
        };
        var registry = Registry(new UiState<SportsScoreboardSnapshot>(snapshot));
        var configuration = new UiState<HockeyScoreboardConfiguration>(HockeyScoreboardConfiguration.Default);
        var surface = DialogSurface();

        foreach (var width in new[] { 3.2, 6.7, 10.0 })
        {
            var host = UiTestHost.Render(
                HockeySportsCenterView.Build(registry, configuration, surface),
                surface);
            host.SetBox(width, 6.7);
            var texts = host.ByType("ui.text")
                .Select(node => node.Text("text"))
                .Where(text => text is not null)
                .ToList();

            foreach (var score in new[] { "9", "99", "100", "105", "120", "148" })
            {
                Assert.Contains(score, texts);
                var scoreNode = host.ByType("ui.text")
                    .First(node => string.Equals(node.Text("text"), score, StringComparison.Ordinal));
                Assert.False(scoreNode.HasProperty("mainSize"));
                Assert.Equal("end", scoreNode.Text("align"));
                var cellId = scoreNode.Id[..scoreNode.Id.LastIndexOf('.')];
                var cell = host.FindById(cellId);
                Assert.NotNull(cell);
                Assert.Equal(3, cell!.Number("columnSpan"));
                var gridId = cellId[..cellId.LastIndexOf('.')];
                var grid = host.FindById(gridId);
                Assert.NotNull(grid);
                Assert.Equal(12, grid!.Number("columns"));
            }
        }
    }

    private static SportsRegistry Registry(
        UiState<SportsScoreboardSnapshot>? state = null) =>
        new([new StaticSportsProvider(state ?? new UiState<SportsScoreboardSnapshot>(Snapshot()))]);

    private static UiSurface DialogSurface() => new()
    {
        Kind = UiSurfaceKinds.Dialog,
        SessionMode = UiSessionModes.Exclusive,
        Attributes = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
        {
            [UiWidgetSurfaceAttributes.CornerRadius] = JsonSerializer.SerializeToElement(22),
        },
    };

    private static SportsScoreboardSnapshot Snapshot() => new()
    {
        Date = new DateOnly(2026, 12, 6),
        Status = SportsDataStatus.Ok,
        Games =
        [
            Game("1", "OTT", "MTL", 2, 1, "Live 2nd 10:00", NhlGameState.Live, isLive: true),
            Game("2", "BOS", "NYR", 4, 3, "Final (OT)", NhlGameState.Final, isFinal: true),
        ],
    };

    private static SportGame Game(
        string id,
        string away,
        string home,
        int awayScore,
        int homeScore,
        string status,
        NhlGameState state,
        bool isLive = false,
        bool isFinal = false,
        string sportId = SportsIds.Nhl) =>
        new()
        {
            SportId = sportId,
            GameKey = id,
            AwayAbbreviation = away,
            HomeAbbreviation = home,
            AwayScore = awayScore,
            HomeScore = homeScore,
            StatusLine = status,
            IsLive = isLive,
            IsFinal = isFinal,
            SortRank = isLive ? 0 : isFinal ? 2 : 1,
        };

    private sealed class CapturingUiInteractions : IUiInteractions
    {
        public string? OriginClientId { get; private set; }

        public ModalDefinition? Modal { get; private set; }

        public Task<bool> ShowModalAsync(
            string? originClientId,
            ModalDefinition modal,
            CancellationToken cancellationToken = default)
        {
            OriginClientId = originClientId;
            Modal = modal;
            return Task.FromResult(true);
        }

        public Task<ModalResult<T>> ShowModalAsync<T>(
            string? originClientId,
            ModalDefinition modal,
            CancellationToken cancellationToken = default)
        {
            OriginClientId = originClientId;
            Modal = modal;
            return Task.FromResult(ModalResult.FromCancellation<T>());
        }
    }

    private sealed class StaticSportsProvider : ISportsScoreboardService, IGameCenterProvider
    {
        private readonly Dictionary<string, UiState<GameCenterSnapshot>> _details =
            new(StringComparer.Ordinal);

        public StaticSportsProvider(
            UiState<SportsScoreboardSnapshot> state,
            string sportId = SportsIds.Nhl,
            string displayName = "NHL",
            IReadOnlyList<SportTeam>? teams = null)
        {
            SportsState = state;
            SportId = sportId;
            DisplayName = displayName;
            Teams = teams ?? SportsCatalog.TeamsFor(sportId);
        }

        public string SportId { get; }

        public string DisplayName { get; }

        public IReadOnlyList<SportTeam> Teams { get; }

        public UiState<SportsScoreboardSnapshot> SportsState { get; }

        public Task StartAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task StopAsync() => Task.CompletedTask;

        public IDisposable Acquire() => new NoopLease();

        public UiState<GameCenterSnapshot> StateForGame(string gameKey)
        {
            if (!_details.TryGetValue(gameKey, out var state))
            {
                var game = SportsState.Value.Games.FirstOrDefault(
                    candidate => string.Equals(candidate.GameKey, gameKey, StringComparison.Ordinal));
                state = new UiState<GameCenterSnapshot>(new GameCenterSnapshot
                {
                    GameKey = gameKey,
                    SportId = SportId,
                    Status = GameCenterStatus.Ok,
                    AwayName = game?.AwayName,
                    HomeName = game?.HomeName,
                    AwayAbbreviation = game?.AwayAbbreviation,
                    HomeAbbreviation = game?.HomeAbbreviation,
                    AwayScore = game?.AwayScore,
                    HomeScore = game?.HomeScore,
                    StatusLine = game?.StatusLine,
                    IsLive = game?.IsLive == true,
                    IsFinal = game?.IsFinal == true,
                    IsScheduled = game?.IsScheduled == true,
                });
                _details[gameKey] = state;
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

    private sealed record SoccerData(
        UiState<SportsScoreboardSnapshot> State,
        IReadOnlyList<SportTeam> Teams);

    private sealed class StaticSoccerProvider : ISoccerScoreboardService
    {
        private readonly IReadOnlyList<SportCompetition> _competitions;
        private readonly IReadOnlyDictionary<string, SoccerData> _data;
        private readonly UiState<SoccerCatalogSnapshot> _catalog;

        public StaticSoccerProvider(
            IReadOnlyList<SportCompetition> competitions,
            IReadOnlyDictionary<string, SoccerData> data)
        {
            _competitions = competitions;
            _data = data;
            _catalog = new UiState<SoccerCatalogSnapshot>(
                new SoccerCatalogSnapshot
                {
                    Season = 2026,
                    Status = SportsDataStatus.Ok,
                    Competitions = competitions,
                });
        }

        public string SportId => SportsIds.Soccer;

        public string DisplayName => "Soccer";

        public IReadOnlyList<SportTeam> Teams =>
            _data[_competitions[0].CompetitionId].Teams;

        public UiState<SportsScoreboardSnapshot> SportsState =>
            StateFor(_competitions[0].CompetitionId, _competitions[0].Season);

        public UiState<SoccerCatalogSnapshot> CatalogState => _catalog;

        public IReadOnlyList<SportCompetition> Competitions => _competitions;

        public int AcquireCount { get; private set; }

        public int ReleaseCount { get; private set; }

        public ConcurrentQueue<string> Acquired { get; } = new();

        public SportCompetition ResolveCompetition(string? competitionId, int? season) =>
            _competitions.FirstOrDefault(competition => string.Equals(
                competition.CompetitionId,
                competitionId,
                StringComparison.OrdinalIgnoreCase))
            ?? _competitions[0];

        public IReadOnlyList<SportTeam> TeamsFor(string competitionId, int? season) =>
            _data.TryGetValue(competitionId, out var data) ? data.Teams : [];

        public string? TeamsError(string competitionId, int? season) => null;

        public UiState<SportsScoreboardSnapshot> StateFor(
            string competitionId,
            int? season) =>
            _data.TryGetValue(competitionId, out var data)
                ? data.State
                : _data[_competitions[0].CompetitionId].State;

        public IDisposable Acquire() =>
            Acquire(_competitions[0].CompetitionId, _competitions[0].Season);

        public IDisposable Acquire(string competitionId, int? season)
        {
            AcquireCount++;
            Acquired.Enqueue(competitionId);
            return new Lease(this);
        }

        public void RequestTeams(string competitionId, int? season)
        {
        }

        public Task EnsureCatalogAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task StartAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task StopAsync() => Task.CompletedTask;

        private sealed class Lease(StaticSoccerProvider owner) : IDisposable
        {
            private StaticSoccerProvider? _owner = owner;

            public void Dispose()
            {
                var current = Interlocked.Exchange(ref _owner, null);
                if (current is not null)
                {
                    current.ReleaseCount++;
                }
            }
        }
    }

    private sealed class StubScoreboardService : IHockeyScoreboardService, ISportsScoreboardService
    {
        public UiState<HockeyScoreboardSnapshot> State { get; } =
            new(new HockeyScoreboardSnapshot
            {
                Date = new DateOnly(2026, 12, 6),
                Status = HockeyScoreboardStatus.Ok,
            });

        public UiState<SportsScoreboardSnapshot> SportsState { get; } =
            new(new SportsScoreboardSnapshot
            {
                SportId = SportsIds.Nhl,
                Date = new DateOnly(2026, 12, 6),
                Status = SportsDataStatus.Ok,
            });

        public string SportId => SportsIds.Nhl;

        public string DisplayName => "NHL";

        public IReadOnlyList<SportTeam> Teams => SportsCatalog.TeamsFor(SportsIds.Nhl);

        public int AcquireCount { get; private set; }

        public int ReleaseCount { get; private set; }

        public Task StartAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task StopAsync() => Task.CompletedTask;

        public IDisposable Acquire()
        {
            AcquireCount++;
            return new Lease(this);
        }

        private sealed class Lease : IDisposable
        {
            private StubScoreboardService? _owner;

            public Lease(StubScoreboardService owner)
            {
                _owner = owner;
            }

            public void Dispose()
            {
                var owner = Interlocked.Exchange(ref _owner, null);
                if (owner is not null)
                {
                    owner.ReleaseCount++;
                }
            }
        }
    }
}
