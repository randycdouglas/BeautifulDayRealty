using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace BeautifulDay.Web.Data;

public sealed class SiteSnapshot(SiteSettings settings, IReadOnlyDictionary<string, SitePage> pages, IReadOnlyDictionary<string, string> blocks, IReadOnlyList<Faq> faqs)
{
    public SiteSettings Settings { get; } = settings;
    public IReadOnlyDictionary<string, SitePage> Pages { get; } = pages;

    /// <summary>Published FAQs for a page, in sort order.</summary>
    public IReadOnlyList<Faq> FaqsFor(string pageKey) => faqs.Where(f => f.PageKey == pageKey).ToList();

    /// <summary>The block text, or null when the block is missing or blank (blank hides its element).</summary>
    public string? Block(string key) =>
        blocks.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : null;

    public SitePage? Page(string key) => Pages.GetValueOrDefault(key);

    /// <summary>Placeholder for the first render pass of a component that is still awaiting the real snapshot.</summary>
    public static SiteSnapshot Empty { get; } = new(new SiteSettings(), new Dictionary<string, SitePage>(), new Dictionary<string, string>(), []);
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
        var snap = new SiteSnapshot(settings, pages, blocks, faqs);
        cache.Set(CacheKey, snap, Lifetime);
        return snap;
    }

    public void Invalidate() => cache.Remove(CacheKey);
}
