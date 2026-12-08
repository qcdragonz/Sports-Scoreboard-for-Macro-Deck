using System.Net;
using System.Text;
using HockeyLiveScores.Nhl;

namespace HockeyLiveScores.Tests;

internal sealed class StubHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> _responseFactory;

    public StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> responseFactory)
    {
        _responseFactory = responseFactory;
    }

    public Uri? LastRequestUri { get; private set; }

    public string? LastAcceptHeader { get; private set; }

    public string? LastUserAgent { get; private set; }

    public string? LastAuthorization { get; private set; }

    public static HttpResponseMessage JsonResponse(string json, HttpStatusCode statusCode = HttpStatusCode.OK) =>
        new(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };

    public static HttpResponseMessage EmptyResponse(HttpStatusCode statusCode) =>
        new(statusCode);

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        LastRequestUri = request.RequestUri;
        LastAcceptHeader = string.Join(
            ",",
            request.Headers.Accept.Select(header => header.MediaType));
        LastUserAgent = string.Join(
            ",",
            request.Headers.UserAgent.Select(header => header.ToString()));
        LastAuthorization = request.Headers.Authorization?.ToString();

        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_responseFactory(request, cancellationToken));
    }
}
