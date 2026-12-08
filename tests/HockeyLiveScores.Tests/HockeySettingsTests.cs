using System.Globalization;
using HockeyLiveScores.Nhl;
using HockeyLiveScores.Runtime;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class HockeySettingsTests
{
    [Fact]
    public void FavoriteTeam_NormalizesTheAbbreviation()
    {
        var settings = new HockeySettings
        {
            Mode = HockeySelectionMode.FavoriteTeam,
            FavoriteTeamAbbreviation = "tor",
        };

        Assert.True(settings.TryNormalize(out var normalized));
        Assert.Equal(HockeySelectionMode.FavoriteTeam, normalized.Mode);
        Assert.Equal("TOR", normalized.FavoriteTeam);
        Assert.Null(normalized.PinnedGameId);
        Assert.Equal("favorite:TOR", normalized.Fingerprint);
    }

    [Fact]
    public void PinnedGame_RequiresATenDigitId()
    {
        var valid = new HockeySettings
        {
            Mode = HockeySelectionMode.PinnedGame,
            PinnedGameId = 2026020471,
        };
        var invalid = valid with { PinnedGameId = 123 };

        Assert.True(valid.TryNormalize(out var normalized));
        Assert.Equal("pinned:2026020471", normalized.Fingerprint);
        Assert.False(invalid.TryNormalize(out _));
    }

    [Fact]
    public void MissingOrInvalidValues_AreUnconfigured()
    {
        Assert.False(new HockeySettings().TryNormalize(out _));
        Assert.False(new HockeySettings
        {
            Mode = HockeySelectionMode.FavoriteTeam,
            FavoriteTeamAbbreviation = "NOTATeam",
        }.TryNormalize(out _));
        Assert.False(new HockeySettings
        {
            Mode = HockeySelectionMode.PinnedGame,
            PinnedGameId = null,
        }.TryNormalize(out _));
    }

    [Fact]
    public void Parser_ReadsAValidFavoriteTeamEntry()
    {
        var result = HockeySettingsParser.Parse("1", "favorite-team", "tor", null);

        Assert.Equal(HockeyConfigurationProblem.None, result.Problem);
        Assert.NotNull(result.Settings);
        Assert.Equal(HockeySelectionMode.FavoriteTeam, result.Settings.Mode);
        Assert.Equal("TOR", result.Settings.FavoriteTeamAbbreviation);
        Assert.Null(result.Settings.PinnedGameId);
    }

    [Fact]
    public void Parser_ReadsAValidPinnedGameEntry()
    {
        var result = HockeySettingsParser.Parse("1", "pinned-game", null, "2026020471");

        Assert.Equal(HockeyConfigurationProblem.None, result.Problem);
        Assert.NotNull(result.Settings);
        Assert.Equal(HockeySelectionMode.PinnedGame, result.Settings.Mode);
        Assert.Equal(2026020471, result.Settings.PinnedGameId);
        Assert.Null(result.Settings.FavoriteTeamAbbreviation);
    }

    [Theory]
    [InlineData(null, "favorite-team", "TOR", null, HockeyConfigurationProblem.MissingVersion)]
    [InlineData("2", "favorite-team", "TOR", null, HockeyConfigurationProblem.UnsupportedVersion)]
    [InlineData("1", null, "TOR", null, HockeyConfigurationProblem.MissingMode)]
    [InlineData("1", "other", "TOR", null, HockeyConfigurationProblem.UnknownMode)]
    [InlineData("1", "favorite-team", null, null, HockeyConfigurationProblem.MissingFavoriteTeam)]
    [InlineData("1", "favorite-team", "XYZ", null, HockeyConfigurationProblem.InvalidFavoriteTeam)]
    [InlineData("1", "pinned-game", null, null, HockeyConfigurationProblem.MissingGameId)]
    [InlineData("1", "pinned-game", null, "12345", HockeyConfigurationProblem.InvalidGameId)]
    public void Parser_RejectsInvalidOrMissingValues(
        string? version,
        string? mode,
        string? team,
        string? gameId,
        HockeyConfigurationProblem expected)
    {
        var result = HockeySettingsParser.Parse(version, mode, team, gameId);

        Assert.Equal(expected, result.Problem);
        Assert.Null(result.Settings);
    }

    [Fact]
    public async Task Source_NoEntry_IsUnconfigured()
    {
        var source = new MacroDeckHockeySettingsSource();
        var config = new FakeIntegrationConfig();

        var result = await source.LoadAsync(config, TestContext.Current.CancellationToken);

        Assert.Equal(HockeyConfigurationProblem.NoEntry, result.Problem);
        Assert.Null(result.Settings);
    }

    [Fact]
    public async Task Source_ReadsTheSavedFavoriteTeam()
    {
        var source = new MacroDeckHockeySettingsSource();
        var config = new FakeIntegrationConfig();
        config.Configure("1", "favorite-team", "TOR", null);

        var result = await source.LoadAsync(config, TestContext.Current.CancellationToken);

        Assert.Equal(HockeyConfigurationProblem.None, result.Problem);
        Assert.Equal("TOR", result.Settings?.FavoriteTeamAbbreviation);
    }

    [Fact]
    public async Task Source_ReadsTheSavedPinnedGame()
    {
        var source = new MacroDeckHockeySettingsSource();
        var config = new FakeIntegrationConfig();
        config.Configure("1", "pinned-game", null, "2026020471");

        var result = await source.LoadAsync(config, TestContext.Current.CancellationToken);

        Assert.Equal(HockeyConfigurationProblem.None, result.Problem);
        Assert.Equal(2026020471, result.Settings?.PinnedGameId);
    }

    [Fact]
    public async Task Source_TreatsAReadFailureAsCorruptAndUnconfigured()
    {
        var source = new MacroDeckHockeySettingsSource();
        var config = new FakeIntegrationConfig
        {
            ReadException = new InvalidOperationException("unreadable entry"),
        };

        var result = await source.LoadAsync(config, TestContext.Current.CancellationToken);

        Assert.Equal(HockeyConfigurationProblem.Corrupt, result.Problem);
        Assert.Null(result.Settings);
    }

    [Fact]
    public void TeamCatalog_ContainsAllThirtyTwoValidTeamsExactlyOnce()
    {
        Assert.Equal(32, HockeyTeamCatalog.All.Count);
        Assert.Equal(
            32,
            HockeyTeamCatalog.All
                .Select(team => team.Abbreviation)
                .Distinct(StringComparer.Ordinal)
                .Count());

        foreach (var team in HockeyTeamCatalog.All)
        {
            Assert.True(NhlIdentifiers.TryNormalizeTeamAbbreviation(team.Abbreviation, out var normalized));
            Assert.Equal(team.Abbreviation, normalized);
            Assert.False(string.IsNullOrWhiteSpace(team.Name));
        }
    }

    [Theory]
    [InlineData(HockeyConfigurationProblem.NoEntry)]
    [InlineData(HockeyConfigurationProblem.MissingVersion)]
    [InlineData(HockeyConfigurationProblem.UnsupportedVersion)]
    [InlineData(HockeyConfigurationProblem.MissingMode)]
    [InlineData(HockeyConfigurationProblem.UnknownMode)]
    [InlineData(HockeyConfigurationProblem.MissingFavoriteTeam)]
    [InlineData(HockeyConfigurationProblem.InvalidFavoriteTeam)]
    [InlineData(HockeyConfigurationProblem.MissingGameId)]
    [InlineData(HockeyConfigurationProblem.InvalidGameId)]
    [InlineData(HockeyConfigurationProblem.Corrupt)]
    public void ConfigurationMessages_AreLocalizedAndNonEmpty(HockeyConfigurationProblem problem)
    {
        var message = HockeyConfigurationMessages.Describe(problem);

        Assert.False(message.IsEmpty);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("en-CA")]
    public void ConfigurationMessages_ResolveToACatalogTemplate(string cultureName)
    {
        var message = HockeyConfigurationMessages.Resolve(
            HockeyConfigurationProblem.InvalidGameId,
            CultureInfo.GetCultureInfo(cultureName));

        Assert.Equal(
            "A game ID must contain exactly ten digits, for example 2026020471.",
            message);
        Assert.DoesNotContain("Config.Errors", message, StringComparison.Ordinal);
    }
}
