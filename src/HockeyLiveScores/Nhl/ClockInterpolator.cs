using System.Globalization;

namespace HockeyLiveScores.Nhl;

/// <summary>
/// Pure clock helpers. The API clock is a countdown; interpolation only runs when the caller supplies a
/// UTC observation time and the response says the clock is running.
/// </summary>
public static class ClockInterpolator
{
    public static int? InterpolateSecondsRemaining(
        int? secondsRemaining,
        bool? running,
        DateTimeOffset? observedAtUtc,
        DateTimeOffset nowUtc)
    {
        if (secondsRemaining is null)
        {
            return null;
        }

        var clamped = Math.Max(0, secondsRemaining.Value);
        if (running != true || observedAtUtc is null)
        {
            return clamped;
        }

        var elapsedSeconds = (nowUtc - observedAtUtc.Value).TotalSeconds;
        if (elapsedSeconds <= 0)
        {
            return clamped;
        }

        return Math.Max(0, (int)Math.Floor(clamped - elapsedSeconds));
    }

    public static string FormatClock(int secondsRemaining)
    {
        var clamped = Math.Max(0, secondsRemaining);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{clamped / 60:00}:{clamped % 60:00}");
    }
}
