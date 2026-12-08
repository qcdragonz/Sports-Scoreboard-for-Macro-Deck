using HockeyLiveScores.Nhl;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class NhlIdentifiersTests
{
    [Theory]
    [InlineData("TOR", "TOR")]
    [InlineData("tor", "TOR")]
    [InlineData(" Tor ", "TOR")]
    [InlineData("UTA", "UTA")]
    public void TryNormalizeTeamAbbreviation_AcceptsCurrentTeams(string value, string expected)
    {
        Assert.True(NhlIdentifiers.TryNormalizeTeamAbbreviation(value, out var normalized));
        Assert.Equal(expected, normalized);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("TO")]
    [InlineData("TORONTO")]
    [InlineData("ZZZ")]
    [InlineData("ARI")]
    public void TryNormalizeTeamAbbreviation_RejectsUnknownValues(string? value)
    {
        Assert.False(NhlIdentifiers.TryNormalizeTeamAbbreviation(value, out var normalized));
        Assert.Equal(string.Empty, normalized);
    }

    [Theory]
    [InlineData(2026020471L)]
    [InlineData(2026010007L)]
    [InlineData(1000000000L)]
    [InlineData(9999999999L)]
    public void IsValidGameId_AcceptsTenDigitIds(long value)
    {
        Assert.True(NhlIdentifiers.IsValidGameId(value));
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(1L)]
    [InlineData(999999999L)]
    [InlineData(10000000000L)]
    [InlineData(-2026020471L)]
    public void IsValidGameId_RejectsOtherValues(long value)
    {
        Assert.False(NhlIdentifiers.IsValidGameId(value));
    }

    [Fact]
    public void TryParseGameId_AcceptsTenDigitString()
    {
        Assert.True(NhlIdentifiers.TryParseGameId("2026020471", out var gameId));
        Assert.Equal(2026020471L, gameId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" 2026020471 ")]
    [InlineData("202602047")]
    [InlineData("20260204711")]
    [InlineData("-2026020471")]
    [InlineData("not-a-game")]
    public void TryParseGameId_RejectsOtherStrings(string? value)
    {
        Assert.False(NhlIdentifiers.TryParseGameId(value, out var gameId));
        Assert.Equal(0L, gameId);
    }
}
