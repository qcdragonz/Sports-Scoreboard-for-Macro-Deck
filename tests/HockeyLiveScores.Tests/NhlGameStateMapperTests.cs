using HockeyLiveScores.Nhl;
using HockeyLiveScores.Nhl.Models;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class NhlGameStateMapperTests
{
    [Theory]
    [InlineData("FUT", NhlGameState.Scheduled)]
    [InlineData("PRE", NhlGameState.PreGame)]
    [InlineData("LIVE", NhlGameState.Live)]
    [InlineData("CRIT", NhlGameState.Critical)]
    [InlineData("FINAL", NhlGameState.Final)]
    [InlineData("OFF", NhlGameState.Final)]
    [InlineData("PPD", NhlGameState.Postponed)]
    [InlineData("CANC", NhlGameState.Canceled)]
    [InlineData("SUSP", NhlGameState.Suspended)]
    [InlineData("fut", NhlGameState.Scheduled)]
    [InlineData("crit", NhlGameState.Critical)]
    [InlineData("XYZ", NhlGameState.Unknown)]
    [InlineData(null, NhlGameState.Unknown)]
    public void MapGameState_MapsOnlyKnownCodes(string? value, NhlGameState expected)
    {
        Assert.Equal(expected, NhlGameStateMapper.MapGameState(value));
    }

    [Theory]
    [InlineData("OK", NhlScheduleState.Ok)]
    [InlineData("PPD", NhlScheduleState.Postponed)]
    [InlineData("CANC", NhlScheduleState.Canceled)]
    [InlineData("SUSP", NhlScheduleState.Suspended)]
    [InlineData("TBD", NhlScheduleState.Unknown)]
    [InlineData("XYZ", NhlScheduleState.Unknown)]
    [InlineData(null, NhlScheduleState.Unknown)]
    public void MapScheduleState_MapsOnlyKnownCodes(string? value, NhlScheduleState expected)
    {
        Assert.Equal(expected, NhlGameStateMapper.MapScheduleState(value));
    }

    [Fact]
    public void MapScheduleGame_UsesScheduleStateOnlyWhenGameStateIsUnknown()
    {
        var game = new NhlScheduleGame
        {
            GameState = "XYZ",
            GameScheduleState = "PPD",
        };

        Assert.Equal(NhlGameState.Postponed, NhlGameStateMapper.Map(game));

        game = new NhlScheduleGame
        {
            GameState = "LIVE",
            GameScheduleState = "PPD",
        };

        Assert.Equal(NhlGameState.Live, NhlGameStateMapper.Map(game));
    }

    [Fact]
    public void MapScheduleGame_LeavesUnknownWhenBothStatesAreUnknown()
    {
        var game = new NhlScheduleGame
        {
            GameState = "XYZ",
            GameScheduleState = "TBD",
        };

        Assert.Equal(NhlGameState.Unknown, NhlGameStateMapper.Map(game));
    }

    [Fact]
    public void MapLanding_UsesScheduleStateWhenGameStateIsUnknown()
    {
        var landing = new NhlGameLandingResponse
        {
            GameState = "XYZ",
            GameScheduleState = "CANC",
        };

        Assert.Equal(NhlGameState.Canceled, NhlGameStateMapper.Map(landing));
    }
}
