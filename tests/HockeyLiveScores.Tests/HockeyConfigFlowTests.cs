using System.Text.Json;
using HockeyLiveScores.Runtime;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.ConfigFlow;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class HockeyConfigFlowTests
{
    [Fact]
    public async Task Start_ReturnsTheSingleSelectionStepWithBothModesAndAllTeams()
    {
        var flow = new HockeyConfigFlow();

        var result = await flow.StartAsync(
            new StubConfigFlowContext(),
            TestContext.Current.CancellationToken);

        Assert.Equal(ConfigFlowResultKind.Step, result.Kind);
        var step = Assert.IsType<ConfigFlowStep>(result.NextStep);
        Assert.Equal(HockeyConfigFlow.SelectionStepId, step.StepId);
        Assert.False(step.Title.IsEmpty);
        Assert.False(step.Description.IsEmpty);

        var mode = Assert.Single(step.Fields, field => field.Name == HockeyConfigKeys.Mode);
        Assert.Equal(ActionParameterType.Choice, mode.Type);
        Assert.True(mode.Required);
        Assert.Equal(
            [HockeyConfigKeys.FavoriteTeamMode, HockeyConfigKeys.PinnedGameMode],
            mode.Options!.Select(option => option.Value));

        var team = Assert.Single(step.Fields, field => field.Name == HockeyConfigKeys.Team);
        Assert.Equal(ActionParameterType.Choice, team.Type);
        Assert.Equal(32, team.Options!.Count);
        Assert.Equal(HockeyTeamCatalog.All.Select(item => item.Abbreviation), team.Options.Select(option => option.Value));
        Assert.Equal(HockeyTeamCatalog.All.Select(item => item.Name), team.Options.Select(option => option.Label.ToString()));
        Assert.Equal(HockeyConfigKeys.Mode, team.VisibleWhen?.ParameterName);
        Assert.Equal([HockeyConfigKeys.FavoriteTeamMode], team.VisibleWhen!.Values);

        var gameId = Assert.Single(step.Fields, field => field.Name == HockeyConfigKeys.GameId);
        Assert.Equal(ActionParameterType.String, gameId.Type);
        Assert.True(gameId.Required);
        Assert.Equal(10, gameId.MaxLength);
        Assert.Equal(@"^\d{10}$", gameId.ValidationRegex);
        Assert.Equal(HockeyConfigKeys.Mode, gameId.VisibleWhen?.ParameterName);
        Assert.Equal([HockeyConfigKeys.PinnedGameMode], gameId.VisibleWhen!.Values);
    }

    [Fact]
    public async Task SubmitFavoriteTeam_SavesTheNormalizedAbbreviationAndClearsTheGameId()
    {
        var result = await Submit(new Dictionary<string, object?>
        {
            [HockeyConfigKeys.Mode] = HockeyConfigKeys.FavoriteTeamMode,
            [HockeyConfigKeys.Team] = "tor",
            [HockeyConfigKeys.GameId] = "2026020471",
        });

        Assert.Equal(ConfigFlowResultKind.Complete, result.Kind);
        Assert.Equal("Sports Scoreboard", result.EntryTitle);
        Assert.Equal("1", Value(result, HockeyConfigKeys.Version));
        Assert.Equal(HockeyConfigKeys.FavoriteTeamMode, Value(result, HockeyConfigKeys.Mode));
        Assert.Equal("TOR", Value(result, HockeyConfigKeys.Team));
        Assert.Equal(string.Empty, Value(result, HockeyConfigKeys.GameId));
    }

    [Fact]
    public async Task SubmitPinnedGame_SavesTheTenDigitIdAndClearsTheTeam()
    {
        var result = await Submit(new Dictionary<string, object?>
        {
            [HockeyConfigKeys.Mode] = HockeyConfigKeys.PinnedGameMode,
            [HockeyConfigKeys.Team] = "TOR",
            [HockeyConfigKeys.GameId] = "2026020471",
        });

        Assert.Equal(ConfigFlowResultKind.Complete, result.Kind);
        Assert.Equal("1", Value(result, HockeyConfigKeys.Version));
        Assert.Equal(HockeyConfigKeys.PinnedGameMode, Value(result, HockeyConfigKeys.Mode));
        Assert.Equal(string.Empty, Value(result, HockeyConfigKeys.Team));
        Assert.Equal("2026020471", Value(result, HockeyConfigKeys.GameId));
    }

    [Fact]
    public async Task Submit_AcceptsJsonElementInputValues()
    {
        var result = await Submit(new Dictionary<string, object?>
        {
            [HockeyConfigKeys.Mode] = JsonSerializer.SerializeToElement(HockeyConfigKeys.FavoriteTeamMode),
            [HockeyConfigKeys.Team] = JsonSerializer.SerializeToElement("TOR"),
        });

        Assert.Equal(ConfigFlowResultKind.Complete, result.Kind);
        Assert.Equal("TOR", Value(result, HockeyConfigKeys.Team));
    }

    [Theory]
    [InlineData(null, null, null, HockeyConfigKeys.Mode)]
    [InlineData("", null, null, HockeyConfigKeys.Mode)]
    [InlineData("unknown", null, null, HockeyConfigKeys.Mode)]
    [InlineData(HockeyConfigKeys.FavoriteTeamMode, null, null, HockeyConfigKeys.Team)]
    [InlineData(HockeyConfigKeys.FavoriteTeamMode, "", null, HockeyConfigKeys.Team)]
    [InlineData(HockeyConfigKeys.FavoriteTeamMode, "XYZ", null, HockeyConfigKeys.Team)]
    [InlineData(HockeyConfigKeys.PinnedGameMode, null, null, HockeyConfigKeys.GameId)]
    [InlineData(HockeyConfigKeys.PinnedGameMode, null, "", HockeyConfigKeys.GameId)]
    [InlineData(HockeyConfigKeys.PinnedGameMode, null, "12345", HockeyConfigKeys.GameId)]
    [InlineData(HockeyConfigKeys.PinnedGameMode, null, "20260204AB", HockeyConfigKeys.GameId)]
    public async Task Submit_InvalidOrMissingValues_ReturnAFieldError(
        string? mode,
        string? team,
        string? gameId,
        string expectedField)
    {
        var input = new Dictionary<string, object?>();
        if (mode is not null)
        {
            input[HockeyConfigKeys.Mode] = mode;
        }

        if (team is not null)
        {
            input[HockeyConfigKeys.Team] = team;
        }

        if (gameId is not null)
        {
            input[HockeyConfigKeys.GameId] = gameId;
        }

        var result = await Submit(input);

        Assert.Equal(ConfigFlowResultKind.Error, result.Kind);
        Assert.NotNull(result.FieldErrors);
        var error = Assert.Single(result.FieldErrors!);
        Assert.Equal(expectedField, error.Key);
        Assert.False(error.Value.IsEmpty);
        Assert.Equal(HockeyConfigFlow.SelectionStepId, result.NextStep?.StepId);
    }

    [Fact]
    public async Task Submit_UnknownStep_ReturnsAnErrorWithoutSaving()
    {
        var flow = new HockeyConfigFlow();

        var result = await flow.SubmitAsync(
            "other-step",
            new Dictionary<string, object?>(),
            new StubConfigFlowContext(),
            TestContext.Current.CancellationToken);

        Assert.Equal(ConfigFlowResultKind.Error, result.Kind);
        Assert.False(result.ErrorMessage.IsEmpty);
        Assert.Equal(HockeyConfigFlow.SelectionStepId, result.NextStep?.StepId);
    }

    private static Task<ConfigFlowResult> Submit(IReadOnlyDictionary<string, object?> input) =>
        new HockeyConfigFlow().SubmitAsync(
            HockeyConfigFlow.SelectionStepId,
            input,
            new StubConfigFlowContext(),
            TestContext.Current.CancellationToken);

    private static string? Value(ConfigFlowResult result, string key) =>
        result.Values is not null && result.Values.TryGetValue(key, out var value)
            ? value.Value
            : null;
}
