using MacroDeck.Sdk.Variables;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// The Phase 3 eager variable catalog. Every entry maps directly to a Phase 2 display field or to an
/// explicit data-status value; no additional variables are declared.
/// </summary>
public static class HockeyVariableCatalog
{
    public const string StateId = "state";
    public const string DataStatusId = "data-status";
    public const string GameStatusId = "status";
    public const string StatusLineId = "status-line";
    public const string MatchupId = "matchup";
    public const string AwayTeamId = "away-team";
    public const string HomeTeamId = "home-team";
    public const string AwayScoreId = "away-score";
    public const string HomeScoreId = "home-score";
    public const string AwayShotsId = "away-shots";
    public const string HomeShotsId = "home-shots";
    public const string PeriodId = "period";
    public const string ClockId = "clock";
    public const string StartTimeId = "start-time";
    public const string ScorelineId = "scoreline";
    public const string ShotsId = "shots";
    public const string IsLiveId = "is-live";
    public const string IsIntermissionId = "is-intermission";
    public const string GameIdId = "game-id";
    public const string DetailId = "detail";

    private static readonly TimeSpan ClockRefresh = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan FastRefresh = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan SlowRefresh = TimeSpan.FromSeconds(60);

    public static IReadOnlyList<VariableDefinition> Definitions { get; } =
    [
        Text("hockey_state", StateId, FastRefresh),
        Text("hockey_data_status", DataStatusId, FastRefresh),
        Text("hockey_status", GameStatusId, FastRefresh),
        Text("hockey_status_line", StatusLineId, FastRefresh),
        Text("hockey_matchup", MatchupId, SlowRefresh),
        Text("hockey_away_team", AwayTeamId, SlowRefresh),
        Text("hockey_home_team", HomeTeamId, SlowRefresh),
        Numeric("hockey_away_score", AwayScoreId, FastRefresh),
        Numeric("hockey_home_score", HomeScoreId, FastRefresh),
        Numeric("hockey_away_shots", AwayShotsId, FastRefresh),
        Numeric("hockey_home_shots", HomeShotsId, FastRefresh),
        Text("hockey_period", PeriodId, FastRefresh),
        Text("hockey_clock", ClockId, ClockRefresh),
        Text("hockey_start_time", StartTimeId, SlowRefresh),
        Text("hockey_scoreline", ScorelineId, FastRefresh),
        Text("hockey_shots", ShotsId, FastRefresh),
        Boolean("hockey_is_live", IsLiveId, FastRefresh),
        Boolean("hockey_is_intermission", IsIntermissionId, FastRefresh),
        Text("hockey_game_id", GameIdId, SlowRefresh),
        Text("hockey_detail", DetailId, FastRefresh),
    ];

    private static VariableDefinition Text(string name, string id, TimeSpan refreshInterval) =>
        VariableDefinition.Eager(name, VariableType.Text, refreshInterval: refreshInterval) with
        {
            Id = id,
        };

    private static VariableDefinition Numeric(string name, string id, TimeSpan refreshInterval) =>
        VariableDefinition.Eager(name, VariableType.Numeric, decimalPlaces: 0, refreshInterval: refreshInterval) with
        {
            Id = id,
        };

    private static VariableDefinition Boolean(string name, string id, TimeSpan refreshInterval) =>
        VariableDefinition.Eager(name, VariableType.Boolean, refreshInterval: refreshInterval) with
        {
            Id = id,
        };
}
