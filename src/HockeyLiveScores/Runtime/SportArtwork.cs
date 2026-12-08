using HockeyLiveScores.Sports;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Model.Resources;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// The four original sport symbols bundled with the plugin. They are registered as PNG resources
/// because the active Macro Deck 3.0.4 host predates SVG UI resources; a host that cannot register
/// resources simply draws no icon and keeps the text identity.
/// </summary>
internal sealed class SportArtwork
{
    private static readonly IReadOnlyDictionary<string, string> Assets =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [SportsIds.Nhl] = "HockeyLiveScores.Assets.SportIcons.nhl.png",
            [SportsIds.Nba] = "HockeyLiveScores.Assets.SportIcons.nba.png",
            [SportsIds.Mlb] = "HockeyLiveScores.Assets.SportIcons.mlb.png",
            [SportsIds.Soccer] = "HockeyLiveScores.Assets.SportIcons.soccer.png",
            ["multisport"] = "HockeyLiveScores.Assets.SportIcons.multisport.png",
        };

    private readonly Dictionary<string, UiResource> _resources = new(StringComparer.Ordinal);

    public static SportArtwork Empty { get; } = new();

    public IReadOnlyList<string> Errors { get; private set; } = [];

    public UiResource? For(string sportId) =>
        _resources.TryGetValue(sportId, out var resource) ? resource : null;

    public static string ResourceName(string sportId) =>
        $"sport-icon-{sportId}";

    public static async Task<SportArtwork> RegisterAsync(
        IUiResourceRegistry registry,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(registry);

        var artwork = new SportArtwork();
        var errors = new List<string>();

        foreach (var (sportId, assetName) in Assets)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var bytes = ReadAsset(assetName);
            if (bytes is null)
            {
                errors.Add($"{sportId}: embedded asset {assetName} is missing.");
                continue;
            }

            try
            {
                artwork._resources[sportId] = await registry
                    .RegisterAsync(
                        ResourceName(sportId),
                        bytes,
                        "image/png",
                        cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception) when (exception is UiResourceException
                or ArgumentException
                or NotSupportedException)
            {
                errors.Add($"{sportId}: {exception.Message}");
            }
        }

        artwork.Errors = errors;
        return artwork;
    }

    private static byte[]? ReadAsset(string name)
    {
        var assembly = typeof(SportArtwork).Assembly;
        using var stream = assembly.GetManifestResourceStream(name);
        if (stream is null)
        {
            return null;
        }

        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
