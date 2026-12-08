using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using HockeyLiveScores.Mlb.Models;
using HockeyLiveScores.Sports;

namespace HockeyLiveScores.Mlb;

/// <summary>
/// Reads the MLB Stats API schedule for one explicit date with team and linescore hydration. The
/// endpoint is MLB's public Stats API and requires no credentials; its response terms/copyright still
/// apply. No other endpoint is called from the plugin.
/// </summary>
public sealed class MlbApiClient : IMlbApiClient
{
    public const int MaxResponseBytes = 2 * 1024 * 1024;

    public static readonly Uri ApiBaseAddress =
        new("https://statsapi.mlb.com/api/v1/", UriKind.Absolute);

    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(10);

    private readonly HttpClient _httpClient;

    public MlbApiClient(HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        if (httpClient.BaseAddress is null || httpClient.BaseAddress != ApiBaseAddress)
        {
            throw new ArgumentException(
                $"The HTTP client base address must be the fixed MLB Stats address {ApiBaseAddress}.",
                nameof(httpClient));
        }

        _httpClient = httpClient;
    }

    public static HttpClient CreateHttpClient(HttpMessageHandler? handler = null)
    {
        var client = handler is null ? new HttpClient() : new HttpClient(handler);
        client.BaseAddress = ApiBaseAddress;
        client.Timeout = RequestTimeout;
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return client;
    }

    public Task<MlbScheduleResponse> GetScheduleAsync(
        DateOnly requestedDate,
        CancellationToken cancellationToken = default)
    {
        var path = string.Create(
            CultureInfo.InvariantCulture,
            $"schedule?sportId=1&date={requestedDate:yyyy-MM-dd}&hydrate=team,linescore");
        return GetJsonAsync<MlbScheduleResponse>(path, cancellationToken);
    }

    public Task<MlbFeedResponse> GetFeedLiveAsync(
        long gamePk,
        CancellationToken cancellationToken = default)
    {
        if (gamePk <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(gamePk), gamePk, "MLB gamePk must be positive.");
        }

        // The feed endpoint lives under /api/v1.1/, while the client base address is /api/v1/.
        // An absolute URI keeps the shared client and its handler without changing the schedule base.
        var path = string.Create(
            CultureInfo.InvariantCulture,
            $"https://statsapi.mlb.com/api/v1.1/game/{gamePk}/feed/live");
        return GetJsonAsync<MlbFeedResponse>(path, cancellationToken);
    }

    public Task<MlbScheduleResponse> GetTeamScheduleAsync(
        string teamAbbreviation,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken = default)
    {
        if (!MlbTeamCatalog.TryGetProviderId(teamAbbreviation, out var teamId))
        {
            throw new ArgumentException(
                "The team abbreviation is not a current MLB team abbreviation.",
                nameof(teamAbbreviation));
        }

        if (endDate < startDate)
        {
            throw new ArgumentException("The end date must not precede the start date.", nameof(endDate));
        }

        var path = string.Create(
            CultureInfo.InvariantCulture,
            $"schedule?sportId=1&teamId={teamId}&startDate={startDate:yyyy-MM-dd}&endDate={endDate:yyyy-MM-dd}&hydrate=team,linescore");
        return GetJsonAsync<MlbScheduleResponse>(path, cancellationToken);
    }

    private async Task<T> GetJsonAsync<T>(
        string requestPath,
        CancellationToken cancellationToken)
        where T : class
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, requestPath);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(RequestTimeout);

        using var response = await _httpClient
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            throw new MlbApiException(
                $"MLB schedule request failed with HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).",
                response.StatusCode);
        }

        if (response.Content.Headers.ContentLength is { } contentLength
            && contentLength > MaxResponseBytes)
        {
            throw new MlbApiException(
                $"MLB schedule response exceeded the {MaxResponseBytes}-byte limit.");
        }

        await using var stream = await response.Content
            .ReadAsStreamAsync(timeout.Token)
            .ConfigureAwait(false);
        var payload = await ReadLimitedAsync(stream, timeout.Token).ConfigureAwait(false);

        try
        {
            return JsonSerializer.Deserialize<T>(payload, MlbJson.Options)
                ?? throw new MlbApiException("MLB request returned an empty JSON document.");
        }
        catch (JsonException exception)
        {
            throw new MlbApiException("MLB schedule returned malformed JSON.", exception);
        }
    }

    private static async Task<byte[]> ReadLimitedAsync(
        Stream stream,
        CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];

        while (true)
        {
            var read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            if (buffer.Length + read > MaxResponseBytes)
            {
                throw new MlbApiException(
                    $"MLB schedule response exceeded the {MaxResponseBytes}-byte limit.");
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static class MlbJson
    {
        public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = true,
        };
    }
}

public sealed class MlbApiException : Exception
{
    public MlbApiException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }

    public MlbApiException(string message, System.Net.HttpStatusCode statusCode)
        : base(message)
    {
        StatusCode = statusCode;
    }

    public System.Net.HttpStatusCode? StatusCode { get; }
}
