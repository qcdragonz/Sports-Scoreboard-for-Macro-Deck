namespace HockeyLiveScores.Sports;

/// <summary>
/// The 30 current NBA clubs, using the abbreviations returned by the ESPN scoreboard source. This is
/// the one authoritative NBA team list used by the provider, widget and Sports Center.
/// </summary>
public static class NbaTeamCatalog
{
    public static IReadOnlyList<SportTeam> All { get; } =
    [
        new("ATL", "Atlanta Hawks"),
        new("BKN", "Brooklyn Nets"),
        new("BOS", "Boston Celtics"),
        new("CHA", "Charlotte Hornets"),
        new("CHI", "Chicago Bulls"),
        new("CLE", "Cleveland Cavaliers"),
        new("DAL", "Dallas Mavericks"),
        new("DEN", "Denver Nuggets"),
        new("DET", "Detroit Pistons"),
        new("GS", "Golden State Warriors"),
        new("HOU", "Houston Rockets"),
        new("IND", "Indiana Pacers"),
        new("LAC", "LA Clippers"),
        new("LAL", "Los Angeles Lakers"),
        new("MEM", "Memphis Grizzlies"),
        new("MIA", "Miami Heat"),
        new("MIL", "Milwaukee Bucks"),
        new("MIN", "Minnesota Timberwolves"),
        new("NO", "New Orleans Pelicans"),
        new("NY", "New York Knicks"),
        new("OKC", "Oklahoma City Thunder"),
        new("ORL", "Orlando Magic"),
        new("PHI", "Philadelphia 76ers"),
        new("PHX", "Phoenix Suns"),
        new("POR", "Portland Trail Blazers"),
        new("SAC", "Sacramento Kings"),
        new("SA", "San Antonio Spurs"),
        new("TOR", "Toronto Raptors"),
        new("UTAH", "Utah Jazz"),
        new("WSH", "Washington Wizards"),
    ];

    private static readonly Dictionary<string, SportTeam> ByAbbreviation =
        All.ToDictionary(team => team.Abbreviation, StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, string> ProviderIds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ATL"] = "1", ["BKN"] = "17", ["BOS"] = "2", ["CHA"] = "30", ["CHI"] = "4",
        ["CLE"] = "5", ["DAL"] = "6", ["DEN"] = "7", ["DET"] = "8", ["GS"] = "9",
        ["HOU"] = "10", ["IND"] = "11", ["LAC"] = "12", ["LAL"] = "13", ["MEM"] = "29",
        ["MIA"] = "14", ["MIL"] = "15", ["MIN"] = "16", ["NO"] = "3", ["NY"] = "18",
        ["OKC"] = "25", ["ORL"] = "19", ["PHI"] = "20", ["PHX"] = "21", ["POR"] = "22",
        ["SA"] = "24", ["SAC"] = "23", ["TOR"] = "28", ["UTAH"] = "26", ["WSH"] = "27",
    };

    public static bool TryGetProviderId(string? abbreviation, out string providerId)
    {
        providerId = string.Empty;
        if (string.IsNullOrWhiteSpace(abbreviation))
        {
            return false;
        }

        return TryNormalize(abbreviation, out var normalized)
            && ProviderIds.TryGetValue(normalized, out providerId!);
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
