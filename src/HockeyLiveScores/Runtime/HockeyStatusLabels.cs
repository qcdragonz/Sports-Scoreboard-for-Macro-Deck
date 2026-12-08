using System.Globalization;
using HockeyLiveScores.Nhl.Models;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// NHL intermission display labels. The label uses only the provider's period descriptor and the
/// provider's <c>inIntermission</c> flag. When the period is missing or inconsistent the honest generic
/// <c>Intermission</c> label is retained.
/// </summary>
internal static class HockeyStatusLabels
{
    /// <summary>
    /// Recognises both the legacy generic label and the numbered labels. The semantic category is
    /// still an intermission; the number is display detail.
    /// </summary>
    public static bool IsIntermission(string? status) =>
        !string.IsNullOrWhiteSpace(status)
        && (string.Equals(status, "Intermission", StringComparison.Ordinal)
            || status.EndsWith(" Intermission", StringComparison.Ordinal));

    /// <summary>
    /// Builds the numbered intermission from the provider's authoritative period. A regulation period
    /// 1-3 becomes "1st/2nd/3rd Intermission". An overtime period 4+ becomes "OT Intermission" or
    /// "2nd OT Intermission" and so on. A missing, unknown or shootout period stays generic.
    /// </summary>
    public static string Intermission(NhlPeriodDescriptor? descriptor)
    {
        if (descriptor is null)
        {
            return "Intermission";
        }

        var periodType = descriptor.PeriodType?.Trim().ToUpperInvariant();

        if (string.Equals(periodType, "OT", StringComparison.Ordinal)
            && descriptor.Number is { } overtimePeriod
            && overtimePeriod >= 4)
        {
            var overtime = overtimePeriod - 3;
            return overtime == 1
                ? "OT Intermission"
                : $"{Ordinal(overtime)} OT Intermission";
        }

        if (descriptor.Number is >= 1 and <= 3
            && (string.IsNullOrEmpty(periodType)
                || string.Equals(periodType, "REG", StringComparison.Ordinal)))
        {
            return $"{Ordinal(descriptor.Number.Value)} Intermission";
        }

        return "Intermission";
    }

    private static string Ordinal(int value)
    {
        var suffix = (value % 100) is 11 or 12 or 13
            ? "th"
            : (value % 10) switch
            {
                1 => "st",
                2 => "nd",
                3 => "rd",
                _ => "th",
            };
        return string.Create(CultureInfo.InvariantCulture, $"{value}{suffix}");
    }
}
