using BeautifulDay.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace BeautifulDay.Web.Themes;

/// <summary>The chosen theme is one content block. Nothing is seeded, so a deploy never activates a theme; a missing or unknown value means Classic.</summary>
public static class ThemeSettings
{
    public const string Key = "site.theme";

    /// <summary>The theme the search site last confirmed (S17). Admin-only; not seeded.</summary>
    public const string SearchAckKey = "site.theme.search";

    public static bool IsAdminOnlyKey(string key) => key == Key || key == SearchAckKey;

    public static string? SearchAck(SiteSnapshot snap) => snap.Block(SearchAckKey);

    public static async Task SaveSearchAckAsync(IDbContextFactory<SiteDbContext> factory, SiteContent content, string themeKey)
    {
        await using (var db = await factory.CreateDbContextAsync())
        {
            var row = await db.ContentBlocks.FirstOrDefaultAsync(b => b.Key == SearchAckKey);
            if (row is null) db.ContentBlocks.Add(new ContentBlock { Key = SearchAckKey, Text = themeKey });
            else row.Text = themeKey;
            await db.SaveChangesAsync();
        }
        content.Invalidate();
    }

    public static string? Stored(SiteSnapshot snap) => snap.Block(Key);

    /// <summary>Validates the id against the registry (throws when unknown), upserts the row, then clears the cache. The only writer.</summary>
    public static async Task SaveAsync(IDbContextFactory<SiteDbContext> factory, SiteContent content, ThemeRegistry registry, string themeKey)
    {
        var theme = registry.Find(themeKey) ?? throw new ArgumentException("Unknown theme.", nameof(themeKey));
        await using (var db = await factory.CreateDbContextAsync())
        {
            var row = await db.ContentBlocks.FirstOrDefaultAsync(b => b.Key == Key);
            if (row is null) db.ContentBlocks.Add(new ContentBlock { Key = Key, Text = theme.Key });
            else row.Text = theme.Key;
            await db.SaveChangesAsync();
        }
        content.Invalidate();
    }
}
