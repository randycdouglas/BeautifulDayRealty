using BeautifulDay.Web.Data;

namespace BeautifulDay.Web.Common;

public sealed record NavItem(string Key, string Label, string Href);

public static class SiteNavItems
{
    /// <summary>Header order, BD 3.3.</summary>
    public static readonly IReadOnlyList<NavItem> Primary =
    [
        new("buy", "Buy", "/buy"),
        new("sell", "Sell", "/sell"),
        new("relocate", "Relocate", "/relocate"),
        new("rentals", "Rentals", "/rentals"),
        new("communities", "Communities", "/communities"),
        new("our-team", "Our Team", "/our-team"),
        new("guides", "Guides", "/guides"),
    ];

    public static readonly IReadOnlyList<NavItem> Legal =
    [
        new("privacy", "Privacy Policy", "/privacy"),
        new("accessibility", "Accessibility", "/accessibility"),
    ];
}

/// <summary>Answers "is this route live?" (BD 3.2). A route that is not live is neither linked nor served.</summary>
public interface ILiveRoutes
{
    Task<bool> IsLiveAsync(string pageKey);
}

public sealed class LiveRoutes(SiteContent content) : ILiveRoutes
{
    /// <summary>
    /// Page keys that have a page in this build. Each slice adds the keys it implements
    /// (S2: the home page, four service pages, contact, the three request pages, privacy and accessibility).
    /// </summary>
    public static readonly IReadOnlySet<string> Implemented = new HashSet<string>
    {
        "home", "buy", "sell", "relocate", "rentals", "contact",
        "home-valuation", "showing", "relocation-guide", "privacy", "accessibility",
    };

    /// <summary>The <c>SitePage</c> key an internal href points at ("/buy" is "buy", "/" is "home"); the query and fragment are ignored.</summary>
    public static string KeyForHref(string href)
    {
        var path = href.Split('?', '#')[0].Trim('/');
        return path.Length == 0 ? "home" : path;
    }
    public async Task<bool> IsLiveAsync(string pageKey)
    {
        if (!Implemented.Contains(pageKey)) return false;
        var page = (await content.GetAsync()).Page(pageKey);
        return page is { Published: true };
    }
}
