using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using HockeyLiveScores.Nba.Models;
using HockeyLiveScores.Sports;

namespace HockeyLiveScores.Nba;

/// <summary>
/// Reads the ESPN NBA scoreboard for one explicit local date. ESPN's endpoint is undocumented and
/// unsupported; the fixed base, timeout, size cap and cancellation behavior match the existing NHL
/// client so a source change is isolated to this provider.
/// </summary>
public sealed class NbaApiClient : INbaApiClient
{
    public const int MaxResponseBytes = 2 * 1024 * 1024;

    public static readonly Uri ApiBaseAddress =
        new("https://site.api.espn.com/apis/site/v2/sports/basketball/nba/", UriKind.Absolute);

    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(10);

    private readonly HttpClient _httpClient;

    public NbaApiClient(HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        if (httpClient.BaseAddress is null || httpClient.BaseAddress != ApiBaseAddress)
        {
            throw new ArgumentException(
                $"The HTTP client base address must be the fixed ESPN NBA address {ApiBaseAddress}.",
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

    public Task<NbaScoreboardResponse> GetScoreboardAsync(
        DateOnly requestedDate,
        CancellationToken cancellationToken = default)
    {
        var path = string.Create(
            CultureInfo.InvariantCulture,
            $"scoreboard?dates={requestedDate:yyyyMMdd}");
        return GetJsonAsync<NbaScoreboardResponse>(path, cancellationToken);
    }

    public Task<NbaSummaryResponse> GetSummaryAsync(
        string eventId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventId);
        if (!eventId.All(char.IsAsciiDigit))
        {
            throw new ArgumentException("ESPN event ids must be numeric.", nameof(eventId));
        }

        var path = $"summary?event={Uri.EscapeDataString(eventId)}";
        return GetJsonAsync<NbaSummaryResponse>(path, cancellationToken);
    }

    public Task<NbaScoreboardResponse> GetTeamScheduleAsync(
        string teamAbbreviation,
        int season,
        CancellationToken cancellationToken = default)
    {
        if (!NbaTeamCatalog.TryGetProviderId(teamAbbreviation, out var providerId))
        {
            throw new ArgumentException(
                "The team abbreviation is not a current NBA team abbreviation.",
                nameof(teamAbbreviation));
        }

        if (season < 2000 || season > 2200)
        {
            throw new ArgumentOutOfRangeException(nameof(season), season, "The NBA season is invalid.");
        }

        var path = string.Create(
            CultureInfo.InvariantCulture,
            $"teams/{providerId}/schedule?season={season}");
        return GetJsonAsync<NbaScoreboardResponse>(path, cancellationToken);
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
            throw new NbaApiException(
                $"NBA scoreboard request failed with HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).",
                response.StatusCode);
        }

        if (response.Content.Headers.ContentLength is { } contentLength
            && contentLength > MaxResponseBytes)
        {
            throw new NbaApiException(
                $"NBA scoreboard response exceeded the {MaxResponseBytes}-byte limit.");
        }

        await using var stream = await response.Content
            .ReadAsStreamAsync(timeout.Token)
            .ConfigureAwait(false);
        var payload = await ReadLimitedAsync(stream, timeout.Token).ConfigureAwait(false);

        try
        {
            return JsonSerializer.Deserialize<T>(payload, NbaJson.Options)
                ?? throw new NbaApiException("NBA scoreboard returned an empty JSON document.");
        }
        catch (JsonException exception)
        {
            throw new NbaApiException("NBA scoreboard returned malformed JSON.", exception);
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
                throw new NbaApiException(
                    $"NBA scoreboard response exceeded the {MaxResponseBytes}-byte limit.");
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static class NbaJson
    {
        public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = true,
        };
    }
}

public sealed class NbaApiException : Exception
{
    public NbaApiException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }

    public NbaApiException(string message, System.Net.HttpStatusCode statusCode)
        : base(message)
    {
        StatusCode = statusCode;
    }

    public System.Net.HttpStatusCode? StatusCode { get; }
}
