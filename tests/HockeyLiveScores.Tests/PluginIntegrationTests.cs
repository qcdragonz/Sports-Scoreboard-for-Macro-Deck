using System.Globalization;
using System.Text.Json;
using HockeyLiveScores.Nhl;
using HockeyLiveScores.Nhl.Models;
using HockeyLiveScores.Runtime;
using HockeyLiveScores.Sports;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.ConfigFlow;
using Microsoft.Extensions.Logging.Abstractions;
using Serilog.Core;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class PluginIntegrationTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 5, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task UnconfiguredIntegration_MakesNoRequestAndExposesUnconfigured()
    {
        await using var harness = new HockeyPollingCoordinatorTests.Harness();
        harness.Api.ScheduleHandler = (_, _) => throw new InvalidOperationException("must not request");
        harness.Api.LandingHandler = (_, _) => throw new InvalidOperationException("must not request");

        var variables = new StubVariableApi();
        var config = new FakeIntegrationConfig();
        var context = new StubIntegrationContext(variables, new StubLocaleApi(), config);
        using var integration = CreateIntegration(harness);

        await integration.InitializeAsync(context);
        await Task.Delay(100, TestContext.Current.CancellationToken);

        Assert.Equal(0, harness.Api.CallCount);
        Assert.Equal(HockeyDataStatus.Unconfigured, harness.Store.Current.Status);
        Assert.Equal("unconfigured", (await integration.ReadAsync("state", TestContext.Current.CancellationToken)).Value);
        Assert.Equal("unconfigured", (await integration.ReadAsync("data-status", TestContext.Current.CancellationToken)).Value);

        await integration.ShutdownAsync();
    }

    [Fact]
    public async Task ConfiguredIntegration_PollsAndServesVariablesAndStateFromTheCache()
    {
        await using var harness = new HockeyPollingCoordinatorTests.Harness();
        harness.RespondLive();

        var variables = new StubVariableApi();
        var config = new FakeIntegrationConfig();
        config.Configure("1", "favorite-team", "TOR", null);
        var context = new StubIntegrationContext(variables, new StubLocaleApi(), config);
        using var integration = CreateIntegration(harness);

        await integration.InitializeAsync(context);
        await TestWait.UntilAsync(
            () => harness.Store.Current.Status == HockeyDataStatus.Ok,
            "integration poll");

        var callsAfterPoll = harness.Api.CallCount;
        Assert.True(callsAfterPoll > 0);

        foreach (var definition in integration.Variables)
        {
            if (definition.Id is { } localId)
            {
                _ = await integration.ReadAsync(localId, TestContext.Current.CancellationToken);
            }
        }

        Assert.Equal(callsAfterPoll, harness.Api.CallCount);
        Assert.Equal("live", (await integration.ReadAsync("state", TestContext.Current.CancellationToken)).Value);
        Assert.Equal(2, (await integration.ReadAsync("home-score", TestContext.Current.CancellationToken)).Value);
        Assert.Equal(1, (await integration.ReadAsync("away-score", TestContext.Current.CancellationToken)).Value);
        Assert.Equal(20, (await integration.ReadAsync("home-shots", TestContext.Current.CancellationToken)).Value);

        // The state provider answers from the same cached snapshot and never performs HTTP.
        var action = new FeaturedGameAction(
            harness.Store,
            harness.Activity,
            harness.Coordinator,
            harness.Time);
        var state = await action.GetActionStateAsync(
            new Dictionary<string, object?>(),
            TestContext.Current.CancellationToken);

        Assert.NotNull(state);
        Assert.Equal(GameStatePresenter.LiveState, state.ActiveStateId);
        Assert.Equal(10, state.States.Count);
        Assert.Equal(callsAfterPoll, harness.Api.CallCount);

        await integration.ShutdownAsync();
    }

    [Fact]
    public async Task RepeatedInitializeAndShutdown_AreSafeAndLeaveThePluginUsable()
    {
        await using var harness = new HockeyPollingCoordinatorTests.Harness();
        harness.RespondLive();

        var variables = new StubVariableApi();
        var config = new FakeIntegrationConfig();
        config.Configure("1", "favorite-team", "TOR", null);
        var context = new StubIntegrationContext(variables, new StubLocaleApi(), config);
        using var integration = CreateIntegration(harness);

        await integration.InitializeAsync(context);
        await TestWait.UntilAsync(
            () => harness.Store.Current.Status == HockeyDataStatus.Ok,
            "first initialization");

        await integration.InitializeAsync(context);
        await TestWait.UntilAsync(
            () => harness.Store.Current.Status == HockeyDataStatus.Ok,
            "second initialization");
        Assert.Equal("live", (await integration.ReadAsync("state", TestContext.Current.CancellationToken)).Value);

        await integration.ShutdownAsync();
        await integration.ShutdownAsync();

        // Shutdown stops the loop but keeps the last cached reading available for the host's teardown.
        Assert.Equal("live", (await integration.ReadAsync("state", TestContext.Current.CancellationToken)).Value);
    }

    [Fact]
    public async Task ConfigFlowProvider_IsOptionalSingleEntryAndCreatesTheSelectionFlow()
    {
        await using var harness = new HockeyPollingCoordinatorTests.Harness();
        using var integration = CreateIntegration(harness);

        Assert.False(integration.RequiresConfiguration);
        Assert.False(integration.AllowsMultipleConfigurations);
        Assert.IsType<HockeyConfigFlow>(integration.CreateConfigFlow());
    }

    [Fact]
    public async Task SavedFavoriteTeamFlow_ReachesTheIntegrationAndSelectsTheTeamGame()
    {
        var result = await new HockeyConfigFlow().SubmitAsync(
            HockeyConfigFlow.SelectionStepId,
            new Dictionary<string, object?>
            {
                [HockeyConfigKeys.Mode] = HockeyConfigKeys.FavoriteTeamMode,
                [HockeyConfigKeys.Team] = "tor",
            },
            new StubConfigFlowContext(),
            TestContext.Current.CancellationToken);

        var config = await ApplyFlowValuesAsync(result);
        await using var harness = new HockeyPollingCoordinatorTests.Harness();
        harness.RespondLive();

        var context = new StubIntegrationContext(new StubVariableApi(), new StubLocaleApi(), config);
        using var integration = CreateIntegration(harness);

        await integration.InitializeAsync(context);
        await TestWait.UntilAsync(
            () => harness.Store.Current.Status == HockeyDataStatus.Ok,
            "poll after saving the team flow");

        Assert.Equal(2026020471, harness.Store.Current.Selection?.GameId);
        Assert.Equal("live", (await integration.ReadAsync("state", TestContext.Current.CancellationToken)).Value);
        Assert.Equal(2, (await integration.ReadAsync("home-score", TestContext.Current.CancellationToken)).Value);
    }

    [Fact]
    public async Task SavedPinnedGameFlow_ReachesTheIntegrationAndSelectsThatGame()
    {
        var result = await new HockeyConfigFlow().SubmitAsync(
            HockeyConfigFlow.SelectionStepId,
            new Dictionary<string, object?>
            {
                [HockeyConfigKeys.Mode] = HockeyConfigKeys.PinnedGameMode,
                [HockeyConfigKeys.GameId] = "2026029999",
            },
            new StubConfigFlowContext(),
            TestContext.Current.CancellationToken);

        var config = await ApplyFlowValuesAsync(result);
        await using var harness = new HockeyPollingCoordinatorTests.Harness();
        harness.Api.LandingHandler = (gameId, _) => Task.FromResult(PinnedLiveLanding(gameId));

        var context = new StubIntegrationContext(new StubVariableApi(), new StubLocaleApi(), config);
        using var integration = CreateIntegration(harness);

        await integration.InitializeAsync(context);
        await TestWait.UntilAsync(
            () => harness.Store.Current.Status == HockeyDataStatus.Ok,
            "poll after saving the pinned-game flow");

        Assert.Equal(2026029999, harness.Store.Current.Selection?.GameId);
        Assert.DoesNotContain(
            harness.Api.Calls,
            call => call.StartsWith("schedule:", StringComparison.Ordinal));
        Assert.Equal("live", (await integration.ReadAsync("state", TestContext.Current.CancellationToken)).Value);
    }

    [Fact]
    public async Task ConfigurationAndMetadata_SurviveARestart()
    {
        var directory = CreateDataDirectory();
        var configPath = Path.Combine(directory, "host-config.json");
        try
        {
            var config = new FakeIntegrationConfig();
            config.Configure(
                HockeyConfigKeys.CurrentVersion,
                HockeyConfigKeys.FavoriteTeamMode,
                "TOR",
                null);
            await SaveConfigValuesAsync(config, configPath);

            await using (var first = new HockeyPollingCoordinatorTests.Harness(directory))
            {
                first.RespondLive();
                var context = new StubIntegrationContext(new StubVariableApi(), new StubLocaleApi(), config);
                using var integration = CreateIntegration(first);

                await integration.InitializeAsync(context);
                await TestWait.UntilAsync(
                    () => first.Store.Current.Status == HockeyDataStatus.Ok,
                    "poll before the restart");

                await TestWait.UntilAsync(
                    () => first.Metadata.Load().ConfigurationFingerprint == "favorite:TOR",
                    "metadata persisted before the restart");
                Assert.Equal(
                    "favorite:TOR",
                    first.Metadata.Load().ConfigurationFingerprint);
                await integration.ShutdownAsync();
            }

            var reloaded = await LoadConfigValuesAsync(configPath);
            await using (var second = new HockeyPollingCoordinatorTests.Harness(directory))
            {
                second.RespondLive();
                var context = new StubIntegrationContext(new StubVariableApi(), new StubLocaleApi(), reloaded);
                using var integration = CreateIntegration(second);

                await integration.InitializeAsync(context);
                await TestWait.UntilAsync(
                    () => second.Store.Current.Status == HockeyDataStatus.Ok,
                    "poll after the restart");

                Assert.Equal(2026020471, second.Store.Current.Selection?.GameId);
                Assert.Equal(
                    "favorite:TOR",
                    second.Metadata.Load().ConfigurationFingerprint);
                Assert.Equal(
                    "live",
                    (await integration.ReadAsync("state", TestContext.Current.CancellationToken)).Value);
            }
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task RemovingTheConfiguration_ReturnsToUnconfiguredAndStopsRequests()
    {
        await using var harness = new HockeyPollingCoordinatorTests.Harness();
        harness.RespondLive();

        var config = new FakeIntegrationConfig();
        config.Configure(
            HockeyConfigKeys.CurrentVersion,
            HockeyConfigKeys.FavoriteTeamMode,
            "TOR",
            null);
        var context = new StubIntegrationContext(new StubVariableApi(), new StubLocaleApi(), config);
        using var integration = CreateIntegration(harness);

        await integration.InitializeAsync(context);
        await TestWait.UntilAsync(
            () => harness.Store.Current.Status == HockeyDataStatus.Ok,
            "poll before removing the configuration");

        var callsBeforeRemoval = harness.Api.CallCount;
        config.Clear();
        harness.Api.ScheduleHandler = (_, _) => throw new InvalidOperationException("must not request");
        harness.Api.LandingHandler = (_, _) => throw new InvalidOperationException("must not request");

        await integration.InitializeAsync(context);
        await Task.Delay(100, TestContext.Current.CancellationToken);

        Assert.Equal(callsBeforeRemoval, harness.Api.CallCount);
        Assert.Equal(HockeyDataStatus.Unconfigured, harness.Store.Current.Status);
        Assert.Equal(
            "unconfigured",
            (await integration.ReadAsync("state", TestContext.Current.CancellationToken)).Value);
    }

    [Fact]
    public async Task InvalidStoredConfiguration_MakesNoRequestAndStaysUnconfigured()
    {
        await using var harness = new HockeyPollingCoordinatorTests.Harness();
        harness.Api.ScheduleHandler = (_, _) => throw new InvalidOperationException("must not request");
        harness.Api.LandingHandler = (_, _) => throw new InvalidOperationException("must not request");

        var config = new FakeIntegrationConfig();
        config.Configure("1", "favorite-team", "XYZ", null);
        var context = new StubIntegrationContext(new StubVariableApi(), new StubLocaleApi(), config);
        using var integration = CreateIntegration(harness);

        await integration.InitializeAsync(context);
        await Task.Delay(100, TestContext.Current.CancellationToken);

        Assert.Equal(0, harness.Api.CallCount);
        Assert.Equal(HockeyDataStatus.Unconfigured, harness.Store.Current.Status);
        Assert.Equal("unconfigured", (await integration.ReadAsync("state", TestContext.Current.CancellationToken)).Value);
    }

    [Fact]
    public async Task CorruptStoredConfiguration_MakesNoRequestAndStaysUnconfigured()
    {
        await using var harness = new HockeyPollingCoordinatorTests.Harness();
        harness.Api.ScheduleHandler = (_, _) => throw new InvalidOperationException("must not request");
        harness.Api.LandingHandler = (_, _) => throw new InvalidOperationException("must not request");

        var config = new FakeIntegrationConfig
        {
            ReadException = new InvalidOperationException("unreadable"),
        };
        var context = new StubIntegrationContext(new StubVariableApi(), new StubLocaleApi(), config);
        using var integration = CreateIntegration(harness);

        await integration.InitializeAsync(context);
        await Task.Delay(100, TestContext.Current.CancellationToken);

        Assert.Equal(0, harness.Api.CallCount);
        Assert.Equal(HockeyDataStatus.Unconfigured, harness.Store.Current.Status);
    }

    [Fact]
    public async Task ChangingFavoriteTeam_ReinitializesAndClearsThePreviousFinalMetadata()
    {
        var directory = CreateDataDirectory();
        try
        {
            await using var harness = new HockeyPollingCoordinatorTests.Harness(directory);
            RespondFinal(harness);

            var config = new FakeIntegrationConfig();
            config.Configure("1", "favorite-team", "TOR", null);
            var context = new StubIntegrationContext(new StubVariableApi(), new StubLocaleApi(), config);
            using var integration = CreateIntegration(harness);

            await integration.InitializeAsync(context);
            await TestWait.UntilAsync(
                () => harness.Store.Current.StateId == GameStatePresenter.FinalState,
                "final game before the team change");

            await TestWait.UntilAsync(
                () => harness.Metadata.Load() is
                {
                    FeaturedGameId: 2026020471,
                    FirstSeenFinalUtc: not null,
                },
                "final metadata persisted before the team change");

            var before = harness.Metadata.Load();
            Assert.Equal("favorite:TOR", before.ConfigurationFingerprint);
            Assert.Equal(2026020471, before.FeaturedGameId);
            Assert.NotNull(before.FirstSeenFinalUtc);

            // The host reinitializes the integration after a saved flow. FLA has no games here.
            config.Clear();
            config.Configure("1", "favorite-team", "FLA", null);
            harness.Api.ScheduleHandler = (_, _) =>
                Task.FromResult(SyntheticNhlModels.Schedule());
            harness.Api.LandingHandler = (_, _) =>
                throw new InvalidOperationException("no game should be landed");

            await integration.InitializeAsync(context);
            await TestWait.UntilAsync(
                () => harness.Store.Current.StateId == GameStatePresenter.NoGameState,
                "no game after the team change");

            await TestWait.UntilAsync(
                () => harness.Metadata.Load().ConfigurationFingerprint == "favorite:FLA",
                "metadata reset persisted after the team change");

            var after = harness.Metadata.Load();
            Assert.Equal("favorite:FLA", after.ConfigurationFingerprint);
            Assert.Null(after.FeaturedGameId);
            Assert.Null(after.FirstSeenFinalUtc);
            Assert.Null(harness.Store.Current.Selection);
            Assert.Equal(
                "no-game",
                (await integration.ReadAsync("state", TestContext.Current.CancellationToken)).Value);
            Assert.Null(
                (await integration.ReadAsync("matchup", TestContext.Current.CancellationToken)).Value);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task ChangingModeToPinnedGame_ReinitializesAndClearsThePreviousFinalMetadata()
    {
        var directory = CreateDataDirectory();
        try
        {
            await using var harness = new HockeyPollingCoordinatorTests.Harness(directory);
            RespondFinal(harness);

            var config = new FakeIntegrationConfig();
            config.Configure("1", "favorite-team", "TOR", null);
            var context = new StubIntegrationContext(new StubVariableApi(), new StubLocaleApi(), config);
            using var integration = CreateIntegration(harness);

            await integration.InitializeAsync(context);
            await TestWait.UntilAsync(
                () => harness.Store.Current.StateId == GameStatePresenter.FinalState,
                "final game before the mode change");

            var scheduleCallsBefore = harness.Api.Calls.Count(
                call => call.StartsWith("schedule:", StringComparison.Ordinal));

            config.Clear();
            config.Configure("1", "pinned-game", null, "2026029999");
            harness.Api.LandingHandler = (gameId, _) =>
                Task.FromResult(PinnedLiveLanding(gameId));

            await integration.InitializeAsync(context);
            await TestWait.UntilAsync(
                () => harness.Store.Current.StateId == GameStatePresenter.LiveState
                    && harness.Store.Current.Selection?.GameId == 2026029999,
                "pinned game after the mode change");

            await TestWait.UntilAsync(
                () => harness.Metadata.Load().ConfigurationFingerprint == "pinned:2026029999"
                    && harness.Metadata.Load().FeaturedGameId == 2026029999,
                "pinned metadata persisted after the mode change");

            var after = harness.Metadata.Load();
            Assert.Equal("pinned:2026029999", after.ConfigurationFingerprint);
            Assert.Equal(2026029999, after.FeaturedGameId);
            Assert.Null(after.FirstSeenFinalUtc);
            Assert.Equal(
                scheduleCallsBefore,
                harness.Api.Calls.Count(
                    call => call.StartsWith("schedule:", StringComparison.Ordinal)));
            Assert.Equal(
                "live",
                (await integration.ReadAsync("state", TestContext.Current.CancellationToken)).Value);
            Assert.Equal(
                2,
                (await integration.ReadAsync("home-score", TestContext.Current.CancellationToken)).Value);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public async Task FeaturedGameAction_ReportsEachStaticStateFromTheStore()
    {
        await using var harness = new HockeyPollingCoordinatorTests.Harness();
        var action = new FeaturedGameAction(
            harness.Store,
            harness.Activity,
            harness.Coordinator,
            harness.Time);

        Assert.Equal("unconfigured", await ActiveStateAsync(action));

        harness.Store.Publish(new HockeySnapshot
        {
            Status = HockeyDataStatus.Unavailable,
        });
        Assert.Equal("unavailable", await ActiveStateAsync(action));

        harness.Store.Publish(Snapshot(NhlGameState.Scheduled));
        Assert.Equal("scheduled", await ActiveStateAsync(action));

        harness.Store.Publish(Snapshot(NhlGameState.Live));
        Assert.Equal("live", await ActiveStateAsync(action));

        harness.Store.Publish(Snapshot(
            NhlGameState.Live,
            SyntheticNhlModels.Clock(1200, running: false, inIntermission: true)));
        Assert.Equal("intermission", await ActiveStateAsync(action));

        harness.Store.Publish(Snapshot(NhlGameState.Final));
        Assert.Equal("final", await ActiveStateAsync(action));

        var state = await action.GetActionStateAsync(
            new Dictionary<string, object?>(),
            TestContext.Current.CancellationToken);

        Assert.NotNull(state);
        Assert.Equal(10, state.States.Count);
        Assert.All(state.States, definition =>
        {
            Assert.False(string.IsNullOrWhiteSpace(definition.Id));
            Assert.False(definition.Label.IsEmpty);
            Assert.DoesNotContain(definition.Label.ToString(), character => char.IsAsciiDigit(character));
        });
    }

    [Fact]
    public async Task RefreshScoresAction_ReportsNotConfiguredSuccessAndFailureTruthfully()
    {
        await using var unconfigured = new HockeyPollingCoordinatorTests.Harness();
        await unconfigured.Coordinator.StartAsync(
            settings: null,
            cancellationToken: TestContext.Current.CancellationToken);

        var notConfigured = await ExecuteAsync(unconfigured, new RefreshScoresAction(unconfigured.Coordinator));
        Assert.Equal(ActionResultStatus.Failed, notConfigured.Status);
        Assert.Equal(ActionErrorCodes.NotConfigured, notConfigured.ErrorCode);
        await unconfigured.Coordinator.StopAsync();

        await using var healthy = new HockeyPollingCoordinatorTests.Harness();
        healthy.RespondLive();
        await healthy.Coordinator.StartAsync(
            HockeyPollingCoordinatorTests.Harness.Favorite(),
            cancellationToken: TestContext.Current.CancellationToken);
        await TestWait.UntilAsync(
            () => healthy.Store.Current.Status == HockeyDataStatus.Ok,
            "healthy poll");

        healthy.Time.Advance(HockeyPollingPolicy.MinimumRequestSpacing);
        var success = await ExecuteAsync(healthy, new RefreshScoresAction(healthy.Coordinator));
        Assert.Equal(ActionResultStatus.Succeeded, success.Status);
        await healthy.Coordinator.StopAsync();

        await using var failing = new HockeyPollingCoordinatorTests.Harness();
        failing.Api.ScheduleHandler = (_, _) => Task.FromException<NhlClubScheduleResponse>(
            new NhlApiException(
                "down",
                System.Net.HttpStatusCode.ServiceUnavailable,
                "club-schedule-season/TOR/now"));
        await failing.Coordinator.StartAsync(
            HockeyPollingCoordinatorTests.Harness.Favorite(),
            cancellationToken: TestContext.Current.CancellationToken);
        await TestWait.UntilAsync(
            () => failing.Store.Current.ConsecutiveFailures == 1,
            "failing poll");
        await failing.Coordinator.StopAsync();

        var skippedWithoutData = await ExecuteAsync(
            failing,
            new RefreshScoresAction(failing.Coordinator));
        Assert.Equal(ActionResultStatus.Failed, skippedWithoutData.Status);
        Assert.Equal(ActionErrorCodes.Timeout, skippedWithoutData.ErrorCode);

        failing.Time.Advance(HockeyPollingPolicy.GetBackoff(1));
        var providerFailure = await ExecuteAsync(
            failing,
            new RefreshScoresAction(failing.Coordinator));
        Assert.Equal(ActionResultStatus.Failed, providerFailure.Status);
        Assert.Equal(ActionErrorCodes.ProviderError, providerFailure.ErrorCode);
    }

    private static PluginIntegration CreateIntegration(
        HockeyPollingCoordinatorTests.Harness harness,
        IHockeySettingsSource? settingsSource = null)
    {
        var scoreboard = new HockeyScoreboardService(
            harness.Api,
            harness.Time,
            TimeZoneInfo.Utc,
            CultureInfo.InvariantCulture,
            NullLogger<HockeyScoreboardService>.Instance);
        var widget = new HockeyScoreboardWidget(scoreboard);
        var registry = new SportsRegistry([scoreboard]);

        return new PluginIntegration(
            Logger.None,
            harness.Coordinator,
            harness.Store,
            harness.Activity,
            settingsSource ?? new MacroDeckHockeySettingsSource(),
            harness.Time,
            widget,
            registry);
    }

    private static Task<FakeIntegrationConfig> ApplyFlowValuesAsync(ConfigFlowResult result)
    {
        Assert.Equal(ConfigFlowResultKind.Complete, result.Kind);
        Assert.NotNull(result.Values);

        var config = new FakeIntegrationConfig();
        var entryId = config.AddEntry();
        foreach (var pair in result.Values!)
        {
            config.Set(entryId, pair.Key, pair.Value.Value);
        }

        return Task.FromResult(config);
    }

    private static async Task SaveConfigValuesAsync(FakeIntegrationConfig config, string path)
    {
        var entries = await config.GetEntriesAsync(TestContext.Current.CancellationToken);
        var entry = Assert.Single(entries);
        var values = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var key in new[]
        {
            HockeyConfigKeys.Version,
            HockeyConfigKeys.Mode,
            HockeyConfigKeys.Team,
            HockeyConfigKeys.GameId,
        })
        {
            values[key] = await config.GetStringAsync(
                entry.Id,
                key,
                TestContext.Current.CancellationToken);
        }

        await File.WriteAllTextAsync(
            path,
            JsonSerializer.Serialize(values),
            TestContext.Current.CancellationToken);
    }

    private static async Task<FakeIntegrationConfig> LoadConfigValuesAsync(string path)
    {
        var json = await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken);
        var values = JsonSerializer.Deserialize<Dictionary<string, string?>>(json)
            ?? new Dictionary<string, string?>();
        var config = new FakeIntegrationConfig();
        config.Configure(
            values.GetValueOrDefault(HockeyConfigKeys.Version),
            values.GetValueOrDefault(HockeyConfigKeys.Mode),
            values.GetValueOrDefault(HockeyConfigKeys.Team),
            values.GetValueOrDefault(HockeyConfigKeys.GameId));
        return config;
    }

    private static async Task<string?> ActiveStateAsync(FeaturedGameAction action)
    {
        var state = await action.GetActionStateAsync(
            new Dictionary<string, object?>(),
            TestContext.Current.CancellationToken);

        return state?.ActiveStateId;
    }

    private static Task<ActionResult> ExecuteAsync(
        HockeyPollingCoordinatorTests.Harness harness,
        RefreshScoresAction action)
    {
        var executor = action.CreateExecutor();
        return executor.ExecuteAsync(new ActionExecutionContext
        {
            Parameters = new Dictionary<string, object>(),
            CancellationToken = TestContext.Current.CancellationToken,
        });
    }

    private static void RespondFinal(HockeyPollingCoordinatorTests.Harness harness)
    {
        var start = Start.AddHours(-3);
        harness.Api.ScheduleHandler = (_, _) => Task.FromResult(
            SyntheticNhlModels.Schedule(
                SyntheticNhlModels.ScheduleGame(
                    2026020471,
                    "FINAL",
                    start,
                    homeScore: 3,
                    awayScore: 2)));
        harness.Api.LandingHandler = (gameId, _) => Task.FromResult(
            SyntheticNhlModels.Landing(
                gameId,
                "FINAL",
                startTimeUtc: start,
                period: SyntheticNhlModels.Period(3, "REG"),
                home: SyntheticNhlModels.Team("TOR", score: 3),
                away: SyntheticNhlModels.Team("FLA", score: 2)));
    }

    private static NhlGameLandingResponse PinnedLiveLanding(long gameId) =>
        SyntheticNhlModels.Landing(
            gameId,
            "LIVE",
            startTimeUtc: Start.AddHours(-1),
            period: SyntheticNhlModels.Period(2, "REG"),
            clock: SyntheticNhlModels.Clock(600, running: false),
            home: SyntheticNhlModels.Team("TOR", score: 2),
            away: SyntheticNhlModels.Team("FLA", score: 1));

    private static string CreateDataDirectory()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            "opencode",
            "hockey-config-tests",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(directory);
        return directory;
    }

    private static void DeleteDirectory(string directory)
    {
        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
            // Best-effort cleanup.
        }
    }

    private static HockeySnapshot Snapshot(NhlGameState state, NhlClock? clock = null) => new()
    {
        Status = HockeyDataStatus.Ok,
        Selection = GameSelection.Resolved(
            2026020471,
            state,
            landing: SyntheticNhlModels.Landing(
                2026020471,
                state switch
                {
                    NhlGameState.Live => "LIVE",
                    NhlGameState.Final => "FINAL",
                    _ => "FUT",
                },
                startTimeUtc: Start.AddHours(-1),
                clock: clock)),
        ObservedAtUtc = Start,
        LastSuccessUtc = Start,
    };
}
