using MacroDeck.Sdk.Http;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// Adds the host's current User-Agent to every outgoing request. The value is read per request because
/// the user can change it while the plugin runs. The plugin never hardcodes an agent string.
/// </summary>
public sealed class HostUserAgentHandler : DelegatingHandler
{
    private readonly IHostHttp _hostHttp;

    public HostUserAgentHandler(IHostHttp hostHttp)
        : this(hostHttp, new SocketsHttpHandler())
    {
    }

    public HostUserAgentHandler(IHostHttp hostHttp, HttpMessageHandler innerHandler)
        : base(innerHandler)
    {
        _hostHttp = hostHttp ?? throw new ArgumentNullException(nameof(hostHttp));
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var userAgent = _hostHttp.UserAgent;
        if (!string.IsNullOrWhiteSpace(userAgent))
        {
            request.Headers.Remove("User-Agent");
            request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
        }

        return base.SendAsync(request, cancellationToken);
    }
}
