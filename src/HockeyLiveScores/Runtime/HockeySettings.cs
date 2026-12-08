using System.Globalization;
using MacroDeck.Localization;
using MacroDeck.Sdk.ConfigFlow;
using HockeyLiveScores.Nhl;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// How the featured game is chosen.
/// </summary>
public enum HockeySelectionMode
{
    FavoriteTeam = 0,
    PinnedGame,
}

/// <summary>
/// Raw settings as stored by the Macro Deck configuration entry. A null value, an unsupported mode, an
/// invalid team abbreviation or an invalid game id is treated as unconfigured and never reaches the NHL.
/// </summary>
public sealed record HockeySettings
{
    public HockeySelectionMode Mode { get; init; }

    public string? FavoriteTeamAbbreviation { get; init; }

    public long? PinnedGameId { get; init; }

    public bool TryNormalize(out HockeyNormalizedSettings settings)
    {
        switch (Mode)
        {
            case HockeySelectionMode.FavoriteTeam:
                if (NhlIdentifiers.TryNormalizeTeamAbbreviation(FavoriteTeamAbbreviation, out var team))
                {
                    settings = new HockeyNormalizedSettings(Mode, team, null);
                    return true;
                }

                break;

            case HockeySelectionMode.PinnedGame:
                if (PinnedGameId is { } gameId && NhlIdentifiers.IsValidGameId(gameId))
                {
                    settings = new HockeyNormalizedSettings(Mode, null, gameId);
                    return true;
                }

                break;
        }

        settings = null!;
        return false;
    }
}

/// <summary>
/// Validated settings. The fingerprint is what persistence compares to decide whether stored final
/// observations still belong to the current configuration.
/// </summary>
public sealed record HockeyNormalizedSettings(
    HockeySelectionMode Mode,
    string? FavoriteTeam,
    long? PinnedGameId)
{
    public string Fingerprint => Mode == HockeySelectionMode.FavoriteTeam
        ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"favorite:{FavoriteTeam}")
        : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"pinned:{PinnedGameId}");
}

/// <summary>
/// The field names and enum-like values stored in the single configuration entry. Keeping them in one
/// place is what lets the flow, the reader and the tests agree without duplicating string literals.
/// </summary>
public static class HockeyConfigKeys
{
    public const string Version = "config_version";
    public const string Mode = "mode";
    public const string Team = "team";
    public const string GameId = "game_id";

    public const string CurrentVersion = "1";
    public const string FavoriteTeamMode = "favorite-team";
    public const string PinnedGameMode = "pinned-game";
}

/// <summary>
/// Why a stored configuration could not be used. <see cref="None"/> is success and
/// <see cref="NoEntry"/> is the ordinary "not configured yet" state.
/// </summary>
public enum HockeyConfigurationProblem
{
    None = 0,
    NoEntry,
    MissingVersion,
    UnsupportedVersion,
    MissingMode,
    UnknownMode,
    MissingFavoriteTeam,
    InvalidFavoriteTeam,
    MissingGameId,
    InvalidGameId,
    Corrupt,
}

/// <summary>
/// The outcome of reading the configuration entry. Settings are only present when the entry is valid;
/// every other outcome deliberately produces <c>unconfigured</c> rather than a guessed team or game.
/// </summary>
public sealed record HockeySettingsLoadResult(
    HockeySettings? Settings,
    HockeyConfigurationProblem Problem)
{
    public static HockeySettingsLoadResult Unconfigured { get; } =
        new(null, HockeyConfigurationProblem.NoEntry);

    public bool IsConfigured => Settings is not null;
}

/// <summary>
/// Parses the raw stored values. This is deliberately separate from the host API so the same rules are
/// used by runtime reads and config-flow validation, and so corrupt or future-version entries can never
/// fall through to a default team.
/// </summary>
public static class HockeySettingsParser
{
    public static HockeySettingsLoadResult Parse(
        string? version,
        string? mode,
        string? teamAbbreviation,
        string? gameId)
    {
        if (string.IsNullOrWhiteSpace(version))
        {
            return new HockeySettingsLoadResult(null, HockeyConfigurationProblem.MissingVersion);
        }

        if (!string.Equals(version.Trim(), HockeyConfigKeys.CurrentVersion, StringComparison.Ordinal))
        {
            return new HockeySettingsLoadResult(null, HockeyConfigurationProblem.UnsupportedVersion);
        }

        if (string.IsNullOrWhiteSpace(mode))
        {
            return new HockeySettingsLoadResult(null, HockeyConfigurationProblem.MissingMode);
        }

        var normalizedMode = mode.Trim();
        if (string.Equals(normalizedMode, HockeyConfigKeys.FavoriteTeamMode, StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(teamAbbreviation))
            {
                return new HockeySettingsLoadResult(
                    null,
                    HockeyConfigurationProblem.MissingFavoriteTeam);
            }

            if (!NhlIdentifiers.TryNormalizeTeamAbbreviation(teamAbbreviation, out var team))
            {
                return new HockeySettingsLoadResult(
                    null,
                    HockeyConfigurationProblem.InvalidFavoriteTeam);
            }

            return new HockeySettingsLoadResult(
                new HockeySettings
                {
                    Mode = HockeySelectionMode.FavoriteTeam,
                    FavoriteTeamAbbreviation = team,
                },
                HockeyConfigurationProblem.None);
        }

        if (string.Equals(normalizedMode, HockeyConfigKeys.PinnedGameMode, StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(gameId))
            {
                return new HockeySettingsLoadResult(null, HockeyConfigurationProblem.MissingGameId);
            }

            if (!NhlIdentifiers.TryParseGameId(gameId.Trim(), out var parsedGameId))
            {
                return new HockeySettingsLoadResult(null, HockeyConfigurationProblem.InvalidGameId);
            }

            return new HockeySettingsLoadResult(
                new HockeySettings
                {
                    Mode = HockeySelectionMode.PinnedGame,
                    PinnedGameId = parsedGameId,
                },
                HockeyConfigurationProblem.None);
        }

        return new HockeySettingsLoadResult(null, HockeyConfigurationProblem.UnknownMode);
    }
}

/// <summary>
/// Reads the single optional configuration entry from the host. Any failure while reading is treated as
/// corrupt and produces <c>unconfigured</c>; it never becomes a different team or game.
/// </summary>
public interface IHockeySettingsSource
{
    Task<HockeySettingsLoadResult> LoadAsync(
        IIntegrationConfig config,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// The production source: reads the one optional config entry saved by <see cref="HockeyConfigFlow"/>.
/// </summary>
public sealed class MacroDeckHockeySettingsSource : IHockeySettingsSource
{
    public async Task<HockeySettingsLoadResult> LoadAsync(
        IIntegrationConfig config,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(config);

        try
        {
            var entries = await config.GetEntriesAsync(cancellationToken).ConfigureAwait(false);
            if (entries.Count == 0)
            {
                return HockeySettingsLoadResult.Unconfigured;
            }

            var entry = entries[0];

            var version = await config
                .GetStringAsync(entry.Id, HockeyConfigKeys.Version, cancellationToken)
                .ConfigureAwait(false);
            var mode = await config
                .GetStringAsync(entry.Id, HockeyConfigKeys.Mode, cancellationToken)
                .ConfigureAwait(false);
            var team = await config
                .GetStringAsync(entry.Id, HockeyConfigKeys.Team, cancellationToken)
                .ConfigureAwait(false);
            var gameId = await config
                .GetStringAsync(entry.Id, HockeyConfigKeys.GameId, cancellationToken)
                .ConfigureAwait(false);

            return HockeySettingsParser.Parse(version, mode, team, gameId);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return new HockeySettingsLoadResult(null, HockeyConfigurationProblem.Corrupt);
        }
    }
}

/// <summary>
/// A source that always reports "not configured". Kept for tests and for any build that deliberately
/// disables configuration.
/// </summary>
public sealed class UnconfiguredHockeySettingsSource : IHockeySettingsSource
{
    public Task<HockeySettingsLoadResult> LoadAsync(
        IIntegrationConfig config,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(HockeySettingsLoadResult.Unconfigured);
}

/// <summary>
/// Localized user-facing explanations for the configuration problems. The same resources are used by
/// the flow's validation errors and by runtime logging, so the wording cannot drift.
/// </summary>
public static class HockeyConfigurationMessages
{
    public static LocalizedText Describe(HockeyConfigurationProblem problem) => problem switch
    {
        HockeyConfigurationProblem.NoEntry => Strings.Config.Errors.NoConfiguration(),
        HockeyConfigurationProblem.MissingVersion
            or HockeyConfigurationProblem.UnsupportedVersion => Strings.Config.Errors.UnsupportedVersion(),
        HockeyConfigurationProblem.MissingMode => Strings.Config.Errors.MissingMode(),
        HockeyConfigurationProblem.UnknownMode => Strings.Config.Errors.UnknownMode(),
        HockeyConfigurationProblem.MissingFavoriteTeam => Strings.Config.Errors.MissingTeam(),
        HockeyConfigurationProblem.InvalidFavoriteTeam => Strings.Config.Errors.InvalidTeam(),
        HockeyConfigurationProblem.MissingGameId => Strings.Config.Errors.MissingGameId(),
        HockeyConfigurationProblem.InvalidGameId => Strings.Config.Errors.InvalidGameId(),
        HockeyConfigurationProblem.Corrupt => Strings.Config.Errors.Corrupt(),
        _ => Strings.Config.Errors.NoConfiguration(),
    };

    /// <summary>
    /// Resolves the localized template for logging or diagnostics. The host may report a regional
    /// culture such as <c>en-CA</c> while the v1 catalog only ships <c>en</c>, so resolution falls back
    /// to the catalog's default culture instead of printing the resource key.
    /// </summary>
    public static string Resolve(HockeyConfigurationProblem problem, CultureInfo? culture)
    {
        var text = Describe(problem);
        if (text.Localized is { } localized)
        {
            var cultureName = (culture ?? CultureInfo.InvariantCulture).Name;
            if (Strings.LocalizationCatalog.TryGetTemplate(
                    cultureName,
                    localized.Key.Name,
                    out var template))
            {
                return template;
            }

            if (Strings.LocalizationCatalog.TryGetTemplate(
                    Strings.LocalizationCatalog.DefaultCulture,
                    localized.Key.Name,
                    out template))
            {
                return template;
            }
        }

        return text.ToString();
    }
}
