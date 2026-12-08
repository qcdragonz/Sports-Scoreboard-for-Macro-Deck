using System.Text.Json;
using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Ui;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// The action behind a Sports Scoreboard tile's default short press. It reads the originating
/// widget's stored team, then opens the native Sports Center dialog on the client that pressed the
/// tile. It never writes widget configuration.
/// </summary>
public sealed class SportsCenterAction : IActionDefinition
{
    public const string ActionId = "open-sports-center";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HockeyScoreboardWidget _scoreboardWidget;

    public SportsCenterAction(HockeyScoreboardWidget scoreboardWidget)
    {
        _scoreboardWidget = scoreboardWidget ?? throw new ArgumentNullException(nameof(scoreboardWidget));
    }

    public string Id => ActionId;

    public LocalizedText Name => Strings.SportsCenter.ActionName();

    public LocalizedText Description => Strings.SportsCenter.ActionDescription();

    public IReadOnlyList<ActionParameter> Parameters => [];

    public IActionExecutor CreateExecutor() => new Executor(_scoreboardWidget);

    private sealed class Executor : IActionExecutor
    {
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HockeyScoreboardWidget _scoreboardWidget;

        public Executor(HockeyScoreboardWidget scoreboardWidget)
        {
            _scoreboardWidget = scoreboardWidget;
        }

        public async Task<ActionResult> ExecuteAsync(ActionExecutionContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            // A backend or automation run has no client to show a dialog on. That is not a failure.
            if (context.Ui is null)
            {
                return ActionResult.Success();
            }

            if (string.IsNullOrWhiteSpace(context.OwnerWidgetId))
            {
                return ActionResult.Failed(
                    ActionErrorCodes.InvalidParameter,
                    Strings.SportsCenter.NoWidget());
            }

            var configuration = await _scoreboardWidget
                .ReadWidgetConfigurationAsync(context.OwnerWidgetId, context.CancellationToken)
                .ConfigureAwait(false);

            var configData = JsonSerializer.SerializeToElement(configuration, JsonOptions);
            var data = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
            {
                [HockeyScoreboardWidget.ModalWidgetIdKey] =
                    JsonSerializer.SerializeToElement(context.OwnerWidgetId),
            };
            foreach (var property in configData.EnumerateObject())
            {
                data[property.Name] = property.Value;
            }

            var opened = await context.Ui.ShowModalAsync(
                    context.OriginClientId,
                    new ModalDefinition
                    {
                        ViewId = HockeyScoreboardWidget.SportsCenterViewId,
                        Title = Strings.SportsCenter.Title(),
                        Data = data,
                    },
                    context.CancellationToken)
                .ConfigureAwait(false);

            return opened
                ? ActionResult.Success()
                : ActionResult.Failed(
                    ActionErrorCodes.Unavailable,
                    Strings.SportsCenter.OpenFailed());
        }
    }
}
