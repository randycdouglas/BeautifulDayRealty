using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace BeautifulDay.Web.Common;

public sealed record SearchOffice(string Id, string? Name, int Listings, int Rentals);

public sealed record SearchOfficeStatus(IReadOnlyList<string> OfficeIds, IReadOnlyList<SearchOffice> Configured, string MatchedOn, IReadOnlyList<SearchOffice> Matches);

public sealed record SearchOfficeResult(SearchOfficeStatus? Status, string? Problem, bool Rejected = false);

/// <summary>
/// Reads and sets the brokerage's office IDs on the separate search service (S15, section 3.3). Only the admin page uses it;
/// public pages never call the search service. The address, token and tenant come from server configuration
/// (not from the owner-editable site settings); the token travels only in the <c>X-Internal-Token</c> header and is never logged or shown.
/// </summary>
public sealed class SearchOfficeClient(IHttpClientFactory clients, IConfiguration config, ILogger<SearchOfficeClient> log)
{
    public const string HttpClientName = "search-offices";
    public const string TokenHeader = "X-Internal-Token";
    public const string DidNotAnswer = "The search site did not answer. Nothing was changed. Try again in a minute.";
    public const string NotConfigured = "This page is not connected to the search site yet. Your web developer needs to add the connection settings on the server.";
    private const int MaxBody = 64 * 1024;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private string BaseUrl => (config["Search:ApiBaseUrl"] ?? "").Trim();
    private string Token => (config["Search:SettingsToken"] ?? "").Trim();
    private string Tenant => string.IsNullOrWhiteSpace(config["Search:Tenant"]) ? "beautifulday" : config["Search:Tenant"]!.Trim();

    /// <summary>An https origin and a token of at least 32 characters, read on each use.</summary>
    public bool IsConfigured => SettingsValidator.IsHttpsOrigin(BaseUrl) && Token.Length >= 32;

    public Task<SearchOfficeResult> GetAsync(string? name = null, CancellationToken ct = default) => SendAsync(null, name, ct);

    public Task<SearchOfficeResult> SaveAsync(IReadOnlyList<string> officeIds, CancellationToken ct = default) => SendAsync(officeIds, null, ct);

    private async Task<SearchOfficeResult> SendAsync(IReadOnlyList<string>? officeIds, string? name, CancellationToken ct)
    {
        if (!IsConfigured) return new SearchOfficeResult(null, NotConfigured);
        var url = $"{BaseUrl}/internal/tenants/{Uri.EscapeDataString(Tenant)}/offices";
        if (officeIds is null && !string.IsNullOrWhiteSpace(name)) url += "?name=" + Uri.EscapeDataString(name.Trim());
        try
        {
            using var request = new HttpRequestMessage(officeIds is null ? HttpMethod.Get : HttpMethod.Post, url);
            request.Headers.TryAddWithoutValidation(TokenHeader, Token);
            if (officeIds is not null) request.Content = JsonContent.Create(new { officeIds }, options: Json);
            using var http = clients.CreateClient(HttpClientName);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            var body = await ReadLimitedAsync(response, ct);
            if (response.StatusCode == HttpStatusCode.BadRequest)
            {
                var error = TryError(body);
                return error is null ? Failed(response.StatusCode) : new SearchOfficeResult(null, error, Rejected: true);
            }
            if (response.StatusCode != HttpStatusCode.OK) return Failed(response.StatusCode);
            var status = ParseStatus(body);
            return status is null ? Failed(response.StatusCode) : new SearchOfficeResult(status, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException or IOException or JsonException)
        {
            // Only the exception type is logged: messages can carry the request address.
            log.LogWarning("Office ID request to the search site failed ({Kind}).", ex.GetType().Name);
            return new SearchOfficeResult(null, DidNotAnswer);
        }
    }

    private SearchOfficeResult Failed(HttpStatusCode code)
    {
        log.LogWarning("Office ID request to the search site returned {Status}.", (int)code);
        return new SearchOfficeResult(null, DidNotAnswer);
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
        public List<string>? OfficeIds { get; set; }
        public List<WireOffice>? Configured { get; set; }
        public string? MatchedOn { get; set; }
        public List<WireOffice>? Matches { get; set; }
    }

    private sealed class WireOffice
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public int Listings { get; set; }
        public int Rentals { get; set; }
    }

    private static IReadOnlyList<SearchOffice> Offices(List<WireOffice>? rows) =>
        (rows ?? []).Where(o => !string.IsNullOrEmpty(o.Id)).Select(o => new SearchOffice(o.Id!, o.Name, o.Listings, o.Rentals)).ToList();

    private static SearchOfficeStatus? ParseStatus(string body)
    {
        try
        {
            var w = JsonSerializer.Deserialize<Wire>(body, Json);
            if (w is null) return null;
            return new SearchOfficeStatus(w.OfficeIds ?? [], Offices(w.Configured), w.MatchedOn ?? "", Offices(w.Matches));
        }
        catch (JsonException) { return null; }
    }
}
