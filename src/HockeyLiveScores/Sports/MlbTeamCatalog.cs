namespace HockeyLiveScores.Sports;

/// <summary>
/// The 30 current MLB clubs using the abbreviations returned by MLB Stats API. This is the one
/// authoritative catalog used by the provider, widget and Sports Center.
/// </summary>
public static class MlbTeamCatalog
{
    public static IReadOnlyList<SportTeam> All { get; } =
    [
        new("ARI", "Arizona Diamondbacks"),
        new("ATH", "Athletics"),
        new("ATL", "Atlanta Braves"),
        new("BAL", "Baltimore Orioles"),
        new("BOS", "Boston Red Sox"),
        new("CHC", "Chicago Cubs"),
        new("CWS", "Chicago White Sox"),
        new("CIN", "Cincinnati Reds"),
        new("CLE", "Cleveland Guardians"),
        new("COL", "Colorado Rockies"),
        new("DET", "Detroit Tigers"),
        new("HOU", "Houston Astros"),
        new("KC", "Kansas City Royals"),
        new("LAA", "Los Angeles Angels"),
        new("LAD", "Los Angeles Dodgers"),
        new("MIA", "Miami Marlins"),
        new("MIL", "Milwaukee Brewers"),
        new("MIN", "Minnesota Twins"),
        new("NYM", "New York Mets"),
        new("NYY", "New York Yankees"),
        new("PHI", "Philadelphia Phillies"),
        new("PIT", "Pittsburgh Pirates"),
        new("SD", "San Diego Padres"),
        new("SF", "San Francisco Giants"),
        new("SEA", "Seattle Mariners"),
        new("STL", "St. Louis Cardinals"),
        new("TB", "Tampa Bay Rays"),
        new("TEX", "Texas Rangers"),
        new("TOR", "Toronto Blue Jays"),
        new("WSH", "Washington Nationals"),
    ];

    private static readonly Dictionary<string, SportTeam> ByAbbreviation =
        All.ToDictionary(team => team.Abbreviation, StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, int> ProviderIds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ARI"] = 109, ["ATH"] = 133, ["ATL"] = 144, ["BAL"] = 110, ["BOS"] = 111,
        ["CHC"] = 112, ["CWS"] = 145, ["CIN"] = 113, ["CLE"] = 114, ["COL"] = 115,
        ["DET"] = 116, ["HOU"] = 117, ["KC"] = 118, ["LAA"] = 108, ["LAD"] = 119,
        ["MIA"] = 146, ["MIL"] = 158, ["MIN"] = 142, ["NYM"] = 121, ["NYY"] = 147,
        ["PHI"] = 143, ["PIT"] = 134, ["SD"] = 135, ["SF"] = 137, ["SEA"] = 136,
        ["STL"] = 138, ["TB"] = 139, ["TEX"] = 140, ["TOR"] = 141, ["WSH"] = 120,
    };

    public static bool TryGetProviderId(string? abbreviation, out int providerId)
    {
        providerId = 0;
        if (string.IsNullOrWhiteSpace(abbreviation))
        {
            return false;
        }

        return TryNormalize(abbreviation, out var normalized)
            && ProviderIds.TryGetValue(normalized, out providerId);
    }

    public static bool TryNormalize(string? abbreviation, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(abbreviation))
        {
            return false;
        }

        if (ByAbbreviation.TryGetValue(abbreviation.Trim(), out var team))
        {
            normalized = team.Abbreviation;
            return true;
        }

        return false;
    }
}
