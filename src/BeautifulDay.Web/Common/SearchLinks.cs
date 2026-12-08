using BeautifulDay.Web.Data;

namespace BeautifulDay.Web.Common;

/// <summary>Links into the separate listing-search site. Slice S8 replaces this with the full contract builder.</summary>
public static class SearchLinks
{
    /// <summary>The search home, or null when no valid https origin is configured (the caller then falls back to /buy).</summary>
    public static string? Home(SiteSettings settings)
    {
        var origin = (settings.SearchBaseUrl ?? "").Trim();
        if (origin.Length == 0 || !SettingsValidator.IsHttpsOrigin(origin)) return null;
        var key = (settings.SearchAccountKey ?? "").Trim();
        return key.Length == 0 ? origin + "/" : origin + "/?account=" + Uri.EscapeDataString(key);
    }
}
