using BeautifulDay.Tests;
using BeautifulDay.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace BeautifulDay.A11y;

/// <summary>S13 C-1: in each theme the "Explore" links of a row of community cards sit on the same bottom edge, whatever the length of each introduction.</summary>
public class CommunityGridAlignmentTests(Site<FullSiteFactory> site) : IClassFixture<Site<FullSiteFactory>>
{
    public static TheoryData<string> Themes() => new() { "classic", "signature" };

    [ChromiumTheory, MemberData(nameof(Themes))]
    public async Task Tile_links_in_a_row_share_a_bottom_edge_at_1280px(string theme)
    {
        var factory = site.Factory;
        await factory.PrepareAsync();
        await factory.SetThemeAsync(theme == "classic" ? null : theme);
        await using (var db = await factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync())
        {
            // Four communities in one row, with introductions of very different lengths.
            var intros = new Dictionary<string, string>
            {
                ["houma"] = "Short.",
                ["bayou-cane"] = string.Join(" ", Enumerable.Repeat("A longer introduction that wraps onto several lines of the card.", 6)),
                ["thibodaux"] = "A medium length introduction that wraps once or twice.",
                ["west-end"] = "",
            };
            foreach (var (slug, text) in intros)
            {
                var key = $"community-{slug}.1.body";
                var block = await db.ContentBlocks.FirstOrDefaultAsync(b => b.Key == key);
                if (block is null) db.ContentBlocks.Add(new ContentBlock { Key = key, Text = text }); else block.Text = text;
            }
            var columns = await db.ContentBlocks.FirstOrDefaultAsync(b => b.Key == "community-home.columns");
            if (columns is null) db.ContentBlocks.Add(new ContentBlock { Key = "community-home.columns", Text = "4" }); else columns.Text = "4";
            var cards = await db.ContentBlocks.FirstOrDefaultAsync(b => b.Key == "community-home.cards");
            if (cards is null) db.ContentBlocks.Add(new ContentBlock { Key = "community-home.cards", Text = "text" }); else cards.Text = "text";
            await db.SaveChangesAsync();
        }
        factory.Services.GetRequiredService<SiteContent>().Invalidate();

        var page = await site.OpenAsync("/", 1280);
        await Settle.AnimationsAsync(page);
        var bottoms = await page.EvaluateAsync<double[]>("() => Array.from(document.querySelectorAll('section.surface-ink .tile-grid .tile__link')).map(a => a.getBoundingClientRect().bottom)");
        var tops = await page.EvaluateAsync<double[]>("() => Array.from(document.querySelectorAll('section.surface-ink .tile-grid .tile')).map(a => a.getBoundingClientRect().top)");
        Assert.Equal(4, bottoms.Length);
        Assert.True(tops.Max() - tops.Min() <= 1, $"{theme}: the four cards share one row: " + string.Join(", ", tops));
        Assert.True(bottoms.Max() - bottoms.Min() <= 1, $"{theme}: link bottoms differ: " + string.Join(", ", bottoms));
        await page.Context.CloseAsync();
    }
}
