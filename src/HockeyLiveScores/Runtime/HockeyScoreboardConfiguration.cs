using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using HockeyLiveScores.Sports;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// Per-widget scoreboard configuration. Every property has a safe default so a missing, partial or
/// malformed document still produces a usable widget. The legacy Phase 6/7 <c>team</c> key is migrated
/// by <see cref="Parse"/>.
/// </summary>
public sealed record HockeyScoreboardConfiguration
{
    public const string SportKey = "sport";
    public const string CompetitionKey = "competition";
    public const string SeasonKey = "season";
    public const string TeamScopeKey = "teamScope";
    public const string TeamsKey = "teams";
    public const string LegacyTeamKey = "team";
    public const string ShowLiveKey = "showLive";
    public const string ShowScheduledKey = "showScheduled";
    public const string ShowFinalKey = "showFinal";
    public const string TeamDisplayKey = "teamDisplay";
    public const string ShowScoresKey = "showScores";
    public const string ShowStatusKey = "showStatus";
    public const string ShowPeriodClockKey = "showPeriodClock";
    public const string ShowStartTimeKey = "showStartTime";
    public const string ShowFinalDetailKey = "showFinalDetail";
    public const string DisplayModeKey = "displayMode";
    public const string GameCenterPresetKey = "gameCenterPreset";

    public const string TeamScopeAll = "all";
    public const string TeamScopeSelected = "selected";

    public const string TeamDisplayAbbreviation = "abbreviation";
    public const string TeamDisplayName = "name";

    public const string DisplayModeAuto = "auto";
    public const string DisplayModeCompact = "compact";
    public const string DisplayModeDetailed = "detailed";

    public const string GameCenterPresetAuto = "auto";
    public const string GameCenterPresetCompact = "compact";
    public const string GameCenterPresetComfortable = "comfortable";

    public static readonly HockeyScoreboardConfiguration Default = new();

    [JsonPropertyName(SportKey)]
    public string SportId { get; init; } = SportsIds.Nhl;

    /// <summary>
    /// Soccer competition family id (for example <c>pl</c>). Null for every other sport.
    /// </summary>
    [JsonPropertyName(CompetitionKey)]
    public string? CompetitionId { get; init; }

    /// <summary>
    /// Soccer season label (the year the season started). Null for every other sport.
    /// </summary>
    [JsonPropertyName(SeasonKey)]
    public int? Season { get; init; }

    public string TeamScope { get; init; } = TeamScopeAll;

    public IReadOnlyList<string> Teams { get; init; } = [];

    public bool ShowLive { get; init; } = true;

    public bool ShowScheduled { get; init; } = true;

    public bool ShowFinal { get; init; } = true;

    public string TeamDisplay { get; init; } = TeamDisplayAbbreviation;

    public bool ShowScores { get; init; } = true;

    public bool ShowStatus { get; init; } = true;

    public bool ShowPeriodClock { get; init; } = true;

    public bool ShowStartTime { get; init; } = true;

    public bool ShowFinalDetail { get; init; } = true;

    public string DisplayMode { get; init; } = DisplayModeAuto;

    public string GameCenterPreset { get; init; } = GameCenterPresetAuto;

    [JsonIgnore]
    public bool HasAnyStateFilter => ShowLive || ShowScheduled || ShowFinal;

    [JsonIgnore]
    public bool IsAllTeams => TeamScope == TeamScopeAll;

    public static HockeyScoreboardConfiguration Parse(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object)
        {
            return Default;
        }

        var legacyTeam = ReadString(data, LegacyTeamKey);
        var scope = ReadString(data, TeamScopeKey);
        var sportId = ReadEnum(
            data,
            SportKey,
            [SportsIds.Nhl, SportsIds.Nba, SportsIds.Mlb, SportsIds.Soccer],
            SportsIds.Nhl);

        string? competitionId = null;
        int? season = null;
        if (string.Equals(sportId, SportsIds.Soccer, StringComparison.OrdinalIgnoreCase))
        {
            competitionId = SoccerCompetitionCatalog.NormalizeCompetitionId(
                ReadString(data, CompetitionKey));
            season = SoccerCompetitionCatalog.NormalizeSeason(
                ReadInt(data, SeasonKey),
                DateTimeOffset.UtcNow,
                TimeZoneInfo.Utc);
        }

        string normalizedScope;
        IReadOnlyList<string> teams;

        if (string.Equals(scope, TeamScopeAll, StringComparison.OrdinalIgnoreCase))
        {
            normalizedScope = TeamScopeAll;
            teams = [];
        }
        else if (string.Equals(scope, TeamScopeSelected, StringComparison.OrdinalIgnoreCase))
        {
            normalizedScope = TeamScopeSelected;
            teams = ReadTeams(data, sportId);
        }
        else
        {
            // Missing or unknown new scope: migrate the old single team field.
            if (string.IsNullOrWhiteSpace(legacyTeam)
                || string.Equals(legacyTeam, TeamScopeAll, StringComparison.OrdinalIgnoreCase))
            {
                normalizedScope = TeamScopeAll;
                teams = [];
            }
            else if (TryNormalizeTeam(legacyTeam, sportId, out var legacyNormalized))
            {
                normalizedScope = TeamScopeSelected;
                teams = [legacyNormalized];
            }
            else
            {
                normalizedScope = TeamScopeAll;
                teams = [];
            }
        }

        if (normalizedScope == TeamScopeAll)
        {
            teams = [];
        }

        return new HockeyScoreboardConfiguration
        {
            SportId = sportId,
            CompetitionId = competitionId,
            Season = season,
            TeamScope = normalizedScope,
            Teams = teams,
            ShowLive = ReadBoolean(data, ShowLiveKey, defaultValue: true),
            ShowScheduled = ReadBoolean(data, ShowScheduledKey, defaultValue: true),
            ShowFinal = ReadBoolean(data, ShowFinalKey, defaultValue: true),
            TeamDisplay = ReadEnum(
                data,
                TeamDisplayKey,
                [TeamDisplayAbbreviation, TeamDisplayName],
                TeamDisplayAbbreviation),
            ShowScores = ReadBoolean(data, ShowScoresKey, defaultValue: true),
            ShowStatus = ReadBoolean(data, ShowStatusKey, defaultValue: true),
            ShowPeriodClock = ReadBoolean(data, ShowPeriodClockKey, defaultValue: true),
            ShowStartTime = ReadBoolean(data, ShowStartTimeKey, defaultValue: true),
            ShowFinalDetail = ReadBoolean(data, ShowFinalDetailKey, defaultValue: true),
            DisplayMode = ReadEnum(
                data,
                DisplayModeKey,
                [DisplayModeAuto, DisplayModeCompact, DisplayModeDetailed],
                DisplayModeAuto),
            GameCenterPreset = ReadEnum(
                data,
                GameCenterPresetKey,
                [GameCenterPresetAuto, GameCenterPresetCompact, GameCenterPresetComfortable],
                GameCenterPresetAuto),
        };
    }

    /// <summary>
    /// Applies the widget's team and game-state filters to cached rows. A game is returned once even
    /// when both selected teams play each other. When no state category is enabled, no games are
    /// returned; the UI shows an explicit empty state.
    /// </summary>
    public IReadOnlyList<HockeyScoreboardGame> Filter(HockeyScoreboardSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        IEnumerable<HockeyScoreboardGame> games = snapshot.Games;

        if (!IsAllTeams)
        {
            if (Teams.Count == 0)
            {
                return [];
            }

            var selected = new HashSet<string>(Teams, StringComparer.Ordinal);
            games = games.Where(game =>
                selected.Contains(game.AwayAbbreviation)
                || selected.Contains(game.HomeAbbreviation));
        }

        if (!HasAnyStateFilter)
        {
            return [];
        }

        return games
            .Where(MatchesState)
            .ToList();
    }

    /// <summary>
    /// Applies the same filters to the sport-neutral snapshot used by the multi-sport widget.
    /// </summary>
    public IReadOnlyList<SportGame> Filter(SportsScoreboardSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        IEnumerable<SportGame> games = snapshot.Games;
        if (!IsAllTeams)
        {
            if (Teams.Count == 0)
            {
                return [];
            }

            var selected = new HashSet<string>(Teams, StringComparer.Ordinal);
            games = games.Where(game =>
                selected.Contains(game.AwayAbbreviation)
                || selected.Contains(game.HomeAbbreviation));
        }

        if (!HasAnyStateFilter)
        {
            return [];
        }

        return games.Where(MatchesState).ToList();
    }

    private bool MatchesState(SportGame game)
    {
        if (game.IsLive || game.IsInProgress)
        {
            return ShowLive;
        }

        if (game.IsScheduled)
        {
            return ShowScheduled;
        }

        if (game.IsFinal)
        {
            return ShowFinal;
        }

        return ShowLive && ShowScheduled && ShowFinal;
    }

    private bool MatchesState(HockeyScoreboardGame game)
    {
        if (game.IsLive)
        {
            return ShowLive;
        }

        if (game.IsScheduled)
        {
            return ShowScheduled;
        }

        if (game.IsFinal)
        {
            return ShowFinal;
        }

        // Postponed, canceled, suspended and unknown rows are not one of the three requested
        // categories. Show them only in the unfiltered default, never in a narrowed state view.
        return ShowLive && ShowScheduled && ShowFinal;
    }

    private static List<string> ReadTeams(JsonElement data, string sportId)
    {
        if (!data.TryGetProperty(TeamsKey, out var value) || value.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var teams = new List<string>();
        foreach (var item in value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            var raw = item.GetString();
            if (TryNormalizeTeam(raw, sportId, out var normalized)
                && !teams.Contains(normalized, StringComparer.Ordinal))
            {
                teams.Add(normalized);
            }
        }

        return teams;
    }

    private static bool TryNormalizeTeam(string? raw, string sportId, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var trimmed = raw.Trim();
        if (string.Equals(sportId, SportsIds.Soccer, StringComparison.OrdinalIgnoreCase))
        {
            // Soccer team ids are competition-scoped provider ids resolved by the provider. The
            // runtime catalog is authoritative; accept a bounded non-empty id here and let the
            // provider safely ignore ids that do not occur in the selected competition.
            if (trimmed.Length > 64)
            {
                return false;
            }

            normalized = trimmed;
            return true;
        }

        var catalog = SportsCatalog.TeamsFor(sportId);
        var team = catalog.FirstOrDefault(candidate =>
            string.Equals(candidate.Abbreviation, trimmed, StringComparison.OrdinalIgnoreCase));
        if (team is null)
        {
            return false;
        }

        normalized = team.Abbreviation;
        return true;
    }

    private static string? ReadString(JsonElement data, string key) =>
        data.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static bool ReadBoolean(JsonElement data, string key, bool defaultValue) =>
        data.TryGetProperty(key, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : defaultValue;

    private static int? ReadInt(JsonElement data, string key)
    {
        if (!data.TryGetProperty(key, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number)
        {
            if (value.TryGetInt32(out var number))
            {
                return number;
            }

            if (value.TryGetDouble(out var real)
                && real >= int.MinValue
                && real <= int.MaxValue)
            {
                return (int)Math.Round(real, MidpointRounding.AwayFromZero);
            }
        }

        if (value.ValueKind == JsonValueKind.String
            && int.TryParse(
                value.GetString(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var parsed))
        {
            return parsed;
        }

        return null;
    }

    private static string ReadEnum(
        JsonElement data,
        string key,
        IReadOnlyList<string> allowed,
        string defaultValue)
    {
        var value = ReadString(data, key);
        return allowed.FirstOrDefault(candidate =>
            string.Equals(candidate, value, StringComparison.OrdinalIgnoreCase)) ?? defaultValue;
    }

    public const string DefaultData =
        """{"sport":"nhl","teamScope":"all","teams":[],"showLive":true,"showScheduled":true,"showFinal":true,"teamDisplay":"abbreviation","showScores":true,"showStatus":true,"showPeriodClock":true,"showStartTime":true,"showFinalDetail":true,"displayMode":"auto","gameCenterPreset":"auto"}""";

    public const string DataSchema =
        """
        {
          "type": "object",
          "properties": {
            "team": { "type": "string" },
            "sport": { "type": "string", "enum": ["mlb","nba","nhl","soccer"] },
            "competition": { "type": "string" },
            "season": { "type": "integer" },
            "teamScope": { "type": "string", "enum": ["all", "selected"] },
            "teams": {
              "type": "array",
              "items": {
                "type": "string"
              }
            },
            "showLive": { "type": "boolean" },
            "showScheduled": { "type": "boolean" },
            "showFinal": { "type": "boolean" },
            "teamDisplay": { "type": "string", "enum": ["abbreviation", "name"] },
            "showScores": { "type": "boolean" },
            "showStatus": { "type": "boolean" },
            "showPeriodClock": { "type": "boolean" },
            "showStartTime": { "type": "boolean" },
            "showFinalDetail": { "type": "boolean" },
            "displayMode": { "type": "string", "enum": ["auto", "compact", "detailed"] },
            "gameCenterPreset": { "type": "string", "enum": ["auto", "compact", "comfortable"] }
          }
        }
        """;
}
