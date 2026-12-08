using System.Text.Json;
using HockeyLiveScores.Nhl;
using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.ConfigFlow;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// The single-step setup flow for Sports Scoreboard. It offers a favourite-team choice containing all
/// 32 NHL clubs or a specific-game field for a ten-digit NHL game id. The flow validates locally and
/// never performs a network request; connectivity is not required to save settings.
/// </summary>
public sealed class HockeyConfigFlow : IConfigFlow
{
    public const string SelectionStepId = "selection";

    private static readonly IReadOnlyList<ActionParameterOption> TeamOptions = HockeyTeamCatalog.All
        .Select(team => new ActionParameterOption
        {
            Value = team.Abbreviation,
            Label = team.Name,
        })
        .ToList();

    public Task<ConfigFlowResult> StartAsync(
        IConfigFlowContext context,
        CancellationToken cancellationToken)
    {
        _ = context;
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(ConfigFlowResult.Step(SelectionStep()));
    }

    public Task<ConfigFlowResult> SubmitAsync(
        string stepId,
        IReadOnlyDictionary<string, object?> input,
        IConfigFlowContext context,
        CancellationToken cancellationToken)
    {
        _ = context;
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(input);

        if (!string.Equals(stepId, SelectionStepId, StringComparison.Ordinal))
        {
            return Task.FromResult(ConfigFlowResult.Error(
                SelectionStep(),
                Strings.Config.Errors.UnknownStep()));
        }

        var mode = GetString(input, HockeyConfigKeys.Mode)?.Trim();
        if (string.IsNullOrEmpty(mode))
        {
            return Task.FromResult(FieldError(
                HockeyConfigKeys.Mode,
                Strings.Config.Errors.MissingMode()));
        }

        if (string.Equals(mode, HockeyConfigKeys.FavoriteTeamMode, StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(SubmitFavoriteTeam(input));
        }

        if (string.Equals(mode, HockeyConfigKeys.PinnedGameMode, StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(SubmitPinnedGame(input));
        }

        return Task.FromResult(FieldError(
            HockeyConfigKeys.Mode,
            Strings.Config.Errors.UnknownMode()));
    }

    private static ConfigFlowResult SubmitFavoriteTeam(IReadOnlyDictionary<string, object?> input)
    {
        var team = GetString(input, HockeyConfigKeys.Team)?.Trim();
        if (string.IsNullOrEmpty(team))
        {
            return FieldError(HockeyConfigKeys.Team, Strings.Config.Errors.MissingTeam());
        }

        if (!NhlIdentifiers.TryNormalizeTeamAbbreviation(team, out var normalizedTeam))
        {
            return FieldError(HockeyConfigKeys.Team, Strings.Config.Errors.InvalidTeam());
        }

        return ConfigFlowResult.Complete(
            HockeyConfigText.Resolve(Strings.Config.EntryTitle()),
            new Dictionary<string, ConfigFlowValue>
            {
                [HockeyConfigKeys.Version] = ConfigFlowValue.Plain(HockeyConfigKeys.CurrentVersion),
                [HockeyConfigKeys.Mode] = ConfigFlowValue.Plain(HockeyConfigKeys.FavoriteTeamMode),
                [HockeyConfigKeys.Team] = ConfigFlowValue.Plain(normalizedTeam),
                // Clear the other mode's value so a later edit cannot inherit an obsolete game id.
                [HockeyConfigKeys.GameId] = ConfigFlowValue.Plain(string.Empty),
            });
    }

    private static ConfigFlowResult SubmitPinnedGame(IReadOnlyDictionary<string, object?> input)
    {
        var gameId = GetString(input, HockeyConfigKeys.GameId)?.Trim();
        if (string.IsNullOrEmpty(gameId))
        {
            return FieldError(HockeyConfigKeys.GameId, Strings.Config.Errors.MissingGameId());
        }

        if (!NhlIdentifiers.TryParseGameId(gameId, out var normalizedGameId))
        {
            return FieldError(HockeyConfigKeys.GameId, Strings.Config.Errors.InvalidGameId());
        }

        return ConfigFlowResult.Complete(
            HockeyConfigText.Resolve(Strings.Config.EntryTitle()),
            new Dictionary<string, ConfigFlowValue>
            {
                [HockeyConfigKeys.Version] = ConfigFlowValue.Plain(HockeyConfigKeys.CurrentVersion),
                [HockeyConfigKeys.Mode] = ConfigFlowValue.Plain(HockeyConfigKeys.PinnedGameMode),
                // Clear the other mode's value so a later edit cannot inherit an obsolete team.
                [HockeyConfigKeys.Team] = ConfigFlowValue.Plain(string.Empty),
                [HockeyConfigKeys.GameId] = ConfigFlowValue.Plain(
                    normalizedGameId.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            });
    }

    private static ConfigFlowResult FieldError(string fieldName, LocalizedText message) =>
        ConfigFlowResult.Error(
            SelectionStep(),
            message,
            new Dictionary<string, LocalizedText>
            {
                [fieldName] = message,
            });

    private static ConfigFlowStep SelectionStep() => new()
    {
        StepId = SelectionStepId,
        Title = Strings.Config.StepTitle(),
        Description = Strings.Config.StepDescription(),
        Instructions =
        [
            new ConfigFlowInstruction
            {
                Text = Strings.Config.GameIdInstruction(),
            },
        ],
        Fields =
        [
            ActionParameter.Choice(
                HockeyConfigKeys.Mode,
                options:
                [
                    new ActionParameterOption
                    {
                        Value = HockeyConfigKeys.FavoriteTeamMode,
                        Label = Strings.Config.ModeFavoriteTeam(),
                    },
                    new ActionParameterOption
                    {
                        Value = HockeyConfigKeys.PinnedGameMode,
                        Label = Strings.Config.ModePinnedGame(),
                    },
                ],
                label: Strings.Config.ModeLabel(),
                description: Strings.Config.ModeDescription(),
                defaultValue: HockeyConfigKeys.FavoriteTeamMode,
                required: true),
            ActionParameter.Choice(
                    HockeyConfigKeys.Team,
                    options: TeamOptions,
                    label: Strings.Config.TeamLabel(),
                    description: Strings.Config.TeamDescription(),
                    required: true)
                .OnlyWhen(HockeyConfigKeys.Mode, HockeyConfigKeys.FavoriteTeamMode),
            ActionParameter.Text(
                    HockeyConfigKeys.GameId,
                    label: Strings.Config.GameIdLabel(),
                    description: Strings.Config.GameIdDescription(),
                    placeholder: Strings.Config.GameIdPlaceholder(),
                    required: true,
                    validationRegex: @"^\d{10}$",
                    maxLength: 10)
                .OnlyWhen(HockeyConfigKeys.Mode, HockeyConfigKeys.PinnedGameMode),
        ],
    };

    private static string? GetString(IReadOnlyDictionary<string, object?> input, string key)
    {
        if (!input.TryGetValue(key, out var value) || value is null)
        {
            return null;
        }

        return value switch
        {
            string text => text,
            JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
            JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined } => null,
            JsonElement element => element.ToString(),
            _ => value.ToString(),
        };
    }
}

/// <summary>
/// Resolves a generated <see cref="LocalizedString"/> to the plain string a config-flow entry title
/// needs. Macro Deck passes localized text for fields and errors, but the stored title is a string.
/// </summary>
internal static class HockeyConfigText
{
    public static string Resolve(LocalizedString text)
    {
        var catalog = Strings.LocalizationCatalog;
        return catalog.TryGetTemplate(catalog.DefaultCulture, text.Key.Name, out var value)
            ? value
            : text.Key.Name;
    }
}
