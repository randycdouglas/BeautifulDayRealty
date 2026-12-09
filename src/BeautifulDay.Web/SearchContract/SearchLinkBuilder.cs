using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;

namespace BeautifulDay.Web.SearchContract;

/// <summary>Where the listing search lives and how links to it are decorated (contract sections 2 and 6).</summary>
public sealed record SearchTarget(string BaseUrl, string AccountKey, bool SendReturnUrl)
{
    /// <summary>Null when no usable https origin is configured (then no search link exists anywhere).</summary>
    public static SearchTarget? From(SiteSettings s)
    {
        var origin = (s.SearchBaseUrl ?? "").Trim();
        if (origin.Length == 0 || !SettingsValidator.IsHttpsOrigin(origin)) return null;
        return new SearchTarget(origin, NormalizeAccountKey(s.SearchAccountKey), s.SearchSendReturnUrl);
    }

    /// <summary>Trimmed and lower-cased; blank unless 1 to 64 characters of a-z, 0-9, hyphen and underscore.</summary>
    public static string NormalizeAccountKey(string? key)
    {
        var k = (key ?? "").Trim().ToLowerInvariant();
        return k.Length is >= 1 and <= 64 && k.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_') ? k : "";
    }
}

/// <summary>Builds links that follow <c>docs/contracts/SEARCH_URL_CONTRACT.md</c>. A caller gets a <see cref="SearchTarget"/> first and renders nothing when it is null.</summary>
public static class SearchLinkBuilder
{
    public static string Home(SearchTarget t, string? returnUrl = null) => Finish(t, t.BaseUrl + "/", null, returnUrl);

    public static string Results(SearchTarget t, string? canonicalQuery, string? returnUrl = null) =>
        Finish(t, t.BaseUrl + "/search", canonicalQuery, returnUrl);

    public static string Preset(SearchTarget t, string slug, string? canonicalQuery = null, string? returnUrl = null)
    {
        if (string.IsNullOrWhiteSpace(slug)) throw new ArgumentException("A preset slug is required.", nameof(slug));
        return Finish(t, t.BaseUrl + "/homes/" + Uri.EscapeDataString(slug), canonicalQuery, returnUrl);
    }

    public static string Listing(SearchTarget t, string listingId, string? addressSlug = null, string? returnUrl = null)
    {
        if (string.IsNullOrWhiteSpace(listingId)) throw new ArgumentException("A listing id is required.", nameof(listingId));
        var path = t.BaseUrl + "/listing/" + Uri.EscapeDataString(listingId);
        if (!string.IsNullOrWhiteSpace(addressSlug)) path += "/" + Uri.EscapeDataString(addressSlug);
        return Finish(t, path, null, returnUrl);
    }

    private static string Finish(SearchTarget t, string url, string? query, string? returnUrl)
    {
        var separator = '?';
        if (!string.IsNullOrEmpty(query)) { url += separator + query; separator = '&'; }
        if (t.AccountKey.Length > 0) { url += separator + "account=" + Uri.EscapeDataString(t.AccountKey); separator = '&'; }
        if (t.SendReturnUrl && IsAcceptableReturnUrl(returnUrl)) url += separator + "returnUrl=" + Uri.EscapeDataString(returnUrl!);
        return url;
    }

    /// <summary>The return link for a page of this site (the canonical origin plus the path only), or null when one must not be sent.</summary>
    public static string? ReturnUrlFor(string? canonicalOrigin, string path)
    {
        if (string.IsNullOrWhiteSpace(canonicalOrigin)) return null;
        var cut = path.IndexOfAny(['?', '#']);
        var clean = cut >= 0 ? path[..cut] : path;
        var url = canonicalOrigin.Trim().TrimEnd('/') + "/" + clean.TrimStart('/');
        return IsAcceptableReturnUrl(url) ? url : null;
    }

    /// <summary>Contract section 6: absolute https URL with a DNS host name, no credentials, no control characters, at most 2,000 characters.</summary>
    public static bool IsAcceptableReturnUrl(string? url)
    {
        if (string.IsNullOrEmpty(url) || url.Length > 2000 || url.Any(char.IsControl)) return false;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length > 0 || uri.HostNameType != UriHostNameType.Dns) return false;
        var host = uri.IdnHost.ToLowerInvariant();
        return host != "localhost" && !host.EndsWith(".localhost", StringComparison.Ordinal)
            && !host.EndsWith(".local", StringComparison.Ordinal) && !host.EndsWith(".internal", StringComparison.Ordinal);
    }
}
