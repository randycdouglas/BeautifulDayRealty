using BeautifulDay.Web.Common;
using BeautifulDay.Web.SearchContract;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace BeautifulDay.Web.Data;

public sealed class SiteSnapshot(SiteSettings settings, IReadOnlyDictionary<string, SitePage> pages, IReadOnlyDictionary<string, string> blocks, IReadOnlyList<Faq> faqs, IReadOnlyList<Agent> agents)
{
    public SiteSettings Settings { get; } = settings;
    public IReadOnlyDictionary<string, SitePage> Pages { get; } = pages;

    /// <summary>Published FAQs for a page, in sort order.</summary>
    public IReadOnlyList<Faq> FaqsFor(string pageKey) => faqs.Where(f => f.PageKey == pageKey).ToList();

    /// <summary>The block text, or null when the block is missing or blank (blank hides its element).</summary>
    public string? Block(string key) =>
        blocks.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : null;

    public SitePage? Page(string key) => Pages.GetValueOrDefault(key);

    /// <summary>Every agent, public or not, in sort order. Public pages use <see cref="PublicAgents"/>; admin reads the table directly.</summary>
    public IReadOnlyList<Agent> Agents { get; } = agents;

    /// <summary>The agents who pass <see cref="Agent.IsPublic"/>, in sort order.</summary>
    public IReadOnlyList<Agent> PublicAgents { get; } = agents.Where(a => a.IsPublic()).ToList();

    public Agent? PublicAgent(string slug) => PublicAgents.FirstOrDefault(a => string.Equals(a.Slug, slug, StringComparison.Ordinal));

    /// <summary>The public agent who is the broker, or null.</summary>
    public Agent? Broker => PublicAgents.FirstOrDefault(a => a.IsBroker);

    /// <summary>One entry per catalog slug whose page row exists, in catalog order (S5). Public pages use <see cref="PublicCommunities"/>.</summary>
    public IReadOnlyList<Community> Communities { get; } = BuildCommunities(pages, blocks);

    private static IReadOnlyList<Community> BuildCommunities(IReadOnlyDictionary<string, SitePage> pages, IReadOnlyDictionary<string, string> blocks)
    {
        var slugs = CommunityCatalog.Slugs.Where(slug => pages.ContainsKey(CommunityCatalog.PageKey(slug))).ToList();
        // S13: current and old web addresses are resolved together so no two communities ever collide.
        var addresses = CommunityAddresses.Resolve(slugs, k => blocks.TryGetValue(k, out var v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : null);
        return slugs.Select(slug =>
        {
            var key = CommunityCatalog.PageKey(slug);
            string? Text(string suffix) => blocks.TryGetValue(key + suffix, out var v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : null;
            return new Community(slug, Text(".name") ?? "", Text(".1.headline"), Text(".1.body"), Text(".2.body"), pages[key])
            {
                Address = addresses[slug].Address,
                OldAddresses = addresses[slug].Old,
                // S8 S-5: re-validated on every read; an invalid stored value behaves as blank.
                SearchQuery = Text(".search") is { } stored && SearchQueryWriter.Canonicalize(stored) is { Error: null, Query.Length: > 0 } ok ? ok.Query : null,
            };
        }).ToList();
    }

    private IReadOnlyList<Community>? publicCommunities;

    /// <summary>The communities that pass <see cref="Community.IsPublic"/>, in catalog order.</summary>
    public IReadOnlyList<Community> PublicCommunities => publicCommunities ??= Communities.Where(c => c.IsPublic).ToList();

    public Community? PublicCommunity(string slug) => PublicCommunities.FirstOrDefault(c => string.Equals(c.Slug, slug, StringComparison.Ordinal));

    /// <summary>The public community whose current web address is <paramref name="address"/> (S13).</summary>
    public Community? PublicCommunityAt(string address) => PublicCommunities.FirstOrDefault(c => string.Equals(c.Address, address, StringComparison.Ordinal));

    /// <summary>The public community that an old web address now leads to (S13), or null.</summary>
    public Community? MovedCommunity(string segment) => PublicCommunities.FirstOrDefault(c => c.OldAddresses.Contains(segment, StringComparer.Ordinal));

    /// <summary>One entry per catalog slug whose page row exists, in catalog order (S7). Public pages use <see cref="PublicGuides"/>.</summary>
    public IReadOnlyList<Guide> Guides { get; } = GuideCatalog.Slugs
        .Where(slug => pages.ContainsKey(GuideCatalog.PageKey(slug)))
        .Select(slug =>
        {
            var key = GuideCatalog.PageKey(slug);
            string? Text(string suffix) => blocks.TryGetValue(key + suffix, out var v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : null;
            return new Guide(slug, Text(".1.headline"), Text(".1.body"), Text(".2.body"), Text(".author"), GuideText.ParseReviewed(Text(".reviewed")), GuideText.ParseSources(Text(".sources")), pages[key]);
        }).ToList();

    private IReadOnlyList<Guide>? publicGuides;

    /// <summary>The guides that pass <see cref="Guide.IsPublic"/>, in catalog order.</summary>
    public IReadOnlyList<Guide> PublicGuides => publicGuides ??= Guides.Where(g => g.IsPublic).ToList();

    public Guide? PublicGuide(string slug) => PublicGuides.FirstOrDefault(g => string.Equals(g.Slug, slug, StringComparison.Ordinal));

    /// <summary>Placeholder for the first render pass of a component that is still awaiting the real snapshot.</summary>
    public static SiteSnapshot Empty { get; } = new(new SiteSettings(), new Dictionary<string, SitePage>(), new Dictionary<string, string>(), [], []);
}

/// <summary>Cached (60 s) reader for settings, pages and content blocks. Call <see cref="Invalidate"/> on save.</summary>
public sealed class SiteContent(IDbContextFactory<SiteDbContext> factory, IMemoryCache cache)
{
    private const string CacheKey = "site-snapshot";
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(60);

    public async Task<SiteSnapshot> GetAsync(CancellationToken ct = default)
    {
        if (cache.TryGetValue(CacheKey, out SiteSnapshot? hit) && hit is not null) return hit;

        await using var db = await factory.CreateDbContextAsync(ct);
        var settings = await db.SiteSettings.AsNoTracking().FirstOrDefaultAsync(ct) ?? new SiteSettings();
        var pages = await db.SitePages.AsNoTracking().Include(p => p.HeroMedia).Include(p => p.CardMedia).ToDictionaryAsync(p => p.Key, ct);
        var blocks = await db.ContentBlocks.AsNoTracking().ToDictionaryAsync(c => c.Key, c => c.Text, ct);
        var faqs = await db.Faqs.AsNoTracking().Where(f => f.Published).OrderBy(f => f.SortOrder).ThenBy(f => f.Id).ToListAsync(ct);
        var agents = await db.Agents.AsNoTracking().Include(a => a.PhotoMedia).Include(a => a.ProfilePhotoMedia).OrderBy(a => a.SortOrder).ThenBy(a => a.Id).ToListAsync(ct);
        var snap = new SiteSnapshot(settings, pages, blocks, faqs, agents);
        cache.Set(CacheKey, snap, Lifetime);
        return snap;
    }

    public void Invalidate() => cache.Remove(CacheKey);
}
