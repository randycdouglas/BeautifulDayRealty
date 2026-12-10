using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace BeautifulDay.Web.Common;

public sealed record SearchAppearanceResult(string? Theme, string? Problem, bool Rejected = false);

/// <summary>
/// Tells the separate search service which look the brokerage site uses (S17). The address, token and tenant come from server
/// configuration; the token travels only in the <c>X-Internal-Token</c> header and is never logged or shown.
/// </summary>
public sealed class SearchAppearanceClient(IHttpClientFactory clients, IConfiguration config, ILogger<SearchAppearanceClient> log)
{
    public const string HttpClientName = "search-appearance";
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

    /// <summary>Success only when the search site answers 200 and echoes the theme that was sent.</summary>
    public async Task<SearchAppearanceResult> SetAsync(string themeKey, CancellationToken ct = default)
    {
        if (!IsConfigured) return new SearchAppearanceResult(null, NotConfigured);
        var url = $"{BaseUrl}/internal/tenants/{Uri.EscapeDataString(Tenant)}/appearance";
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Headers.TryAddWithoutValidation(TokenHeader, Token);
            request.Content = JsonContent.Create(new { theme = themeKey }, options: Json);
            using var http = clients.CreateClient(HttpClientName);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            var body = await ReadLimitedAsync(response, ct);
            if (response.StatusCode == HttpStatusCode.BadRequest)
            {
                var error = TryError(body);
                return error is null ? Failed(response.StatusCode) : new SearchAppearanceResult(null, error, Rejected: true);
            }
            if (response.StatusCode != HttpStatusCode.OK) return Failed(response.StatusCode);
            var echoed = TryTheme(body);
            if (!string.Equals(echoed, themeKey, StringComparison.Ordinal))
            {
                log.LogWarning("Appearance request to the search site was not confirmed.");
                return new SearchAppearanceResult(null, DidNotAnswer);
            }
            return new SearchAppearanceResult(echoed, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException or IOException or JsonException)
        {
            // Only the exception type is logged: messages can carry the request address.
            log.LogWarning("Appearance request to the search site failed ({Kind}).", ex.GetType().Name);
            return new SearchAppearanceResult(null, DidNotAnswer);
        }
    }

    private SearchAppearanceResult Failed(HttpStatusCode code)
    {
        log.LogWarning("Appearance request to the search site returned {Status}.", (int)code);
        return new SearchAppearanceResult(null, DidNotAnswer);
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

    private static string? TryString(string body, string name)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty(name, out var e) && e.ValueKind == JsonValueKind.String)
            {
                return e.GetString()?.Trim();
            }
        }
        catch (JsonException) { }
        return null;
    }

    private static string? TryError(string body)
    {
        var text = TryString(body, "error");
        return string.IsNullOrEmpty(text) || text.Length > 500 ? null : text;
    }

    private static string? TryTheme(string body) => TryString(body, "theme");
}
