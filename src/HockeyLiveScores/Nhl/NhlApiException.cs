using System.Net;

namespace HockeyLiveScores.Nhl;

/// <summary>
/// Raised when the NHL API cannot be reached, returns a non-success status, returns an oversized body,
/// or returns JSON that cannot be deserialized.
/// </summary>
public sealed class NhlApiException : Exception
{
    public NhlApiException()
    {
    }

    public NhlApiException(string message)
        : base(message)
    {
    }

    public NhlApiException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public NhlApiException(
        string message,
        HttpStatusCode? statusCode,
        string? requestPath,
        Exception? innerException = null,
        TimeSpan? retryAfter = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
        RequestPath = requestPath;
        RetryAfter = retryAfter;
    }

    public HttpStatusCode? StatusCode { get; }

    public string? RequestPath { get; }

    /// <summary>
    /// The delay requested by the server's <c>Retry-After</c> header, if it supplied one.
    /// </summary>
    public TimeSpan? RetryAfter { get; }
}
