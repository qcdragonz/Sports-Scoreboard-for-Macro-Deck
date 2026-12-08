using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using HockeyLiveScores.Nhl.Models;

namespace HockeyLiveScores.Nhl;

/// <summary>
/// Reads the two approved NHL endpoints. The base address is fixed, responses are size-limited, and
/// every operation accepts a cancellation token. Polling, retries, caching and scheduling belong to a
/// later phase and are deliberately absent.
/// </summary>
public sealed class NhlApiClient : INhlApiClient
{
    /// <summary>
    /// The name a future host-side <c>IHttpClientFactory</c> registration can use.
    /// </summary>
    public const string HttpClientName = "NhlApi";

    /// <summary>
    /// Two MiB is comfortably above the observed landing (~22 KiB) and full-season schedule (~182 KiB)
    /// responses while still bounding a hostile or broken response.
    /// </summary>
    public const int MaxResponseBytes = 2 * 1024 * 1024;

    public static readonly Uri ApiBaseAddress = new("https://api-web.nhle.com/v1/", UriKind.Absolute);

    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(10);

    private readonly HttpClient _httpClient;

    public NhlApiClient(HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(httpClient);

        if (httpClient.BaseAddress is null || httpClient.BaseAddress != ApiBaseAddress)
        {
            throw new ArgumentException(
                $"The HTTP client base address must be the fixed NHL API address {ApiBaseAddress}.",
                nameof(httpClient));
        }

        _httpClient = httpClient;
    }

    /// <summary>
    /// Creates a client preconfigured for the fixed NHL API. No User-Agent is set: the host's HTTP
    /// context is responsible for that, so the plugin does not hardcode an arbitrary agent string.
    /// </summary>
    public static HttpClient CreateHttpClient(HttpMessageHandler? handler = null)
    {
        var client = handler is null ? new HttpClient() : new HttpClient(handler);
        client.BaseAddress = ApiBaseAddress;
        client.Timeout = RequestTimeout;
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return client;
    }

    public Task<NhlGameLandingResponse> GetGameLandingAsync(long gameId, CancellationToken cancellationToken = default)
    {
        if (!NhlIdentifiers.IsValidGameId(gameId))
        {
            throw new ArgumentOutOfRangeException(
                nameof(gameId),
                gameId,
                "NHL game ids must be ten digits.");
        }

        var requestPath = string.Create(CultureInfo.InvariantCulture, $"gamecenter/{gameId}/landing");
        return GetJsonAsync<NhlGameLandingResponse>(requestPath, cancellationToken);
    }

    public Task<NhlClubScheduleResponse> GetClubScheduleAsync(string teamAbbreviation, CancellationToken cancellationToken = default)
    {
        if (!NhlIdentifiers.TryNormalizeTeamAbbreviation(teamAbbreviation, out var normalized))
        {
            throw new ArgumentException(
                "The team abbreviation is not a current NHL team abbreviation.",
                nameof(teamAbbreviation));
        }

        var requestPath = $"club-schedule-season/{normalized}/now";
        return GetJsonAsync<NhlClubScheduleResponse>(requestPath, cancellationToken);
    }

    public Task<NhlDailyScoreResponse> GetDailyScoresAsync(
        DateOnly requestedDate,
        CancellationToken cancellationToken = default)
    {
        var requestPath = string.Create(
            CultureInfo.InvariantCulture,
            $"score/{requestedDate:yyyy-MM-dd}");
        return GetJsonAsync<NhlDailyScoreResponse>(requestPath, cancellationToken);
    }

    public Task<NhlPlayByPlayResponse> GetPlayByPlayAsync(
        long gameId,
        CancellationToken cancellationToken = default)
    {
        if (!NhlIdentifiers.IsValidGameId(gameId))
        {
            throw new ArgumentOutOfRangeException(
                nameof(gameId),
                gameId,
                "NHL game ids must be ten digits.");
        }

        var requestPath = string.Create(
            CultureInfo.InvariantCulture,
            $"gamecenter/{gameId}/play-by-play");
        return GetJsonAsync<NhlPlayByPlayResponse>(requestPath, cancellationToken);
    }

    private async Task<T> GetJsonAsync<T>(string requestPath, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, requestPath);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        // The preconfigured client also has this timeout, but a host-created client could use a longer
        // default. A per-request deadline keeps every call bounded without mutating the shared client.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(RequestTimeout);
        var requestToken = timeout.Token;

        using var response = await _httpClient
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, requestToken)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            throw new NhlApiException(
                $"NHL API request '{requestPath}' failed with HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).",
                response.StatusCode,
                requestPath,
                retryAfter: ReadRetryAfter(response));
        }

        if (response.Content.Headers.ContentLength is { } contentLength && contentLength > MaxResponseBytes)
        {
            throw new NhlApiException(
                $"NHL API response '{requestPath}' exceeded the {MaxResponseBytes}-byte limit.",
                null,
                requestPath);
        }

        await using var stream = await response.Content
            .ReadAsStreamAsync(requestToken)
            .ConfigureAwait(false);

        var payload = await ReadLimitedAsync(stream, requestPath, requestToken).ConfigureAwait(false);

        try
        {
            return JsonSerializer.Deserialize<T>(payload, NhlJson.Options)
                ?? throw new NhlApiException(
                    $"NHL API returned an empty JSON document for '{requestPath}'.",
                    null,
                    requestPath);
        }
        catch (JsonException exception)
        {
            throw new NhlApiException(
                $"NHL API returned malformed JSON for '{requestPath}'.",
                null,
                requestPath,
                exception);
        }
    }

    private static TimeSpan? ReadRetryAfter(HttpResponseMessage response)
    {
        var header = response.Headers.RetryAfter;
        if (header is null)
        {
            return null;
        }

        if (header.Delta is { } delta)
        {
            return delta > TimeSpan.Zero ? delta : TimeSpan.Zero;
        }

        if (header.Date is { } date)
        {
            var delay = date - DateTimeOffset.UtcNow;
            return delay > TimeSpan.Zero ? delay : TimeSpan.Zero;
        }

        return null;
    }

    private static async Task<byte[]> ReadLimitedAsync(
        Stream stream,
        string requestPath,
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
                throw new NhlApiException(
                    $"NHL API response '{requestPath}' exceeded the {MaxResponseBytes}-byte limit.",
                    null,
                    requestPath);
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static class NhlJson
    {
        public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = true,
        };
    }
}
