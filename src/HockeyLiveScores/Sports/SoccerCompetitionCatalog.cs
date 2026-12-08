namespace HockeyLiveScores.Sports;

/// <summary>
/// A supported competition family. The plugin id is stable across seasons; the OpenLigaDB shortcut
/// can differ between seasons and is resolved from the live catalog (for example "uel" versus
/// "uel2026"). Prefixes and name fragments are only fallbacks when no exact shortcut exists.
/// </summary>
public sealed record SoccerCompetitionDefinition(
    string CompetitionId,
    string CompetitionName,
    string CountryOrRegion,
    IReadOnlyList<string> ShortcutPrefixes,
    IReadOnlyList<string> NameFragments);

/// <summary>
/// The one authoritative list of Soccer competition families the plugin offers. A family is only
/// shown when the live OpenLigaDB catalog contains a matching current-season entry. Competitions that
/// OpenLigaDB does not cover (for example La Liga, Serie A and Ligue 1 at the time of Phase 12) are
/// deliberately absent rather than being shown as empty options.
/// </summary>
public static class SoccerCompetitionCatalog
{
    public const string Provider = "OpenLigaDB";

    /// <summary>The default family used when a Soccer configuration has no valid competition.</summary>
    public const string DefaultCompetitionId = "pl";

    public const int MinimumSeason = 2000;

    /// <summary>
    /// Capabilities verified against OpenLigaDB's season match data. Live matches have no reliable
    /// clock or explicit live flag; the UI therefore calls them "In progress", never "LIVE".
    /// </summary>
    public static IReadOnlyList<string> Capabilities { get; } =
    [
        "schedule",
        "teams",
        "half-time",
        "full-time",
        "extra-time",
        "penalties",
        "goals",
        "in-progress-unconfirmed",
    ];

    public static IReadOnlyList<SoccerCompetitionDefinition> Supported { get; } =
    [
        new("pl", "Premier League", "England", ["pl", "epl"], ["Premier League", "Premierleague"]),
        new("bl1", "Bundesliga", "Germany", ["bl1"], ["1. Fußball-Bundesliga", "1. Fussball-Bundesliga"]),
        new("bl2", "2. Bundesliga", "Germany", ["bl2"], ["2. Fußball-Bundesliga", "2. Fussball-Bundesliga"]),
        new("bl3", "3. Liga", "Germany", ["bl3"], ["3. Liga"]),
        new("dfb", "DFB-Pokal", "Germany", ["dfb"], ["DFB-Pokal", "DFB Pokal"]),
        new("ucl", "UEFA Champions League", "Europe", ["ucl"], ["Champions League"]),
        new("uel", "UEFA Europa League", "Europe", ["uel"], ["Europa League"]),
        new("uecl", "UEFA Conference League", "Europe", ["uecl"], ["Conference League"]),
        new("ere", "Eredivisie", "Netherlands", ["ere"], ["Eredivisie"]),
    ];

    private static readonly Dictionary<string, SoccerCompetitionDefinition> ById =
        Supported.ToDictionary(definition => definition.CompetitionId, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The European season label: the year in which the season started. OpenLigaDB uses this value as
    /// <c>leagueSeason</c>. The July boundary is documented and is only a starting point; the service
    /// falls back to the previous season when the current one has no usable competitions.
    /// </summary>
    public static int CurrentSeason(DateTimeOffset nowUtc, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);
        var local = TimeZoneInfo.ConvertTime(nowUtc, timeZone);
        return local.Month >= 7 ? local.Year : local.Year - 1;
    }

    public static bool TryNormalizeCompetitionId(string? raw, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        if (ById.TryGetValue(raw.Trim(), out var definition))
        {
            normalized = definition.CompetitionId;
            return true;
        }

        return false;
    }

    public static string NormalizeCompetitionId(string? raw) =>
        TryNormalizeCompetitionId(raw, out var normalized)
            ? normalized
            : DefaultCompetitionId;

    public static int NormalizeSeason(int? season, DateTimeOffset nowUtc, TimeZoneInfo timeZone)
    {
        var current = CurrentSeason(nowUtc, timeZone);
        if (season is null || season < MinimumSeason || season > current + 1)
        {
            return current;
        }

        return season.Value;
    }

    /// <summary>
    /// A usable list for the configuration surface before the live catalog has loaded. The provider
    /// replaces these entries with the actual season shortcuts once the catalog is available.
    /// </summary>
    public static IReadOnlyList<SportCompetition> BuildFallback(int season) =>
        Supported.Select(definition => new SportCompetition
        {
            CompetitionId = definition.CompetitionId,
            CompetitionName = definition.CompetitionName,
            CountryOrRegion = definition.CountryOrRegion,
            Provider = Provider,
            ProviderShortcut = definition.ShortcutPrefixes[0],
            Season = season,
            SupportedCapabilities = Capabilities,
        }).ToList();
}
