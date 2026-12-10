using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace BeautifulDay.Web.Common;

public sealed record SearchAreaParish(string Name, int Listings);

public sealed record SearchAreaStatus(bool Everywhere, IReadOnlyList<string> Parishes, bool Pending, bool Running,
    DateTime? LastSuccessUtc, bool LastPassFailed, int Listings, IReadOnlyList<SearchAreaParish> ByParish);

public sealed record SearchAreaResult(SearchAreaStatus? Status, string? Problem, bool Rejected = false);

/// <summary>
/// Reads and sets the listing area (the parishes the home search shows) on the separate search service (L10-A, section 4).
/// Only the admin page uses it; public pages never call the search service. The address and token come from server configuration
/// (not from the owner-editable site settings); the token travels only in the <c>X-Internal-Token</c> header and is never logged or shown.
/// </summary>
public sealed class SearchAreaClient(IHttpClientFactory clients, IConfiguration config, ILogger<SearchAreaClient> log)
{
    public const string HttpClientName = "search-area";
    public const string TokenHeader = "X-Internal-Token";
    public const string DidNotAnswer = "The search site did not answer. Nothing was changed. Try again in a minute.";
    public const string NotConfigured = "This page is not connected to the search site yet. Your web developer needs to add the connection settings on the server.";
    private const int MaxBody = 64 * 1024;

    /// <summary>Keep equal, by hand, to the search service's seed list.</summary>
    public static readonly IReadOnlyList<string> LocalParishes = ["Terrebonne", "Lafourche", "St. Mary", "Assumption"];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private string BaseUrl => (config["Search:ApiBaseUrl"] ?? "").Trim();
    private string Token => (config["Search:SettingsToken"] ?? "").Trim();
    private string Source => string.IsNullOrWhiteSpace(config["Search:AreaSource"]) ? "roam" : config["Search:AreaSource"]!.Trim();

    /// <summary>An https origin and a token of at least 32 characters, read on each use.</summary>
    public bool IsConfigured => SettingsValidator.IsHttpsOrigin(BaseUrl) && Token.Length >= 32;

    public Task<SearchAreaResult> GetAsync(CancellationToken ct = default) => SendAsync(null, ct);

    public Task<SearchAreaResult> SaveAsync(IReadOnlyList<string> parishes, CancellationToken ct = default) => SendAsync(parishes, ct);

    private async Task<SearchAreaResult> SendAsync(IReadOnlyList<string>? parishes, CancellationToken ct)
    {
        if (!IsConfigured) return new SearchAreaResult(null, NotConfigured);
        var url = $"{BaseUrl}/internal/sources/{Uri.EscapeDataString(Source)}/area";
        try
        {
            using var request = new HttpRequestMessage(parishes is null ? HttpMethod.Get : HttpMethod.Post, url);
            request.Headers.TryAddWithoutValidation(TokenHeader, Token);
            if (parishes is not null) request.Content = JsonContent.Create(new { parishes }, options: Json);
            using var http = clients.CreateClient(HttpClientName);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            var body = await ReadLimitedAsync(response, ct);
            if (response.StatusCode == HttpStatusCode.BadRequest)
            {
                var error = TryError(body);
                return error is null ? Failed(response.StatusCode) : new SearchAreaResult(null, error, Rejected: true);
            }
            if (response.StatusCode != HttpStatusCode.OK) return Failed(response.StatusCode);
            var status = ParseStatus(body);
            return status is null ? Failed(response.StatusCode) : new SearchAreaResult(status, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException or IOException or JsonException)
        {
            // Only the exception type is logged: messages can carry the request address.
            log.LogWarning("Listing area request to the search site failed ({Kind}).", ex.GetType().Name);
            return new SearchAreaResult(null, DidNotAnswer);
        }
    }

    private SearchAreaResult Failed(HttpStatusCode code)
    {
        log.LogWarning("Listing area request to the search site returned {Status}.", (int)code);
        return new SearchAreaResult(null, DidNotAnswer);
    }

    private static async Task<string> ReadLimitedAsync(HttpResponseMessage response, CancellationToken ct)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        var buffer = new byte[MaxBody + 1];
        var total = 0;
        while (total < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(total, buffer.Length - total), ct);
            if (read == 0) break;
            total += read;
        }
        return total > MaxBody ? "" : Encoding.UTF8.GetString(buffer, 0, total);
    }

    private static string? TryError(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String)
            {
                var text = e.GetString()?.Trim();
                return string.IsNullOrEmpty(text) || text.Length > 500 ? null : text;
            }
        }
        catch (JsonException) { }
        return null;
    }

    private sealed class Wire
    {
        public bool Everywhere { get; set; }
        public List<string>? Parishes { get; set; }
        public bool Pending { get; set; }
        public bool Running { get; set; }
        public DateTime? LastSuccessUtc { get; set; }
        public bool LastPassFailed { get; set; }
        public int Listings { get; set; }
        public List<WireParish>? ByParish { get; set; }
    }

    private sealed class WireParish
    {
        public string? Name { get; set; }
        public int Listings { get; set; }
    }

    private static SearchAreaStatus? ParseStatus(string body)
    {
        try
        {
            var w = JsonSerializer.Deserialize<Wire>(body, Json);
            if (w is null) return null;
            return new SearchAreaStatus(w.Everywhere, w.Parishes ?? [], w.Pending, w.Running, w.LastSuccessUtc, w.LastPassFailed, w.Listings,
                (w.ByParish ?? []).Where(p => !string.IsNullOrEmpty(p.Name)).Select(p => new SearchAreaParish(p.Name!, p.Listings)).ToList());
        }
        catch (JsonException) { return null; }
    }
}
