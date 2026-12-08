using System.Globalization;

namespace HockeyLiveScores.Nhl;

/// <summary>
/// Validation for the two identifiers accepted by the data layer: NHL game ids and team
/// abbreviations. Both are deliberately strict so a bad configured value fails before any network
/// request is made.
/// </summary>
public static class NhlIdentifiers
{
    private static readonly HashSet<string> TeamAbbreviations = new(StringComparer.Ordinal)
    {
        "ANA", "BOS", "BUF", "CGY", "CAR", "CHI", "COL", "CBJ",
        "DAL", "DET", "EDM", "FLA", "LAK", "MIN", "MTL", "NSH",
        "NJD", "NYI", "NYR", "OTT", "PHI", "PIT", "SJS", "SEA",
        "STL", "TBL", "TOR", "UTA", "VAN", "VGK", "WSH", "WPG",
    };

    /// <summary>
    /// NHL game ids are ten digits (for example <c>2026020471</c>).
    /// </summary>
    public static bool IsValidGameId(long gameId) =>
        gameId is >= 1_000_000_000L and <= 9_999_999_999L;

    /// <summary>
    /// Parses a ten-digit game id using the invariant culture.
    /// </summary>
    public static bool TryParseGameId(string? value, out long gameId)
    {
        if (long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out gameId)
            && IsValidGameId(gameId))
        {
            return true;
        }

        gameId = 0;
        return false;
    }

    /// <summary>
    /// Accepts a current NHL team abbreviation case-insensitively and returns it in upper case.
    /// </summary>
    public static bool TryNormalizeTeamAbbreviation(string? teamAbbreviation, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(teamAbbreviation))
        {
            return false;
        }

        var candidate = teamAbbreviation.Trim().ToUpperInvariant();
        if (!TeamAbbreviations.Contains(candidate))
        {
            return false;
        }

        normalized = candidate;
        return true;
    }
}
