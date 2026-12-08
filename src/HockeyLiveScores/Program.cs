using System.Globalization;
using HockeyLiveScores;
using HockeyLiveScores.Mlb;
using HockeyLiveScores.Nba;
using HockeyLiveScores.Nhl;
using HockeyLiveScores.Runtime;
using HockeyLiveScores.Soccer;
using HockeyLiveScores.Sports;
using MacroDeck.Plugin.Hosting;
using MacroDeck.Plugin.Serilog;
using MacroDeck.Sdk.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

// Identity, description and icon are not set here: they come from manifest.json at the content root.
// Strings is generated from Localization/*.resx, so UseLocalization is what makes every LocalizedString
// resolve in the user's language rather than falling back to its key.
var plugin = MacroDeckPlugin.CreatePlugin(args)
    .UseMacroDeckLogging()
    .UseLocalization(Strings.LocalizationCatalog)
    .ConfigureServices((_, services) =>
    {
        // TimeProvider is injected everywhere a clock is read, so polling and persistence tests can
        // move time deterministically.
        services.AddSingleton<TimeProvider>(TimeProvider.System);

        // The single optional Macro Deck configuration entry is the only source of a team or game id.
        // There is no hardcoded default and no alternate settings file.
        services.AddSingleton<IHockeySettingsSource, MacroDeckHockeySettingsSource>();

        services.AddSingleton<HockeySnapshotStore>();
        services.AddSingleton<ActivityTracker>();
        services.AddSingleton(sp => new HockeyMetadataStore(
            sp.GetRequiredService<IOptions<PluginHostOptions>>().Value.DataDirectory));
        services.AddSingleton<HockeyPollingCoordinator>();

        // The client keeps its fixed NHL base address, timeout, response-size cap and cancellation
        // behavior. The host-owned User-Agent is added per request by the delegating handler.
        services.AddSingleton<INhlApiClient>(sp => new NhlApiClient(
            NhlApiClient.CreateHttpClient(
                new HostUserAgentHandler(sp.GetRequiredService<IHostHttp>()))));

        // One shared daily scoreboard for every Sports Scoreboard widget. The loop starts only while
        // a widget session holds a lease, and no widget renderer or config surface touches HTTP.
        services.AddSingleton<HockeyScoreboardService>(sp => new HockeyScoreboardService(
            sp.GetRequiredService<INhlApiClient>(),
            sp.GetRequiredService<TimeProvider>(),
            TimeZoneInfo.Local,
            CultureInfo.CurrentCulture,
            sp.GetRequiredService<ILogger<HockeyScoreboardService>>()));
        services.AddSingleton<IHockeyScoreboardService>(
            sp => sp.GetRequiredService<HockeyScoreboardService>());

        services.AddSingleton<INbaApiClient>(sp => new NbaApiClient(
            NbaApiClient.CreateHttpClient(
                new HostUserAgentHandler(sp.GetRequiredService<IHostHttp>()))));
        services.AddSingleton<NbaScoreboardService>(sp => new NbaScoreboardService(
            sp.GetRequiredService<INbaApiClient>(),
            sp.GetRequiredService<TimeProvider>(),
            TorontoTimeZone(),
            CultureInfo.CurrentCulture,
            sp.GetRequiredService<ILogger<NbaScoreboardService>>()));

        services.AddSingleton<IMlbApiClient>(sp => new MlbApiClient(
            MlbApiClient.CreateHttpClient(
                new HostUserAgentHandler(sp.GetRequiredService<IHostHttp>()))));
        services.AddSingleton<MlbScoreboardService>(sp => new MlbScoreboardService(
            sp.GetRequiredService<IMlbApiClient>(),
            sp.GetRequiredService<TimeProvider>(),
            TorontoTimeZone(),
            CultureInfo.CurrentCulture,
            sp.GetRequiredService<ILogger<MlbScoreboardService>>()));

        services.AddSingleton<ISoccerApiClient>(sp => new SoccerApiClient(
            SoccerApiClient.CreateHttpClient(
                new HostUserAgentHandler(sp.GetRequiredService<IHostHttp>()))));
        services.AddSingleton<SoccerScoreboardService>(sp => new SoccerScoreboardService(
            sp.GetRequiredService<ISoccerApiClient>(),
            sp.GetRequiredService<TimeProvider>(),
            TorontoTimeZone(),
            CultureInfo.CurrentCulture,
            sp.GetRequiredService<ILogger<SoccerScoreboardService>>()));

        services.AddSingleton<SportsRegistry>(sp => new SportsRegistry(
        [
            sp.GetRequiredService<HockeyScoreboardService>(),
            sp.GetRequiredService<NbaScoreboardService>(),
            sp.GetRequiredService<MlbScoreboardService>(),
            sp.GetRequiredService<SoccerScoreboardService>(),
        ]));

        services.AddSingleton<HockeyScoreboardWidget>(sp =>
            new HockeyScoreboardWidget(sp.GetRequiredService<SportsRegistry>()));
    })
    .RegisterIntegration<PluginIntegration>()
    .Build();

static TimeZoneInfo TorontoTimeZone()
{
    try
    {
        return TimeZoneInfo.FindSystemTimeZoneById("America/Toronto");
    }
    catch (TimeZoneNotFoundException)
    {
        return TimeZoneInfo.Local;
    }
    catch (InvalidTimeZoneException)
    {
        return TimeZoneInfo.Local;
    }
}

await plugin.RunAsync();
