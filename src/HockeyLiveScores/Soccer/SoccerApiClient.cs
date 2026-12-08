using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using HockeyLiveScores.Soccer.Models;

namespace HockeyLiveScores.Soccer;

/// <summary>
/// Reads the OpenLigaDB API. Access needs no credentials; the source terms require a meaningful
/// User-Agent, cached data, last-change polling and fair-use intervals. This client only performs the
/// single request it is given; scheduling and caching live in <c>SoccerScoreboardService</c>.
/// </summary>
public sealed class SoccerApiClient : ISoccerApiClient
{
    public const int MaxResponseBytes = 4 * 1024 * 1024;

    public static readonly Uri ApiBaseAddress =
        new("https://api.openligadb.de/", UriKind.Absolute);

    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(15);

    private const string FallbackUserAgent = "HockeyLiveScores/0.1 (Macro Deck plugin)";

    private readonly HttpClient _httpClient;

    public SoccerApiClient(HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        if (httpClient.BaseAddress is null || httpClient.BaseAddress != ApiBaseAddress)
        {
            throw new ArgumentException(
                $"The HTTP client base address must be the fixed OpenLigaDB address {ApiBaseAddress}.",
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
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", FallbackUserAgent);
        return client;
    }

    public Task<IReadOnlyList<SoccerLeagueDto>> GetAvailableLeaguesAsync(
        int season,
        CancellationToken cancellationToken = default) =>
        GetListAsync<SoccerLeagueDto>(
            string.Create(CultureInfo.InvariantCulture, $"getavailableleagues/{season}"),
            cancellationToken);

    public Task<IReadOnlyList<SoccerTeamDto>> GetAvailableTeamsAsync(
        string leagueShortcut,
        int season,
        CancellationToken cancellationToken = default) =>
        GetListAsync<SoccerTeamDto>(BuildPath("getavailableteams", leagueShortcut, season), cancellationToken);

    public Task<IReadOnlyList<SoccerMatchDto>> GetMatchesAsync(
        string leagueShortcut,
        int season,
        CancellationToken cancellationToken = default) =>
        GetListAsync<SoccerMatchDto>(BuildPath("getmatchdata", leagueShortcut, season), cancellationToken);

    public Task<IReadOnlyList<SoccerMatchDto>> GetMatchesAsync(
        string leagueShortcut,
        int season,
        int groupOrderId,
        CancellationToken cancellationToken = default) =>
        GetListAsync<SoccerMatchDto>(
            BuildPath("getmatchdata", leagueShortcut, season, groupOrderId),
            cancellationToken);

    public async Task<SoccerMatchDto?> GetMatchAsync(
        long matchId,
        CancellationToken cancellationToken = default)
    {
        var payload = await GetPayloadAsync(
                string.Create(CultureInfo.InvariantCulture, $"getmatchdata/{matchId}"),
                cancellationToken)
            .ConfigureAwait(false);

        try
        {
            return JsonSerializer.Deserialize<SoccerMatchDto>(payload, SoccerJson.Options);
        }
        catch (JsonException exception)
        {
            throw new SoccerApiException("OpenLigaDB returned malformed match JSON.", exception);
        }
    }

    public async Task<string?> GetLastChangeAsync(
        string leagueShortcut,
        int season,
        int groupOrderId,
        CancellationToken cancellationToken = default)
    {
        var payload = await GetPayloadAsync(
                BuildPath("getlastchangedate", leagueShortcut, season, groupOrderId),
                cancellationToken)
            .ConfigureAwait(false);
        var text = Encoding.UTF8.GetString(payload).Trim();
        if (text.Length == 0 || string.Equals(text, "null", StringComparison.Ordinal))
        {
            return null;
        }

        if (text[0] == '"')
        {
            try
            {
                return JsonSerializer.Deserialize<string?>(text, SoccerJson.Options);
            }
            catch (JsonException exception)
            {
                throw new SoccerApiException("OpenLigaDB returned a malformed change timestamp.", exception);
            }
        }

        return text;
    }

    private async Task<IReadOnlyList<T>> GetListAsync<T>(
        string requestPath,
        CancellationToken cancellationToken)
    {
        var payload = await GetPayloadAsync(requestPath, cancellationToken).ConfigureAwait(false);
        try
        {
            return JsonSerializer.Deserialize<List<T>>(payload, SoccerJson.Options) ?? [];
        }
        catch (JsonException exception)
        {
            throw new SoccerApiException("OpenLigaDB returned malformed JSON.", exception);
        }
    }

    private async Task<byte[]> GetPayloadAsync(
        string requestPath,
        CancellationToken cancellationToken)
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
            throw new SoccerApiException(
                $"OpenLigaDB request failed with HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).",
                response.StatusCode,
                ReadRetryAfter(response));
        }

        if (response.Content.Headers.ContentLength is { } contentLength
            && contentLength > MaxResponseBytes)
        {
            throw new SoccerApiException(
                $"OpenLigaDB response exceeded the {MaxResponseBytes}-byte limit.");
        }

        await using var stream = await response.Content
            .ReadAsStreamAsync(timeout.Token)
            .ConfigureAwait(false);
        return await ReadLimitedAsync(stream, timeout.Token).ConfigureAwait(false);
    }

    private static TimeSpan? ReadRetryAfter(HttpResponseMessage response)
    {
        var retryAfter = response.Headers.RetryAfter;
        if (retryAfter?.Delta is { } delta)
        {
            return delta > TimeSpan.Zero ? delta : null;
        }

        if (retryAfter?.Date is { } date)
        {
            var delay = date - DateTimeOffset.UtcNow;
            return delay > TimeSpan.Zero ? delay : null;
        }

        return null;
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
                throw new SoccerApiException(
                    $"OpenLigaDB response exceeded the {MaxResponseBytes}-byte limit.");
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static string BuildPath(string method, string leagueShortcut, int season) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"{method}/{Uri.EscapeDataString(leagueShortcut)}/{season}");

    private static string BuildPath(
        string method,
        string leagueShortcut,
        int season,
        int groupOrderId) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"{method}/{Uri.EscapeDataString(leagueShortcut)}/{season}/{groupOrderId}");

    private static class SoccerJson
    {
        public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = true,
        };
    }
}

public sealed class SoccerApiException : Exception
{
    public SoccerApiException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }

    public SoccerApiException(
        string message,
        HttpStatusCode statusCode,
        TimeSpan? retryAfter = null)
        : base(message)
    {
        StatusCode = statusCode;
        RetryAfter = retryAfter;
    }

    public HttpStatusCode? StatusCode { get; }

    public TimeSpan? RetryAfter { get; }
}
