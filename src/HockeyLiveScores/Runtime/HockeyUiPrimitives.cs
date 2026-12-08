using System.Globalization;
using System.Text;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// Small presentation helpers shared by the scoreboard, Sports Center and Game Center. They are
/// deliberately logo-free: team identity is expressed with the provider abbreviation or the
/// initials of the provider name.
/// </summary>
internal static class HockeyUiPrimitives
{
    /// <summary>The shared team-row grid used by the Game Center header and the Sports Center list.</summary>
    public const int TeamGridColumns = 12;

    /// <summary>
    /// Three badge columns keep the widest real abbreviations (for example <c>UTAH</c>) inside the
    /// badge while still leaving six columns for the team name and the dedicated three-column score.
    /// </summary>
    public const int TeamBadgeColumnSpan = 3;

    public const int TeamNameColumnSpan = 6;

    public const int TeamScoreColumnSpan = 3;

    /// <summary>
    /// Badge width as a fraction of the surface basis. The largest real provider abbreviation is
    /// four uppercase letters; at <c>0.026</c> (header) or <c>0.028</c> (list) text size this leaves
    /// the full label plus horizontal padding inside the chip at every tested viewport.
    /// </summary>
    public const double TeamBadgeWidth = 0.10;

    /// <summary>
    /// Explicit score width for team-schedule rows. Seven characters at the largest team-schedule
    /// score size (for example <c>148–148</c>) fit without ellipsis while the opponent name still
    /// receives the remaining width.
    /// </summary>
    public const double TeamScheduleScoreWidth = 0.22;

    /// <summary>
    /// Height of the horizontal team-filter list. The previous <c>0.14</c> basis left a visible
    /// empty band below the chips; this keeps the chip padding and touch target while removing it.
    /// </summary>
    public const double TeamFilterHorizontalHeight = 0.115;

    /// <summary>
    /// Returns a short, logo-free identity label. A compact provider abbreviation (for example
    /// <c>MTL</c>) is used as-is. Longer values, numeric provider ids and missing abbreviations
    /// fall back to the initials of the team name, so Soccer clubs never show a numeric id badge.
    /// </summary>
    public static string Initials(string? abbreviation, string? name)
    {
        var compact = abbreviation?.Trim();
        if (!string.IsNullOrWhiteSpace(compact)
            && compact.Length <= 4
            && !compact.All(char.IsDigit)
            && !string.Equals(compact, "away", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(compact, "home", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(compact, "team", StringComparison.OrdinalIgnoreCase))
        {
            return compact.ToUpperInvariant();
        }

        var words = (name ?? string.Empty)
            .Split([' ', '-', '.', '/', '&'], StringSplitOptions.RemoveEmptyEntries)
            .Where(word => word.Any(char.IsLetter))
            .Take(3)
            .ToList();

        if (words.Count == 0)
        {
            return "?";
        }

        if (words.Count == 1)
        {
            var single = new string(words[0].Where(char.IsLetter).ToArray());
            return single.Length <= 3
                ? single.ToUpperInvariant()
                : single[..3].ToUpperInvariant();
        }

        var builder = new StringBuilder(words.Count);
        foreach (var word in words)
        {
            builder.Append(char.ToUpper(
                word.First(char.IsLetter),
                CultureInfo.InvariantCulture));
        }

        return builder.ToString();
    }
}
