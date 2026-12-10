using System.Xml.Linq;
using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;

namespace BeautifulDay.Web.Seo;

/// <summary>One public URL: its path, its canonical URL and the day it last changed (UTC).</summary>
public sealed record SitemapEntry(string Path, string Url, DateTime LastModifiedUtc);

/// <summary>
/// The live public routes and the sitemap built from them (S10 section 5). The one list used by <c>/sitemap.xml</c>, the tests and the accessibility sweep.
/// Never listed: thank-you pages, the not-found page, the error page, admin, account, internal, media and health pages.
/// </summary>
public static class SiteMap
{
    private static readonly XNamespace Ns = "http://www.sitemaps.org/schemas/sitemap/0.9";

    /// <summary>Home, then every implemented page that is live, then each public agent, community and guide. Empty when no origin is configured.</summary>
    public static async Task<IReadOnlyList<SitemapEntry>> BuildAsync(string? origin, SiteContent content, ILiveRoutes routes)
    {
        var root = PageMeta.Origin(origin);
        if (root is null) return [];
        var snap = await content.GetAsync();
        var entries = new List<SitemapEntry>();

        void Add(string path, DateTime lastModified) =>
            entries.Add(new SitemapEntry(path, PageMeta.CanonicalUrl(root, path)!, DateTime.SpecifyKind(lastModified, DateTimeKind.Utc)));
        DateTime Latest(string key, IEnumerable<DateTime> listed) =>
            listed.Append(snap.Page(key)?.UpdatedUtc ?? default).Max();

        var publicAgents = snap.PublicAgents;
        var publicCommunities = snap.PublicCommunities;
        var publicGuides = snap.PublicGuides;

        if (await routes.IsLiveAsync("home"))
        {
            var cards = LiveRoutes.CardPages.Append("rentals").Select(k => snap.Page(k)?.UpdatedUtc ?? default);
            Add("/", Latest("home", cards.Concat(publicAgents.Select(a => a.UpdatedUtc)).Concat(publicCommunities.Select(c => c.Page.UpdatedUtc))));
        }
        foreach (var key in LiveRoutes.Implemented.Where(k => k != "home").OrderBy(k => k, StringComparer.Ordinal))
        {
            if (!await routes.IsLiveAsync(key)) continue;
            var listed = key switch
            {
                "our-team" => publicAgents.Select(a => a.UpdatedUtc),
                "communities" => publicCommunities.Select(c => c.Page.UpdatedUtc),
                "guides" => publicGuides.Select(g => g.Page.UpdatedUtc),
                _ => [],
            };
            Add("/" + key, Latest(key, listed));
        }
        foreach (var agent in publicAgents)
        {
            if (await routes.IsLiveAsync("our-team/" + agent.Slug)) Add("/our-team/" + agent.Slug, agent.UpdatedUtc);
        }
        foreach (var community in publicCommunities)
        {
            if (await routes.IsLiveAsync("communities/" + community.Address)) Add(community.Path, community.Page.UpdatedUtc);
        }
        foreach (var guide in publicGuides)
        {
            if (await routes.IsLiveAsync("guides/" + guide.Slug))
            {
                Add(guide.Path, guide.ReviewedOn is { } reviewed ? reviewed.ToDateTime(TimeOnly.MinValue) : guide.Page.UpdatedUtc);
            }
        }
        return entries;
    }

    /// <summary>The sitemaps.org document for <paramref name="entries"/>, built with XDocument so every value is escaped.</summary>
    public static string ToXml(IEnumerable<SitemapEntry> entries)
    {
        var document = new XDocument(
            new XDeclaration("1.0", "utf-8", null),
            new XElement(Ns + "urlset", entries.Select(e => new XElement(Ns + "url",
                new XElement(Ns + "loc", e.Url),
                new XElement(Ns + "lastmod", e.LastModifiedUtc.ToString("yyyy-MM-dd"))))));
        return document.Declaration + "\n" + document.ToString(SaveOptions.DisableFormatting);
    }
}
