using System.Text.Json;
using HockeyLiveScores.Nhl;
using HockeyLiveScores.Runtime;
using HockeyLiveScores.Sports;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Testing;
using Xunit;

namespace HockeyLiveScores.Tests;

public sealed class HockeyScoreboardConfigurationTests
{
    private static readonly string[] MultiTeams = ["mtl", "MTL", "TOR", "ZZZ", "BOS"];
    private static readonly string[] NbaTeamsSingle = ["TOR"];
    private static readonly string[] NbaTeamsPair = ["TOR", "BOS"];
    private static readonly string[] NbaSpecificTeams = ["gs", "NO", "ZZZ"];
    private static readonly string[] MlbTeams = ["TOR", "NYY", "CWS"];
    private static readonly string[] SoccerTeamsWithDuplicates = ["1", "2", "2", "bounded-provider-id"];
    private static readonly string[] SoccerSingleTeam = ["1"];
    private static readonly string[] NhlSingleTeam = ["MTL"];
    private static readonly IReadOnlyList<SportTeam> PremierLeagueTeams =
    [
        new SportTeam("1", "FC Arsenal") { ShortName = "Arsenal" },
        new SportTeam("2", "Liverpool") { ShortName = "Liverpool" },
    ];
    private static readonly IReadOnlyList<SportTeam> BundesligaTeams =
    [
        new SportTeam("10", "FC Bayern") { ShortName = "Bayern" },
    ];

    [Fact]
    public void MissingConfiguration_UsesSafeDefaults()
    {
        var config = HockeyScoreboardConfiguration.Parse(JsonSerializer.SerializeToElement(new { }));

        Assert.Equal(HockeyScoreboardConfiguration.TeamScopeAll, config.TeamScope);
        Assert.Equal(SportsIds.Nhl, config.SportId);
        Assert.Empty(config.Teams);
        Assert.True(config.ShowLive);
        Assert.True(config.ShowScheduled);
        Assert.True(config.ShowFinal);
        Assert.True(config.ShowScores);
        Assert.True(config.ShowStatus);
        Assert.True(config.ShowPeriodClock);
        Assert.True(config.ShowStartTime);
        Assert.True(config.ShowFinalDetail);
        Assert.Equal(HockeyScoreboardConfiguration.TeamDisplayAbbreviation, config.TeamDisplay);
        Assert.Equal(HockeyScoreboardConfiguration.DisplayModeAuto, config.DisplayMode);
    }

    [Theory]
    [InlineData("all", HockeyScoreboardConfiguration.TeamScopeAll, 0)]
    [InlineData("MTL", HockeyScoreboardConfiguration.TeamScopeSelected, 1)]
    [InlineData("mtl", HockeyScoreboardConfiguration.TeamScopeSelected, 1)]
    [InlineData("ZZZ", HockeyScoreboardConfiguration.TeamScopeAll, 0)]
    public void LegacyTeamKey_MigratesSafely(
        string legacyTeam,
        string expectedScope,
        int expectedCount)
    {
        var config = HockeyScoreboardConfiguration.Parse(
            JsonSerializer.SerializeToElement(new { team = legacyTeam }));

        Assert.Equal(expectedScope, config.TeamScope);
        Assert.Equal(expectedCount, config.Teams.Count);
        if (expectedCount == 1)
        {
            Assert.Equal("MTL", config.Teams[0]);
        }
    }

    [Theory]
    [InlineData("nba", SportsIds.Nba)]
    [InlineData("NHL", SportsIds.Nhl)]
    [InlineData("unknown", SportsIds.Nhl)]
    public void SportSelection_ParsesKnownValuesAndFallsBackToNhl(
        string sport,
        string expected)
    {
        var config = HockeyScoreboardConfiguration.Parse(JsonSerializer.SerializeToElement(new
        {
            sport,
            teamScope = "selected",
            teams = NbaTeamsSingle,
        }));

        Assert.Equal(expected, config.SportId);
    }

    [Fact]
    public void NbaTeamConfiguration_UsesNbaTeamCodes()
    {
        var config = HockeyScoreboardConfiguration.Parse(JsonSerializer.SerializeToElement(new
        {
            sport = "nba",
            teamScope = "selected",
            teams = NbaSpecificTeams,
        }));

        Assert.Equal(SportsIds.Nba, config.SportId);
        Assert.Equal(["GS", "NO"], config.Teams);
    }

    [Fact]
    public void MlbTeamConfiguration_UsesMlbTeamCodes()
    {
        var config = HockeyScoreboardConfiguration.Parse(JsonSerializer.SerializeToElement(new
        {
            sport = "mlb",
            teamScope = "selected",
            teams = MlbTeams,
        }));

        Assert.Equal(SportsIds.Mlb, config.SportId);
        Assert.Equal(["TOR", "NYY", "CWS"], config.Teams);
        Assert.Single(config.Filter(MlbSnapshot()));
    }

    [Fact]
    public async Task Tile_MlbShowsInningSituationAndExtraInningFinal()
    {
        var surface = WidgetSurface();
        var state = new UiState<SportsScoreboardSnapshot>(MlbSnapshot());
        var config = new HockeyScoreboardConfiguration
        {
            SportId = SportsIds.Mlb,
            TeamDisplay = HockeyScoreboardConfiguration.TeamDisplayName,
        };
        var host = UiTestHost.Render(
            HockeyScoreboardWidget.BuildRoot(state, config, surface),
            surface);
        host.SetBox(4.1, 1);

        Assert.NotEmpty(host.ByText("MLB"));
        Assert.NotEmpty(host.ByText("Bottom 5th"));
        Assert.NotEmpty(host.ByText("1 out"));
        Assert.NotEmpty(host.ByText("2-1"));
        Assert.NotEmpty(host.ByText("Toronto Blue Jays"));
    }

    [Fact]
    public void SportsCatalog_ProvidesTheCatalogForEachImplementedSport()
    {
        Assert.Equal(32, SportsCatalog.TeamsFor(SportsIds.Nhl).Count);
        Assert.Equal(30, SportsCatalog.TeamsFor(SportsIds.Nba).Count);
        Assert.Equal(30, SportsCatalog.TeamsFor(SportsIds.Mlb).Count);
        Assert.Equal("Toronto Raptors", SportsCatalog.TeamsFor(SportsIds.Nba)
            .Single(team => team.Abbreviation == "TOR").Name);
        Assert.Equal("Toronto Blue Jays", SportsCatalog.TeamsFor(SportsIds.Mlb)
            .Single(team => team.Abbreviation == "TOR").Name);
    }

    [Fact]
    public void LegacyAll_IsEquivalentToNewDefaults()
    {
        var legacy = HockeyScoreboardConfiguration.Parse(
            JsonSerializer.SerializeToElement(new { team = "all" }));
        var defaults = HockeyScoreboardConfiguration.Parse(
            JsonSerializer.SerializeToElement(new { }));

        Assert.Equal(defaults.TeamScope, legacy.TeamScope);
        Assert.Equal(defaults.Teams, legacy.Teams);
        Assert.Equal(defaults.ShowLive, legacy.ShowLive);
        Assert.Equal(defaults.DisplayMode, legacy.DisplayMode);
    }

    [Fact]
    public void NewMultiTeamConfiguration_NormalizesDuplicatesAndDropsInvalidCodes()
    {
        var config = HockeyScoreboardConfiguration.Parse(JsonSerializer.SerializeToElement(new
        {
            teamScope = "selected",
            teams = MultiTeams,
        }));

        Assert.Equal(HockeyScoreboardConfiguration.TeamScopeSelected, config.TeamScope);
        Assert.Equal(["MTL", "TOR", "BOS"], config.Teams);
    }

    [Fact]
    public void EmptySelectedTeamList_ProducesNoGames()
    {
        var config = HockeyScoreboardConfiguration.Parse(JsonSerializer.SerializeToElement(new
        {
            teamScope = "selected",
            teams = Array.Empty<string>(),
        }));

        Assert.Empty(config.Filter(Snapshot()));
    }

    [Fact]
    public void MalformedAndWrongTypedProperties_FallBackWithoutThrowing()
    {
        var config = HockeyScoreboardConfiguration.Parse(JsonSerializer.SerializeToElement(new
        {
            teamScope = 7,
            teams = "MTL",
            showLive = "yes",
            teamDisplay = "unknown",
            displayMode = 42,
        }));

        Assert.Equal(HockeyScoreboardConfiguration.TeamScopeAll, config.TeamScope);
        Assert.Empty(config.Teams);
        Assert.True(config.ShowLive);
        Assert.Equal(HockeyScoreboardConfiguration.TeamDisplayAbbreviation, config.TeamDisplay);
        Assert.Equal(HockeyScoreboardConfiguration.DisplayModeAuto, config.DisplayMode);
    }

    [Fact]
    public void DefaultData_RoundTripsAsTheDefaultConfiguration()
    {
        var element = JsonDocument.Parse(HockeyScoreboardConfiguration.DefaultData).RootElement;
        var config = HockeyScoreboardConfiguration.Parse(element);

        Assert.True(config.IsAllTeams);
        Assert.Equal(SportsIds.Nhl, config.SportId);
        Assert.True(config.ShowLive);
        Assert.True(config.ShowScheduled);
        Assert.True(config.ShowFinal);
        Assert.Equal(HockeyScoreboardConfiguration.DisplayModeAuto, config.DisplayMode);
    }

    [Fact]
    public void OneTeamFilter_ReturnsOnlyItsGames()
    {
        var config = new HockeyScoreboardConfiguration
        {
            TeamScope = HockeyScoreboardConfiguration.TeamScopeSelected,
            Teams = ["MTL"],
        };

        Assert.Equal(["1", "5", "7"], config.Filter(Snapshot()).Select(game => game.GameKey));
    }

    [Fact]
    public void MultipleTeamFilter_ReturnsGamesInvolvingAnySelectedTeamOnce()
    {
        var config = new HockeyScoreboardConfiguration
        {
            TeamScope = HockeyScoreboardConfiguration.TeamScopeSelected,
            Teams = ["MTL", "BOS"],
        };

        var rows = config.Filter(Snapshot());

        Assert.Equal(["1", "2", "5", "7"], rows.Select(game => game.GameKey));
        Assert.Equal(rows.Count, rows.Select(game => game.GameKey).Distinct().Count());
        Assert.Single(rows, game => game.GameKey == "7");
    }

    [Theory]
    [InlineData(true, false, false, new string[] { "1", "2" })]
    [InlineData(false, true, false, new string[] { "3" })]
    [InlineData(false, false, true, new string[] { "4", "5", "7" })]
    [InlineData(true, true, false, new string[] { "1", "2", "3" })]
    [InlineData(true, false, true, new string[] { "1", "2", "4", "5", "7" })]
    [InlineData(true, true, true, new string[] { "1", "2", "3", "4", "5", "6", "7" })]
    [InlineData(false, false, false, new string[] { })]
    public void StateFilters_AreIndependent(
        bool live,
        bool scheduled,
        bool final,
        string[] expected)
    {
        var config = new HockeyScoreboardConfiguration
        {
            ShowLive = live,
            ShowScheduled = scheduled,
            ShowFinal = final,
        };

        Assert.Equal(expected, config.Filter(Snapshot()).Select(game => game.GameKey));
    }

    [Fact]
    public void PostponedRows_AppearOnlyInTheUnfilteredDefault()
    {
        var all = new HockeyScoreboardConfiguration();
        var liveOnly = new HockeyScoreboardConfiguration { ShowScheduled = false, ShowFinal = false };

        Assert.Contains(all.Filter(Snapshot()), game => game.GameKey == "6");
        Assert.DoesNotContain(liveOnly.Filter(Snapshot()), game => game.GameKey == "6");
    }

    [Fact]
    public void ConfigurationUi_OffersMultiSelectAndBooleanControls()
    {
        var root = HockeyScoreboardWidget.BuildConfiguration(
            JsonSerializer.SerializeToElement(new { team = "MTL" }));
        var host = UiTestHost.Render(root);

        Assert.NotEmpty(host.ByType("multiselect"));
        Assert.True(host.ByType("boolean").Count >= 8);
        Assert.NotEmpty(host.ByType("choice"));
    }

    [Fact]
    public void Tile_NbaUsesQuarterAndGameClock()
    {
        var surface = WidgetSurface();
        var snapshot = new UiState<SportsScoreboardSnapshot>(new SportsScoreboardSnapshot
        {
            SportId = SportsIds.Nba,
            Date = new DateOnly(2026, 12, 6),
            Status = SportsDataStatus.Ok,
            Games =
            [
                new SportGame
                {
                    SportId = SportsIds.Nba,
                    GameKey = "nba-1",
                    AwayAbbreviation = "BOS",
                    HomeAbbreviation = "TOR",
                    AwayScore = 54,
                    HomeScore = 58,
                    StatusText = "Live",
                    StatusLine = "Live Q2 5:42",
                    Period = "Q2",
                    Clock = "5:42",
                    IsLive = true,
                    SortRank = 0,
                },
            ],
        });
        var config = new HockeyScoreboardConfiguration
        {
            SportId = SportsIds.Nba,
            TeamDisplay = HockeyScoreboardConfiguration.TeamDisplayName,
        };
        var host = UiTestHost.Render(
            HockeyScoreboardWidget.BuildRoot(snapshot, config, surface),
            surface);
        host.SetBox(4.1, 1);

        Assert.NotEmpty(host.ByText("Q2"));
        Assert.NotEmpty(host.ByText("5:42"));
        Assert.NotEmpty(host.ByText("Toronto Raptors"));
    }

    [Fact]
    public void Tile_HidesAndShowsScoresStatusClockStartAndFinalDetail()
    {
        var surface = WidgetSurface();
        var snapshot = new UiState<SportsScoreboardSnapshot>(Snapshot());

        var hidden = Config(
            showScores: false,
            showStatus: false,
            showPeriodClock: false,
            showStartTime: false,
            showFinalDetail: false);
        var hiddenHost = UiTestHost.Render(
            HockeyScoreboardWidget.BuildRoot(snapshot, hidden, surface),
            surface);
        hiddenHost.SetBox(4.1, 1);

        Assert.DoesNotContain("away-score", hiddenHost.Describe(), StringComparison.Ordinal);
        Assert.Empty(hiddenHost.ByText("2nd"));
        Assert.Empty(hiddenHost.ByText("10:00"));
        Assert.Empty(hiddenHost.ByText("7:30 PM"));
        Assert.Empty(hiddenHost.ByText("(OT)"));

        var shown = new HockeyScoreboardConfiguration();
        var shownHost = UiTestHost.Render(
            HockeyScoreboardWidget.BuildRoot(snapshot, shown, surface),
            surface);
        shownHost.SetBox(4.1, 1);

        Assert.Contains("away-score", shownHost.Describe(), StringComparison.Ordinal);
        Assert.NotEmpty(shownHost.ByText("2nd"));
        Assert.NotEmpty(shownHost.ByText("10:00"));
        Assert.NotEmpty(shownHost.ByText("7:30 PM"));
        Assert.NotEmpty(shownHost.ByText("(OT)"));
    }

    [Fact]
    public void Tile_TallLayoutUsesTheThreeRowVariant()
    {
        var surface = WidgetSurface();
        var host = UiTestHost.Render(
            HockeyScoreboardWidget.BuildRoot(
                new UiState<SportsScoreboardSnapshot>(Snapshot()),
                new HockeyScoreboardConfiguration(),
                surface),
            surface);
        host.SetBox(1, 2);

        Assert.NotEmpty(host.ByText("Intermission"));
        Assert.Empty(host.ByText("Final (OT)"));
    }

    [Fact]
    public void Tile_UsesFullTeamNamesWhenRequested()
    {
        var surface = WidgetSurface();
        var host = UiTestHost.Render(
            HockeyScoreboardWidget.BuildRoot(
                new UiState<SportsScoreboardSnapshot>(Snapshot()),
                new HockeyScoreboardConfiguration
                {
                    TeamDisplay = HockeyScoreboardConfiguration.TeamDisplayName,
                },
                surface),
            surface);
        host.SetBox(4.1, 1);

        Assert.NotEmpty(host.ByText("Montreal Canadiens"));
        Assert.NotEmpty(host.ByText("Ottawa Senators"));
    }

    [Fact]
    public void DisplayModes_DifferInSecondaryDetailAndRowCapacity()
    {
        var surface = WidgetSurface();
        var snapshot = new UiState<SportsScoreboardSnapshot>(Snapshot());

        var compact = UiTestHost.Render(
            HockeyScoreboardWidget.BuildRoot(
                snapshot,
                new HockeyScoreboardConfiguration
                {
                    DisplayMode = HockeyScoreboardConfiguration.DisplayModeCompact,
                },
                surface),
            surface);
        compact.SetBox(4.1, 1);
        Assert.NotEmpty(compact.ByText("Live"));
        Assert.Empty(compact.ByText("2nd"));
        Assert.Empty(compact.ByText("10:00"));

        var detailed = UiTestHost.Render(
            HockeyScoreboardWidget.BuildRoot(
                snapshot,
                new HockeyScoreboardConfiguration
                {
                    DisplayMode = HockeyScoreboardConfiguration.DisplayModeDetailed,
                },
                surface),
            surface);
        detailed.SetBox(4.1, 1);
        Assert.NotEmpty(detailed.ByText("2nd"));
        Assert.NotEmpty(detailed.ByText("10:00"));
    }

    [Fact]
    public void Tile_NoStateFiltersShowAnExplicitEmptyMessage()
    {
        var surface = WidgetSurface();
        var host = UiTestHost.Render(
            HockeyScoreboardWidget.BuildRoot(
                new UiState<SportsScoreboardSnapshot>(Snapshot()),
                new HockeyScoreboardConfiguration
                {
                    ShowLive = false,
                    ShowScheduled = false,
                    ShowFinal = false,
                },
                surface),
            surface);
        host.SetBox(4.1, 1);

        Assert.Contains("Widget.NoStates", host.Describe(), StringComparison.Ordinal);
    }

    [Fact]
    public void Tile_EmptyTeamSelectionShowsAnExplicitEmptyMessage()
    {
        var surface = WidgetSurface();
        var host = UiTestHost.Render(
            HockeyScoreboardWidget.BuildRoot(
                new UiState<SportsScoreboardSnapshot>(Snapshot()),
                new HockeyScoreboardConfiguration
                {
                    TeamScope = HockeyScoreboardConfiguration.TeamScopeSelected,
                    Teams = [],
                },
                surface),
            surface);
        host.SetBox(4.1, 1);

        Assert.Contains("Widget.NoTeams", host.Describe(), StringComparison.Ordinal);
    }

    [Fact]
    public void IndependentConfigurations_FilterTheirOwnRoots()
    {
        var surface = WidgetSurface();
        var snapshot = new UiState<SportsScoreboardSnapshot>(Snapshot());

        var allHost = UiTestHost.Render(
            HockeyScoreboardWidget.BuildRoot(snapshot, new HockeyScoreboardConfiguration(), surface),
            surface);
        var mtlHost = UiTestHost.Render(
            HockeyScoreboardWidget.BuildRoot(
                snapshot,
                new HockeyScoreboardConfiguration
                {
                    TeamScope = HockeyScoreboardConfiguration.TeamScopeSelected,
                    Teams = ["MTL"],
                },
                surface),
            surface);
        allHost.SetBox(4.1, 1);
        mtlHost.SetBox(4.1, 1);

        Assert.NotEmpty(allHost.ByText("Final (OT)"));
        Assert.Empty(mtlHost.ByText("Final (OT)"));
        Assert.NotEmpty(mtlHost.ByText("Live 2nd 10:00"));
    }

    [Fact]
    public void SoccerConfiguration_ParsesCompetitionSeasonAndProviderTeamIds()
    {
        var config = HockeyScoreboardConfiguration.Parse(JsonSerializer.SerializeToElement(new
        {
            sport = "soccer",
            competition = "pl",
            season = 2026,
            teamScope = "selected",
            teams = SoccerTeamsWithDuplicates,
        }));

        Assert.Equal(SportsIds.Soccer, config.SportId);
        Assert.Equal("pl", config.CompetitionId);
        Assert.Equal(2026, config.Season);
        Assert.Equal(["1", "2", "bounded-provider-id"], config.Teams);
    }

    [Fact]
    public void SoccerConfiguration_InvalidCompetitionAndSeasonFallBackSafely()
    {
        var config = HockeyScoreboardConfiguration.Parse(JsonSerializer.SerializeToElement(new
        {
            sport = "soccer",
            competition = "not-a-competition",
            season = 1999,
            teamScope = "selected",
            teams = SoccerSingleTeam,
        }));

        Assert.Equal(SoccerCompetitionCatalog.DefaultCompetitionId, config.CompetitionId);
        Assert.NotNull(config.Season);
        Assert.InRange(config.Season!.Value, 2025, 2027);
    }

    [Fact]
    public void SoccerFields_AreIgnoredForOtherSports()
    {
        var config = HockeyScoreboardConfiguration.Parse(JsonSerializer.SerializeToElement(new
        {
            sport = "nhl",
            competition = "pl",
            season = 2026,
            teamScope = "selected",
            teams = NhlSingleTeam,
        }));

        Assert.Null(config.CompetitionId);
        Assert.Null(config.Season);
        Assert.Equal(["MTL"], config.Teams);
    }

    [Fact]
    public void SoccerInProgress_UsesTheLiveFilterWithoutBeingCountedAsConfirmedLive()
    {
        var snapshot = SoccerSnapshot();
        var liveOnly = new HockeyScoreboardConfiguration
        {
            SportId = SportsIds.Soccer,
            ShowScheduled = false,
            ShowFinal = false,
        };

        var rows = liveOnly.Filter(snapshot);

        Assert.Contains(rows, game => game.GameKey == "soccer-live");
        Assert.Contains(rows, game => game.GameKey == "soccer-in-progress");
        Assert.DoesNotContain(rows, game => game.GameKey == "soccer-final");
        Assert.Equal(1, snapshot.LiveCount);
        Assert.Equal(1, snapshot.InProgressCount);
    }

    [Fact]
    public void SoccerConfiguration_MultipleTeamIdsAndUnknownIdsFilterSafely()
    {
        var config = new HockeyScoreboardConfiguration
        {
            SportId = SportsIds.Soccer,
            CompetitionId = "pl",
            Season = 2026,
            TeamScope = HockeyScoreboardConfiguration.TeamScopeSelected,
            Teams = ["1", "2", "3", "999"],
        };

        var rows = config.Filter(SoccerSnapshot());

        Assert.Contains(rows, game => game.GameKey == "soccer-live");
        Assert.Contains(rows, game => game.GameKey == "soccer-in-progress");
        Assert.DoesNotContain(rows, game => game.GameKey == "soccer-final");
    }

    [Fact]
    public void Tile_SoccerSmallLayoutShowsEssentialState()
    {
        var surface = WidgetSurface();
        var snapshot = SoccerSnapshot();
        var small = snapshot with { Games = [snapshot.Games[1]] };
        var host = UiTestHost.Render(
            HockeyScoreboardWidget.BuildRoot(
                new UiState<SportsScoreboardSnapshot>(small),
                new HockeyScoreboardConfiguration { SportId = SportsIds.Soccer },
                surface),
            surface);
        host.SetBox(1, 1);

        Assert.NotEmpty(host.ByText("SOCCER"));
        Assert.NotEmpty(host.ByText("In progress"));
    }

    [Fact]
    public void Tile_SoccerShowsShortNamesInProgressSituationAndStageFinal()
    {
        var surface = WidgetSurface();
        var state = new UiState<SportsScoreboardSnapshot>(SoccerSnapshot());
        var config = new HockeyScoreboardConfiguration
        {
            SportId = SportsIds.Soccer,
            TeamDisplay = HockeyScoreboardConfiguration.TeamDisplayName,
        };
        var host = UiTestHost.Render(
            HockeyScoreboardWidget.BuildRoot(state, config, surface),
            surface);
        host.SetBox(4.1, 1);

        Assert.NotEmpty(host.ByText("SOCCER"));
        Assert.NotEmpty(host.ByText("FC Arsenal"));
        Assert.NotEmpty(host.ByText("Liverpool"));
        Assert.NotEmpty(host.ByText("In progress"));
        Assert.NotEmpty(host.ByText("HT 0–1"));
        Assert.NotEmpty(host.ByText("(AET)"));
    }

    [Fact]
    public void Tile_SoccerCompactOmitsSituationLineAndUsesShortNames()
    {
        var surface = WidgetSurface();
        var state = new UiState<SportsScoreboardSnapshot>(SoccerSnapshot());
        var config = new HockeyScoreboardConfiguration
        {
            SportId = SportsIds.Soccer,
            DisplayMode = HockeyScoreboardConfiguration.DisplayModeCompact,
        };
        var host = UiTestHost.Render(
            HockeyScoreboardWidget.BuildRoot(state, config, surface),
            surface);
        host.SetBox(4.1, 1);

        Assert.NotEmpty(host.ByText("In progress"));
        Assert.Empty(host.ByText("HT 0–1"));
        Assert.NotEmpty(host.ByText("Arsenal"));
        Assert.NotEmpty(host.ByText("Liverpool"));
    }

    [Fact]
    public void SportsCatalog_SoccerTeamsAreCompetitionScoped()
    {
        Assert.Empty(SportsCatalog.TeamsFor(SportsIds.Soccer));
    }

    [Fact]
    public void ConfigurationUi_OffersSoccerCompetitionSeasonAndScopedTeams()
    {
        var registry = new SportsRegistry([new FakeSoccerProvider()]);
        var root = HockeyScoreboardWidget.BuildConfiguration(
            JsonSerializer.SerializeToElement(new
            {
                sport = "soccer",
                competition = "pl",
                season = 2026,
                teamScope = "selected",
                teams = SoccerSingleTeam,
            }),
            registry);
        var host = UiTestHost.Render(root);
        host.SetBox(8, 14);

        Assert.NotEmpty(host.ByType("number"));
        Assert.NotEmpty(host.ByType("multiselect"));
        Assert.Contains("Soccer", host.Describe(), StringComparison.Ordinal);
        Assert.Contains("2026", host.Describe(), StringComparison.Ordinal);
        Assert.Contains("FC Arsenal", host.Describe(), StringComparison.Ordinal);
    }

    private static SportsScoreboardSnapshot SoccerSnapshot() => new()
    {
        SportId = SportsIds.Soccer,
        Date = new DateOnly(2026, 12, 6),
        Status = SportsDataStatus.Ok,
        CompetitionId = "pl",
        CompetitionName = "Premier League",
        Season = 2026,
        Games =
        [
            new SportGame
            {
                SportId = SportsIds.Soccer,
                GameKey = "soccer-live",
                AwayAbbreviation = "2",
                HomeAbbreviation = "1",
                AwayName = "Liverpool",
                HomeName = "FC Arsenal",
                AwayShortName = "Liverpool",
                HomeShortName = "Arsenal",
                AwayScore = 1,
                HomeScore = 1,
                StatusText = "Live",
                StatusLine = "Live",
                IsLive = true,
                SortRank = 0,
            },
            new SportGame
            {
                SportId = SportsIds.Soccer,
                GameKey = "soccer-in-progress",
                AwayAbbreviation = "4",
                HomeAbbreviation = "3",
                AwayName = "Chelsea",
                HomeName = "Manchester City",
                AwayShortName = "Chelsea",
                HomeShortName = "Man City",
                StatusText = "In progress",
                StatusLine = "In progress · HT 0–1",
                SituationLine = "HT 0–1",
                IsInProgress = true,
                SortRank = 0,
                Soccer = new SoccerMatchDetails
                {
                    CompetitionName = "Premier League",
                    Season = 2026,
                    MatchdayOrGroup = "14. Spieltag",
                    HalfTimeHome = 0,
                    HalfTimeAway = 1,
                    HasHalfTime = true,
                },
            },
            new SportGame
            {
                SportId = SportsIds.Soccer,
                GameKey = "soccer-scheduled",
                AwayAbbreviation = "6",
                HomeAbbreviation = "5",
                AwayName = "Tottenham Hotspur",
                HomeName = "Newcastle United",
                StatusText = "Scheduled",
                StatusLine = "Scheduled · 7:30 PM",
                StartTime = "7:30 PM",
                StartTimeUtc = new DateTimeOffset(2026, 12, 6, 23, 30, 0, TimeSpan.Zero),
                IsScheduled = true,
                SortRank = 1,
            },
            new SportGame
            {
                SportId = SportsIds.Soccer,
                GameKey = "soccer-final",
                AwayAbbreviation = "8",
                HomeAbbreviation = "7",
                AwayName = "Everton",
                HomeName = "Fulham",
                AwayShortName = "Everton",
                HomeShortName = "Fulham",
                AwayScore = 2,
                HomeScore = 3,
                StatusText = "Final",
                StatusLine = "Final (AET)",
                FinalDetail = "AET",
                FinalDetailSuffix = "(AET)",
                IsFinal = true,
                SortRank = 2,
                Soccer = new SoccerMatchDetails
                {
                    CompetitionName = "Premier League",
                    Season = 2026,
                    FullTimeHome = 2,
                    FullTimeAway = 2,
                    ExtraTimeHome = 3,
                    ExtraTimeAway = 2,
                    HasFullTime = true,
                    HasExtraTime = true,
                },
            },
        ],
    };

    private sealed class FakeSoccerProvider : ISoccerScoreboardService
    {
        private readonly UiState<SoccerCatalogSnapshot> _catalog = new(
            new SoccerCatalogSnapshot
            {
                Season = 2026,
                Status = SportsDataStatus.Ok,
                Competitions =
                [
                    Competition("pl", "Premier League", "England"),
                    Competition("bl1", "Bundesliga", "Germany"),
                ],
            });

        private readonly UiState<SportsScoreboardSnapshot> _state = new(
            new SportsScoreboardSnapshot
            {
                SportId = SportsIds.Soccer,
                Date = new DateOnly(2026, 12, 6),
                Status = SportsDataStatus.Ok,
            });

        public string SportId => SportsIds.Soccer;

        public string DisplayName => "Soccer";

        public IReadOnlyList<SportTeam> Teams => [];

        public UiState<SportsScoreboardSnapshot> SportsState => _state;

        public UiState<SoccerCatalogSnapshot> CatalogState => _catalog;

        public IReadOnlyList<SportCompetition> Competitions => _catalog.Value.Competitions;

        public SportCompetition ResolveCompetition(string? competitionId, int? season) =>
            Competitions.FirstOrDefault(competition => string.Equals(
                competition.CompetitionId,
                competitionId,
                StringComparison.OrdinalIgnoreCase))
            ?? Competitions[0];

        public IReadOnlyList<SportTeam> TeamsFor(string competitionId, int? season) =>
            string.Equals(competitionId, "pl", StringComparison.OrdinalIgnoreCase)
                ? PremierLeagueTeams
                : BundesligaTeams;

        public string? TeamsError(string competitionId, int? season) => null;

        public UiState<SportsScoreboardSnapshot> StateFor(string competitionId, int? season) => _state;

        public IDisposable Acquire() => new NoopLease();

        public IDisposable Acquire(string competitionId, int? season) => new NoopLease();

        public void RequestTeams(string competitionId, int? season)
        {
        }

        public Task EnsureCatalogAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task StartAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task StopAsync() => Task.CompletedTask;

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

        private sealed class NoopLease : IDisposable
        {
            public void Dispose()
            {
            }
        }
    }

    private static HockeyScoreboardConfiguration Config(
        bool showScores = true,
        bool showStatus = true,
        bool showPeriodClock = true,
        bool showStartTime = true,
        bool showFinalDetail = true) =>
        new()
        {
            ShowScores = showScores,
            ShowStatus = showStatus,
            ShowPeriodClock = showPeriodClock,
            ShowStartTime = showStartTime,
            ShowFinalDetail = showFinalDetail,
        };

    private static UiSurface WidgetSurface() => new()
    {
        Kind = UiSurfaceKinds.Widget,
        SessionMode = UiSessionModes.Shared,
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
            Game(1, "OTT", "MTL", 2, 1, "Live", "2nd", "10:00", NhlGameState.Live, isLive: true),
            Game(2, "BOS", "NYR", 1, 1, "Intermission", null, null, NhlGameState.Live, isLive: true),
            Game(3, "SEA", "VGK", null, null, "Scheduled", null, null, NhlGameState.Scheduled, isScheduled: true, start: "7:30 PM"),
            Game(4, "CBJ", "CAR", 1, 4, "Final", null, null, NhlGameState.Final, isFinal: true, finalDetail: "OT"),
            Game(5, "TOR", "MTL", 3, 2, "Final", null, null, NhlGameState.Final, isFinal: true, finalDetail: "SO"),
            Game(6, "WSH", "PIT", null, null, "Postponed", null, null, NhlGameState.Postponed),
            Game(7, "MTL", "BOS", 2, 3, "Final", null, null, NhlGameState.Final, isFinal: true),
        ],
    };

    private static SportsScoreboardSnapshot MlbSnapshot() => new()
    {
        SportId = SportsIds.Mlb,
        Date = new DateOnly(2026, 7, 1),
        Status = SportsDataStatus.Ok,
        Games =
        [
            new SportGame
            {
                SportId = SportsIds.Mlb,
                GameKey = "mlb-live",
                AwayAbbreviation = "NYY",
                HomeAbbreviation = "TOR",
                AwayScore = 2,
                HomeScore = 3,
                StatusText = "Live",
                StatusLine = "Live Bottom 5th · 1 out · 2-1 · Runners 1st & 2nd",
                SituationLine = "Bottom 5th · 1 out · 2-1 · Runners 1st & 2nd",
                IsLive = true,
                SortRank = 0,
                Baseball = new BaseballSituation
                {
                    Inning = 5,
                    Half = "Bottom",
                    Outs = 1,
                    Balls = 2,
                    Strikes = 1,
                    FirstBase = true,
                    SecondBase = true,
                },
            },
            new SportGame
            {
                SportId = SportsIds.Mlb,
                GameKey = "mlb-scheduled",
                AwayAbbreviation = "BAL",
                HomeAbbreviation = "BOS",
                StatusText = "Scheduled",
                StatusLine = "Scheduled · 7:30 PM",
                IsScheduled = true,
                SortRank = 1,
            },
            new SportGame
            {
                SportId = SportsIds.Mlb,
                GameKey = "mlb-final",
                AwayAbbreviation = "STL",
                HomeAbbreviation = "CHC",
                AwayScore = 4,
                HomeScore = 5,
                StatusText = "Final",
                StatusLine = "Final/10",
                FinalDetail = "10",
                FinalDetailSuffix = "/10",
                IsFinal = true,
                SortRank = 2,
            },
        ],
    };

    private static SportGame Game(
        long id,
        string away,
        string home,
        int? awayScore,
        int? homeScore,
        string status,
        string? period,
        string? clock,
        NhlGameState state,
        bool isLive = false,
        bool isScheduled = false,
        bool isFinal = false,
        string? start = null,
        string? finalDetail = null) =>
        new()
        {
            SportId = SportsIds.Nhl,
            GameKey = id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            AwayAbbreviation = away,
            HomeAbbreviation = home,
            AwayScore = awayScore,
            HomeScore = homeScore,
            StatusLine = status,
            StatusText = status,
            Period = period,
            Clock = clock,
            StartTime = start,
            FinalDetail = finalDetail,
            IsLive = isLive,
            IsScheduled = isScheduled,
            IsFinal = isFinal,
            SortRank = isLive ? 0 : isScheduled ? 1 : isFinal ? 2 : 3,
        };
}
