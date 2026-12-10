using BeautifulDay.Web.Data;

namespace BeautifulDay.Web.Common;

public sealed record NavItem(string Key, string Label, string Href);

public static class SiteNavItems
{
    /// <summary>Header order (V1.2). <c>explore</c> is resolved by <see cref="HeaderAsync"/>: communities, else guides, else not shown.</summary>
    public static readonly IReadOnlyList<NavItem> Header =
    [
        new("buy", "Buy", "/buy"),
        new("sell", "Sell", "/sell"),
        new("explore", "Explore", "/communities"),
        new("our-team", "Our Team", "/our-team"),
    ];

    /// <summary>Footer "Services" column (V1.8).</summary>
    public static readonly IReadOnlyList<NavItem> Services =
    [
        new("buy", "Buy", "/buy"),
        new("sell", "Sell", "/sell"),
        new("relocate", "Relocate", "/relocate"),
        new("rentals", "Rentals", "/rentals"),
    ];

    /// <summary>Footer "Company" column (V1.8).</summary>
    public static readonly IReadOnlyList<NavItem> Company =
    [
        new("our-team", "Our Team", "/our-team"),
        new("communities", "Communities", "/communities"),
        new("guides", "Guides", "/guides"),
        new("contact", "Contact", "/contact"),
    ];

    public static readonly IReadOnlyList<NavItem> Legal =
    [
        new("privacy", "Privacy Policy", "/privacy"),
        new("accessibility", "Accessibility", "/accessibility"),
    ];

    /// <summary>Signature header order (S12 13.3). <c>explore</c> is "Communities" when live, else "Guides", else absent; Classic's <see cref="Header"/> is not changed.</summary>
    public static readonly IReadOnlyList<NavItem> SignatureHeader =
    [
        new("buy", "Buy", "/buy"),
        new("sell", "Sell", "/sell"),
        new("rentals", "Rent", "/rentals"),
        new("our-team", "Our Team", "/our-team"),
        new("explore", "Communities", "/communities"),
    ];

    public static async Task<List<NavItem>> SignatureHeaderAsync(ILiveRoutes routes)
    {
        var live = new List<NavItem>();
        foreach (var item in SignatureHeader)
        {
            if (item.Key != "explore")
            {
                if (await routes.IsLiveAsync(item.Key)) live.Add(item);
            }
            else if (await routes.IsLiveAsync("communities")) live.Add(item);
            else if (await routes.IsLiveAsync("guides")) live.Add(item with { Label = "Guides", Href = "/guides" });
        }
        return live;
    }
    /// <summary>The items of <paramref name="items"/> whose target is live, in order.</summary>
    public static async Task<List<NavItem>> LiveAsync(IEnumerable<NavItem> items, ILiveRoutes routes)
    {
        var live = new List<NavItem>();
        foreach (var item in items)
        {
            if (await routes.IsLiveAsync(item.Key)) live.Add(item);
        }
        return live;
    }

    /// <summary>The header items that are live; "Explore" points at /communities when that is live, otherwise at /guides, otherwise it is left out (V1.2).</summary>
    public static async Task<List<NavItem>> HeaderAsync(ILiveRoutes routes)
    {
        var live = new List<NavItem>();
        foreach (var item in Header)
        {
            if (item.Key != "explore")
            {
                if (await routes.IsLiveAsync(item.Key)) live.Add(item);
            }
            else if (await routes.IsLiveAsync("communities")) live.Add(item);
            else if (await routes.IsLiveAsync("guides")) live.Add(item with { Href = "/guides" });
        }
        return live;
    }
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
    /// (S2: the home page, four service pages, contact, the three request pages, privacy and accessibility; S4: the team page).
    /// </summary>
    public static readonly IReadOnlySet<string> Implemented = new HashSet<string>
    {
        "home", "buy", "sell", "relocate", "rentals", "contact",
        "home-valuation", "showing", "relocation-guide", "privacy", "accessibility", "our-team", "communities", "guides",
    };

    /// <summary>The pages that have a card on the home page (V1.5); only these take a card photograph.</summary>
    public static readonly IReadOnlyList<string> CardPages = ["buy", "sell", "relocate"];

    /// <summary>The <c>SitePage</c> key an internal href points at ("/buy" is "buy", "/" is "home"); the query and fragment are ignored.</summary>
    public static string KeyForHref(string href)
    {
        var path = href.Split('?', '#')[0].Trim('/');
        return path.Length == 0 ? "home" : path;
    }
    public async Task<bool> IsLiveAsync(string pageKey)
    {
        const string profilePrefix = "our-team/";
        if (pageKey.StartsWith(profilePrefix, StringComparison.Ordinal))
        {
            // An agent's profile (S4): live while she is public.
            return (await content.GetAsync()).PublicAgent(pageKey[profilePrefix.Length..]) is not null;
        }
        const string communityPrefix = "communities/";
        if (pageKey.StartsWith(communityPrefix, StringComparison.Ordinal))
        {
            // A community page (S5): live while it is public.
            return (await content.GetAsync()).PublicCommunityAt(pageKey[communityPrefix.Length..]) is not null;
        }
        const string guidePrefix = "guides/";
        if (pageKey.StartsWith(guidePrefix, StringComparison.Ordinal))
        {
            // A guide (S7): live while it is published and complete.
            return (await content.GetAsync()).PublicGuide(pageKey[guidePrefix.Length..]) is not null;
        }
        if (!Implemented.Contains(pageKey)) return false;
        var snap = await content.GetAsync();
        var page = snap.Page(pageKey);
        if (page is not { Published: true }) return false;
        // The team page exists once somebody is public (BD 3.2 rule 2).
        if (pageKey == "communities") return snap.PublicCommunities.Count > 0;
        if (pageKey == "guides") return snap.PublicGuides.Count > 0;
        return pageKey != "our-team" || snap.PublicAgents.Count > 0;
    }
}
