namespace HockeyLiveScores.Runtime;

/// <summary>
/// One NHL club as it appears in the configuration flow. The abbreviation is the official three-letter
/// code the NHL API accepts; the name is the friendly English name shown to the user.
/// </summary>
public sealed record HockeyTeam(string Abbreviation, string Name);

/// <summary>
/// The 32 current NHL clubs. No logos or external images are used: the configuration choice stores the
/// abbreviation and shows the readable name. The order is alphabetical by name so the picker is stable.
/// </summary>
public static class HockeyTeamCatalog
{
    public static IReadOnlyList<HockeyTeam> All { get; } =
    [
        new("ANA", "Anaheim Ducks"),
        new("BOS", "Boston Bruins"),
        new("BUF", "Buffalo Sabres"),
        new("CGY", "Calgary Flames"),
        new("CAR", "Carolina Hurricanes"),
        new("CHI", "Chicago Blackhawks"),
        new("COL", "Colorado Avalanche"),
        new("CBJ", "Columbus Blue Jackets"),
        new("DAL", "Dallas Stars"),
        new("DET", "Detroit Red Wings"),
        new("EDM", "Edmonton Oilers"),
        new("FLA", "Florida Panthers"),
        new("LAK", "Los Angeles Kings"),
        new("MIN", "Minnesota Wild"),
        new("MTL", "Montreal Canadiens"),
        new("NSH", "Nashville Predators"),
        new("NJD", "New Jersey Devils"),
        new("NYI", "New York Islanders"),
        new("NYR", "New York Rangers"),
        new("OTT", "Ottawa Senators"),
        new("PHI", "Philadelphia Flyers"),
        new("PIT", "Pittsburgh Penguins"),
        new("SJS", "San Jose Sharks"),
        new("SEA", "Seattle Kraken"),
        new("STL", "St. Louis Blues"),
        new("TBL", "Tampa Bay Lightning"),
        new("TOR", "Toronto Maple Leafs"),
        new("UTA", "Utah Mammoth"),
        new("VAN", "Vancouver Canucks"),
        new("VGK", "Vegas Golden Knights"),
        new("WSH", "Washington Capitals"),
        new("WPG", "Winnipeg Jets"),
    ];
}
